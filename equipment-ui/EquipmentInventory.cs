namespace SultanEquipment;

public sealed record EquipmentRow(int Uid, string Name, string Owner, string Bonuses, int Count,
    int Rarity = 1, int OwnerUid = 0, string Icon = "accessory");

public static class EquipmentInventory
{
    internal static IEnumerable<Card> Roots(Player player)
    {
        var cards = player.cards;
        if (cards != null)
            for (var i = 0; i < cards.Count; i++)
                if (cards[i] != null) yield return cards[i];
        var rites = player.rites;
        if (rites == null) yield break;
        for (var i = 0; i < rites.Count; i++)
        {
            cards = rites[i]?.cards;
            if (cards == null) continue;
            for (var j = 0; j < cards.Count; j++)
                if (cards[j] != null) yield return cards[j];
        }
    }

    internal static bool Exists(Card? card) =>
        card?.data != null && card.uid > 0 && card.count > 0 && !card.IsLost();

    private static IEnumerable<(Card Card, Card? Wearer)> Entries(Player player)
    {
        var visited = new HashSet<int>();
        IEnumerable<(Card, Card?)> Visit(Card card, Card? wearer)
        {
            if (!Exists(card) || !visited.Add(card.uid)) yield break;
            if (card.HasTag(GameApplicationConfig.EQUIP_TAG)) yield return (card, wearer);
            var equips = card.equips;
            if (equips == null) yield break;
            for (var i = 0; i < equips.Count; i++)
                if (equips[i] != null)
                    foreach (var entry in Visit(equips[i], card.IsChar() ? card : wearer))
                        yield return entry;
        }

        // IsHandCard checks own/adherent/helper without restricting the current bag.
        var owned = Roots(player).Where(card => Exists(card) && card.IsHandCard()).ToArray();
        foreach (var card in owned)
        {
            var equips = card.equips;
            if (equips == null) continue;
            for (var i = 0; i < equips.Count; i++)
                if (equips[i] != null)
                    foreach (var entry in Visit(equips[i], card.IsChar() ? card : null))
                        yield return entry;
        }
        foreach (var card in owned)
            foreach (var entry in Visit(card, null)) yield return entry;
    }

    public static List<EquipmentRow> Read(Player player, Datapool pool)
    {
        var rows = new List<EquipmentRow>();
        foreach (var (card, wearer) in Entries(player))
        {
            var bonuses = new List<string>();
            var tags = card.GetTags();
            for (var i = 0; i < tags.Count; i++)
            {
                var code = tags[i];
                if (!pool.TryGetTagData(code, out var tag) || !tag.can_add ||
                    !tag.can_inherit || !tag.can_visible) continue;
                var value = card.GetTag(code);
                if (value != 0) bonuses.Add($"{tag.name} {value:+0;-0}");
            }
            rows.Add(new(card.uid, card.GetName(), wearer?.GetName() ?? "未装备",
                bonuses.Count == 0 ? "无数值加成" : string.Join("  ", bonuses),
                card.count, card.Rare, wearer?.uid ?? 0, EquipmentIcons.Kind(card)));
        }
        return rows.OrderBy(row => row.OwnerUid == 0)
            .ThenBy(row => row.Owner, StringComparer.Ordinal)
            .ThenBy(row => row.Name, StringComparer.Ordinal).ThenBy(row => row.Uid).ToList();
    }

    public static (Card? Card, Card? Wearer) Find(Player player, int uid)
    {
        foreach (var entry in Entries(player))
            if (entry.Card.uid == uid) return entry;
        return (null, null);
    }

    public static IEnumerable<Card> Characters(Player player) => Roots(player)
        .Where(card => Exists(card) && card.IsHandCard())
        .Concat(Entries(player).Select(entry => entry.Card))
        .Where(card => card.IsChar()).DistinctBy(card => card.uid);
}
