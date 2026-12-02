using BepInEx.Logging;

namespace SultanEquipment;

public sealed class EquipmentActions
{
    private readonly Action _changed;
    private readonly ManualLogSource _log;
    private bool _moving;
    public bool IsMoving => _moving;

    public EquipmentActions(Action changed, ManualLogSource log)
    {
        _changed = changed;
        _log = log;
    }

    public bool CanDrag(int uid)
    {
        var player = GameApplication.datapool?.player;
        if (player == null) return false;
        var (equipment, wearer) = EquipmentInventory.Find(player, uid);
        return equipment != null && !CharacterRoster.IsInProgress(player, uid) &&
            (wearer == null || !CharacterRoster.IsInProgress(player, wearer.uid)) &&
            (wearer != null || equipment.SafeGetController()?.slot?.CanMove(equipment) != false);
    }

    public bool Move(int equipmentUid, int targetUid)
    {
        var pool = GameApplication.datapool;
        var controller = GameController.Inst;
        if (_moving || pool?.player == null || !pool.global.inGame || controller == null) return false;
        var player = pool.player;
        var (equipment, source) = EquipmentInventory.Find(player, equipmentUid);
        var target = targetUid == 0 ? null :
            EquipmentInventory.Characters(player).FirstOrDefault(card => card.uid == targetUid);
        if (equipment == null || !CanDrag(equipmentUid) || source?.uid == targetUid ||
            (targetUid != 0 && (target == null || CharacterRoster.IsInProgress(player, targetUid)))) return false;
        if (target == null && source == null) return false;
        if (target != null && !target.CanEquip(equipment, out _)) return false;
        var targetController = target == null ? null :
            target.SafeGetController() ?? controller.AddCard(target, false);
        if (target != null && targetController == null) return false;
        var waitingSlots = new List<(Rite Rite, int Index)>();
        if (source == null && player.rites != null)
            for (var i = 0; i < player.rites.Count; i++)
            {
                var rite = player.rites[i];
                if (rite?.cards == null) continue;
                for (var j = 0; j < rite.cards.Count; j++)
                    if (rite.cards[j]?.uid == equipmentUid) waitingSlots.Add((rite, j));
            }
        ICardSlot? sourceSlot = null;
        _moving = true;
        try
        {
            if (source != null) Detach(player, controller, source, equipment);
            else if (waitingSlots.Count > 0)
            {
                sourceSlot = equipment.SafeGetController()?.slot;
                sourceSlot?.RemoveCard(equipment);
                foreach (var (rite, index) in waitingSlots)
                    if (rite.cards[index]?.uid == equipmentUid) rite.cards[index] = null!;
                player.AddCard(equipment);
                player.NotifyRitesChanged();
            }
            if (target != null)
            {
                var equipmentController = equipment.SafeGetController() ?? controller.AddCard(equipment, false);
                if (equipmentController == null || !targetController!.CardEquip(equipmentController))
                {
                    Restore(player, controller, source, equipment);
                    RestoreSlots(player, equipment, sourceSlot, waitingSlots);
                    return false;
                }
                // Native CardEquip maintains hand/bag ownership, replacement and equip counters.
                controller.HideCardInfo(target);
                controller.RequestUpdateRite(target);
            }
            if (source != null) controller.RequestUpdateRite(source);
            controller.RequestSavePlayer();
            _log.LogInfo($"Equipment moved: uid={equipmentUid}, from={source?.uid ?? 0}, to={targetUid}.");
            return true;
        }
        catch (Exception error)
        {
            var (_, wearer) = EquipmentInventory.Find(player, equipmentUid);
            if (source != null && wearer == null) Restore(player, controller, source, equipment);
            if (source == null && wearer == null) RestoreSlots(player, equipment, sourceSlot, waitingSlots);
            _log.LogError($"Equipment move failed: {error}");
            return false;
        }
        finally { _moving = false; _changed(); }
    }

    private static void Detach(Player player, GameController controller, Card source, Card equipment)
    {
        if (source.RemoveEquipByUId(equipment.uid) == null)
            throw new InvalidOperationException("Equipment is no longer worn by the source.");
        if (!equipment.HasTag(GameApplicationConfig.OWN_TAG))
            equipment.AddTag(GameApplicationConfig.OWN_TAG, 1);
        player.AddCard(equipment);
        controller.cardDropManager.BackToHandOrBag(equipment, source.bag, 0, true);
    }

    private static void Restore(Player player, GameController controller, Card? source, Card equipment)
    {
        if (source == null) return;
        source.AddEquip(equipment);
        player.RemoveCard(equipment.uid);
        controller.cardDropManager.BackToHandOrBag(source, source.bag, source.bagpos, false);
        controller.RequestUpdateRite(source);
        controller.RequestSavePlayer();
    }

    private static void RestoreSlots(Player player, Card equipment, ICardSlot? slot,
        List<(Rite Rite, int Index)> locations)
    {
        if (locations.Count == 0) return;
        if (slot != null) slot.AddCard(equipment);
        else foreach (var (rite, index) in locations) rite.cards[index] = equipment;
        player.RemoveCard(equipment.uid);
        player.NotifyRitesChanged();
    }
}
