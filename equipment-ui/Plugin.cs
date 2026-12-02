using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace SultanEquipment;

[BepInPlugin("local.sultan.equipment", "Sultan Equipment Overview", "0.2.13")]
public sealed class Plugin : BasePlugin
{
    private EquipmentSidebar? _sidebar;
    private const int ReconcileIntervalMs = 10_000;
    private long _retryAfter;
    private long _nextReconcile;
    private int _dirty = 1;
    private int _snapshotReads;
    private IntPtr _playerPointer;
    private bool _inGame;
    private string? _lastError;
    private bool _displayConfigured;
    private bool _tickStarted;
    private string? _readiness;
    private long _menuSeenAt;
    private bool _autoContinued;
    private GameUpdateHook? _update;
    private EquipmentChangeHooks? _changes;
    private EquipmentActions? _actions;
    private NativeCharacterPickup? _pickup;
    private bool _ticking;

    public override void Load()
    {
        Log.LogInfo("Equipment sidebar loaded; reading the live Player model.");
        _update = new GameUpdateHook(Tick);
        _changes = new EquipmentChangeHooks(MarkDirty, Log);
        _actions = new EquipmentActions(MarkDirty, Log);
        _pickup = new NativeCharacterPickup(MarkDirty);
        Application.runInBackground = true;
        Log.LogInfo("Hooked native GameApplication.Update for main-thread equipment refresh.");
    }

    private void MarkDirty() => Interlocked.Exchange(ref _dirty, 1);

    private void SelectEquipment(int uid)
    {
        var pool = GameApplication.datapool;
        var controller = GameController.Inst;
        if (pool?.player == null || !pool.global.inGame || controller == null) return;
        var (equipment, wearer) = EquipmentInventory.Find(pool.player, uid);
        if (equipment == null) { MarkDirty(); return; }
        var target = wearer ?? equipment;
        SelectCard(controller, target);
        if (wearer != null) controller.ShowCardInfo(wearer, null, true);
        Log.LogInfo($"Equipment click: uid={uid}, selected={target.uid}, details={wearer != null}.");
    }

    private bool PlaceCharacter(int uid) => _pickup?.TryPickup(uid) == true;

    private void ShowCharacter(int uid)
    {
        var pool = GameApplication.datapool;
        var controller = GameController.Inst;
        if (pool?.global.inGame != true || pool.player == null || controller == null) return;
        var card = EquipmentInventory.Characters(pool.player).FirstOrDefault(item => item.uid == uid);
        if (card == null) { MarkDirty(); return; }
        controller.ShowCardInfo(card, null, true);
    }

    private void OpenLockedRite(int uid)
    {
        var pool = GameApplication.datapool;
        if (pool?.player == null || !pool.global.inGame || GameController.Inst == null) return;
        var rite = CharacterRoster.LockedRite(pool.player, uid);
        if (rite == null) { MarkDirty(); return; }
        GameController.Inst.ShowRite(rite);
        Log.LogInfo($"Overview lock click: character={uid}, rite={rite.uid}.");
    }

    private void Think(int uid)
    {
        var player = GameApplication.datapool?.player;
        var card = player == null ? null :
            EquipmentInventory.Characters(player).FirstOrDefault(item => item.uid == uid);
        if (card == null || CharacterRoster.IsLocked(player!, uid) || !CharacterRoster.CanThink(card))
        { MarkDirty(); return; }
        var controller = GameController.Inst;
        SelectCard(controller, card);
        controller.DoIThink();
        MarkDirty();
    }

    private static void SelectCard(GameController controller, Card card)
    {
        if (!card.IsCurrentHandCard())
        {
            var bag = controller.GetBagToggle(card.bag);
            if (bag != null) bag.isOn = true;
            controller.UpdateHandCards();
        }
        controller.SelectCard(card);
        card.SafeGetController()?.Select();
    }

    private void Tick()
    {
        if (_ticking) return;
        _ticking = true;
        var now = Environment.TickCount64;
        try
        {
            if (!_tickStarted)
            {
                Log.LogInfo("Native game update received.");
                _tickStarted = true;
            }
            _sidebar?.UpdateHover();
            _pickup?.Tick();
            if (now < _retryAfter) return;
            var pool = GameApplication.datapool;
            var ready = pool?.config != null && pool.config.Count > 0;
            var readiness = $"pool={(pool == null ? "waiting" : "ready")}, configReady={ready}";
            if (_readiness != readiness) Log.LogInfo($"Game readiness: {readiness}");
            _readiness = readiness;
            if (pool == null || !ready) return;
            if (!_displayConfigured)
            {
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                Application.runInBackground = true;
                _displayConfigured = true;
                Log.LogInfo("Display configured: Windowed 1280x720, runInBackground=true.");
            }
            if (!_autoContinued &&
                Environment.GetEnvironmentVariable("SULTAN_EQUIPMENT_AUTOCONTINUE") == "1")
            {
                var menu = StartController._Inst_k__BackingField;
                if (menu != null && menu.isActiveAndEnabled)
                {
                    if (_menuSeenAt == 0) _menuSeenAt = now;
                    if (now - _menuSeenAt > 1500)
                    {
                        _autoContinued = true;
                        Log.LogInfo("Invoking the game's Continue handler for the isolated debug save.");
                        menu.OnLoadGame();
                    }
                }
            }
            var player = pool.player;
            var pointer = player?.Pointer ?? IntPtr.Zero;
            var inGame = player?.cards != null && player.cards.Count > 0 && pool.global.inGame &&
                GameController.Inst != null && player.cards[0]?.data != null;
            if (pointer != _playerPointer || inGame != _inGame)
            {
                _playerPointer = pointer;
                _inGame = inGame;
                _sidebar?.SetVisible(inGame);
                MarkDirty();
            }
            if (!inGame) return;
            if (_sidebar?.IsDragging == true || _pickup?.IsDragging == true || _actions?.IsMoving == true) return;
            var dirty = Interlocked.Exchange(ref _dirty, 0) != 0;
            if (!dirty && now < _nextReconcile) return;
            _sidebar ??= new EquipmentSidebar(SelectEquipment, ShowCharacter, PlaceCharacter, () => _pickup!.IsDragging, Think, OpenLockedRite,
                _actions!.CanDrag, (equipment, target) => _actions!.Move(equipment, target),
                Log);
            _sidebar.SetVisible(true);
            var snapshot = CharacterRoster.Read(player!, pool);
            var rows = snapshot.Equipment;
            _snapshotReads++;
            var changed = _sidebar.Refresh(snapshot);
            _nextReconcile = now + ReconcileIntervalMs;
            Log.LogDebug($"Equipment snapshot read: reason={(dirty ? "change" : "reconcile")}, changed={changed}, rows={rows.Count}.");
            if (changed)
            {
                Log.LogInfo($"Equipment inventory refreshed: {rows.Count} rows, " +
                    $"{rows.Sum(row => row.Count)} items, " +
                    $"{rows.Count(row => row.OwnerUid != 0)} equipped rows.");
                var trace = Environment.GetEnvironmentVariable("SULTAN_EQUIPMENT_TRACE");
                if (!string.IsNullOrEmpty(trace))
                    File.WriteAllText(trace, System.Text.Json.JsonSerializer.Serialize(snapshot));
            }
            _lastError = null;
            _retryAfter = 0;
        }
        catch (Exception error)
        {
            // A transient scene change must not break the game's main loop.
            if (_lastError != error.ToString()) Log.LogError(error);
            _lastError = error.ToString();
            MarkDirty();
            _retryAfter = now + 3000;
        }
        finally { _ticking = false; }
    }

    public override bool Unload()
    {
        _update?.Dispose();
        _changes?.Dispose();
        _pickup?.Dispose();
        _sidebar?.Dispose();
        return true;
    }
}
