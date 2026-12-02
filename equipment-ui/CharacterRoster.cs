namespace SultanEquipment;

public enum CharacterState { Free, WaitingRite, RunningRite }

public sealed record CharacterRow(int Uid, string Name, int Rarity, CharacterState State,
    bool CanThink, string LockedRiteName = "", bool CanPlace = false,
    string Attributes = "")
{
    public bool Locked => State != CharacterState.Free;
}

public sealed record OverviewSnapshot(IReadOnlyList<EquipmentRow> Equipment,
    IReadOnlyList<CharacterRow> Characters);

public static class CharacterRoster
{
    public static bool IsLocked(Player player, int uid) => LockedRite(player, uid) != null;

    public static bool IsInProgress(Player player, int uid) => LockedRite(player, uid)?.start == true;

    public static Rite? LockedRite(Player player, int uid)
    {
        var rites = player.rites;
        if (rites == null) return null;
        Rite? fixedRite = null;
        for (var i = 0; i < rites.Count; i++)
        {
            var rite = rites[i];
            if (rite == null || rite.IsCleaned || rite.cards == null) continue;
            for (var j = 0; j < rite.cards.Count; j++)
            {
                if (!ContainsCard(rite.cards[j], uid)) continue;
                if (rite.start) return rite;
                var slots = rite.data?.cards_slot;
                if (slots != null && slots.TryGetValue($"s{j + 1}", out var slot) &&
                    slot?.open_adsorb == true) fixedRite ??= rite;
            }
        }
        return fixedRite;
    }

    private static bool ContainsCard(Card? card, int uid, int depth = 0)
    {
        if (card == null || depth > 16) return false;
        if (card.uid == uid) return true;
        var equips = card.equips;
        if (equips != null)
            for (var i = 0; i < equips.Count; i++)
                if (ContainsCard(equips[i], uid, depth + 1)) return true;
        return false;
    }

    public static OverviewSnapshot Read(Player player, Datapool pool)
    {
        var equipment = EquipmentInventory.Read(player, pool);
        var characters = EquipmentInventory.Characters(player).Select(card =>
        {
            var rite = LockedRite(player, card.uid);
            var locked = rite != null;
            var state = !locked ? CharacterState.Free :
                rite!.start ? CharacterState.RunningRite : CharacterState.WaitingRite;
            return new CharacterRow(card.uid, card.GetName(), card.Rare, state,
                !locked && CanThink(card),
                !locked ? "" : string.IsNullOrWhiteSpace(rite!.custom_name)
                    ? rite.data?.name ?? "" : rite.custom_name, !locked && CanPlace(card),
                Attributes(card, pool));
        }).OrderBy(card => card.Locked).ThenBy(card => card.Name, StringComparer.Ordinal)
            .ThenBy(card => card.Uid).ToArray();
        return new(equipment, characters);
    }

    public static bool CanPlace(Card card)
    {
        var native = card.SafeGetController();
        return native?.slot?.CanMove(card) != false;
    }

    public static string Attributes(Card card, Datapool pool)
    {
        var attributes = new List<string>();
        var tags = card.GetTags();
        for (var i = 0; i < tags.Count; i++)
            if (pool.TryGetTagData(tags[i], out var tag) && tag.can_visible && tag.can_add)
                attributes.Add($"{tag.name} {card.GetTag(tags[i])}");
        return string.Join("\n", attributes);
    }

    public static bool CanThink(Card card)
    {
        var controller = GameController.Inst;
        var think = controller?.IThink?.GetComponent<ThinkController>();
        var template = think?.ThinkRite;
        if (template == null || !think!.EnableThink || !controller!.CanShowIThink()) return false;
        // Evaluate native conditions against a detached s1; never change the live think slot.
        var rite = new Rite { ____id = template.id, _data_k__BackingField = template,
            ____cards = new Il2CppSystem.Collections.Generic.List<Card>() };
        rite.cards.Add(card);
        var context = new ConditionContext(rite, main: card);
        foreach (var settlements in new[] { template.settlement_prior, template.settlement })
        {
            if (settlements == null) continue;
            for (var i = 0; i < settlements.Length; i++)
            {
                var settlement = settlements[i];
                if (settlement == null ||
                    (settlement.condition != null && !settlement.condition.IsSatisfied(context))) continue;
                // Flavor-only reactions do not constitute an available think event.
                return StartsRite(settlement.action) || StartsRite(settlement.result);
            }
        }
        return false;
    }

    private static bool StartsRite(Operations? actions, int depth = 0)
    {
        if (actions?.operations == null || depth > 16) return false;
        var operations = actions.operations;
        for (var i = 0; i < operations.Count; i++)
        {
            var action = operations[i];
            if (action == null) continue;
            if (action.TryCast<StartRite>() != null || action.TryCast<EventOn>() != null ||
                action.TryCast<GenLoot>() != null) return true;
            var nested = action.TryCast<Operations>();
            if (nested != null && StartsRite(nested, depth + 1)) return true;
        }
        return false;
    }
}
