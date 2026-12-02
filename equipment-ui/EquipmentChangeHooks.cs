using System.Runtime.InteropServices;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP.Hook;

namespace SultanEquipment;

public sealed class EquipmentChangeHooks : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void VoidCall(IntPtr instance, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void IntCall(IntPtr instance, int value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ReferenceCall(IntPtr instance, IntPtr value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void TagCall(IntPtr card, IntPtr tag, int value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PropertyCall(IntPtr card, IntPtr value, IntPtr property, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int IntResultCall(IntPtr card, int value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr ReferenceResultCall(IntPtr card, int value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr SlotResultCall(IntPtr card, IntPtr slot, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte LoadCall(IntPtr pool, IntPtr filename, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int CounterCall(IntPtr player, int id, int value, IntPtr method);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void BoolCall(IntPtr instance, byte value, IntPtr method);

    private readonly Action _changed;
    private readonly ManualLogSource _log;
    private readonly List<INativeDetour> _hooks = new();
    private readonly List<Delegate> _callbacks = new();
    private readonly HashSet<IntPtr> _targets = new();
    private static readonly Type CardOperations = typeof(Card).Assembly.GetType("CardExtensions", true)!;

    public EquipmentChangeHooks(Action changed, ManualLogSource log)
    {
        _changed = changed;
        _log = log;
        WatchVoid(typeof(Player), "NativeMethodInfoPtr_NotifyCardsChanged_Public_Void_0");
        WatchVoid(typeof(Player), "NativeMethodInfoPtr_NotifyRitesChanged_Public_Void_0");
        WatchInt(typeof(Player), "NativeMethodInfoPtr_NotifyPlayerCardNameChanged_Public_Void_Int32_0");
        // Some IL2CPP setters are only eight bytes; Dobby's 16-byte jump would overwrite a neighbour.
        WatchProperty(typeof(Card));
        WatchProperty(typeof(Rite));
        WatchBoolean(typeof(Rite), "NativeMethodInfoPtr_set_start_Public_set_Void_Boolean_0");
        WatchInt(typeof(Rite), "NativeMethodInfoPtr_set_life_Public_set_Void_Int32_0");
        WatchReference(typeof(Rite), "NativeMethodInfoPtr_set_cards_Public_set_Void_List_1_Card_0");
        foreach (var property in new[] { "count", "rareup", "id" })
            WatchInt(typeof(Card), $"NativeMethodInfoPtr_set_{property}_Public_set_Void_Int32_0");
        WatchReference(typeof(Card), "NativeMethodInfoPtr_set_custom_name_Public_set_Void_String_0");
        foreach (var operation in new[] { "AddTag", "RemoveTag" })
            foreach (var tagType in new[] { "String", "TagNode" })
                WatchTag($"NativeMethodInfoPtr_{operation}_Public_Static_Void_Card_{tagType}_Int32_0");
        WatchReference(CardOperations, "NativeMethodInfoPtr_AddEquip_Public_Static_Void_Card_Card_0");
        WatchReference(CardOperations, "NativeMethodInfoPtr_AddEquipSlot_Public_Static_Void_Card_String_0");
        WatchIntResult("NativeMethodInfoPtr_RemoveEquip_Public_Static_Int32_Card_Int32_0");
        WatchReferenceResult(CardOperations, "NativeMethodInfoPtr_RemoveEquipByUId_Public_Static_Card_Card_Int32_0");
        WatchSlotResult("NativeMethodInfoPtr_RemoveEquipSlot_Public_Static_Card_Card_String_0");
        WatchReference(typeof(PlayerExtensions), "NativeMethodInfoPtr_AddCard_Public_Static_Void_Player_Card_0");
        WatchReferenceResult(typeof(PlayerExtensions), "NativeMethodInfoPtr_RemoveCard_Public_Static_Card_Player_Int32_0");
        WatchReferenceResult(typeof(PlayerExtensions), "NativeMethodInfoPtr_RemoveRite_Public_Static_Rite_Player_Int32_0");
        WatchInt(typeof(Datapool), "NativeMethodInfoPtr_InitPlayer_Public_Void_Int32_0");
        WatchVoid(typeof(Datapool), "NativeMethodInfoPtr_CorrectPlayerData_Private_Void_0");
        WatchLoad();
        WatchVoid(typeof(GameController), "NativeMethodInfoPtr_Start_Private_Void_0");
        foreach (var operation in new[] { "AddCounter", "SubCounter", "SetCounter",
            "AddGlobalCounter", "SubGlobalCounter" })
            WatchCounter($"NativeMethodInfoPtr_{operation}_Public_Static_Int32_Player_Int32_Int32_0");
        log.LogInfo($"Installed {_hooks.Count} equipment change hooks; reconciliation interval is 10 seconds.");
    }

    private void WatchLoad()
    {
        LoadCall original = null!;
        Install(typeof(Datapool), "NativeMethodInfoPtr_LoadPlayer_Public_Boolean_String_0",
            (LoadCall)((pool, filename, method) =>
            {
                var result = original(pool, filename, method);
                _changed();
                return result;
            }), out original);
    }

    private void WatchCounter(string field)
    {
        CounterCall original = null!;
        Install(typeof(PlayerExtensions), field, (CounterCall)((player, id, value, method) =>
        {
            var result = original(player, id, value, method);
            _changed();
            return result;
        }), out original);
    }

    private void WatchBoolean(Type type, string field)
    {
        BoolCall original = null!;
        Install(type, field, (BoolCall)((instance, value, method) =>
        {
            original(instance, value, method);
            _changed();
        }), out original);
    }

    private void WatchVoid(Type type, string field)
    {
        VoidCall original = null!;
        Install(type, field, (VoidCall)((instance, method) =>
        {
            original(instance, method);
            _changed();
        }), out original);
    }

    private void WatchInt(Type type, string field)
    {
        IntCall original = null!;
        Install(type, field, (IntCall)((instance, value, method) =>
        {
            original(instance, value, method);
            _changed();
        }), out original);
    }

    private void WatchReference(Type type, string field)
    {
        ReferenceCall original = null!;
        Install(type, field, (ReferenceCall)((instance, value, method) =>
        {
            original(instance, value, method);
            _changed();
        }), out original);
    }

    private void WatchTag(string field)
    {
        TagCall original = null!;
        Install(CardOperations, field, (TagCall)((card, tag, value, method) =>
        {
            original(card, tag, value, method);
            _changed();
        }), out original);
    }

    private void WatchProperty(Type type)
    {
        PropertyCall original = null!;
        Install(type, "NativeMethodInfoPtr_NotifyPropertyChanged_Protected_Void_Object_String_0",
            (PropertyCall)((card, value, property, method) =>
            {
                original(card, value, property, method);
                _changed();
            }), out original);
    }

    private void WatchIntResult(string field)
    {
        IntResultCall original = null!;
        Install(CardOperations, field, (IntResultCall)((card, value, method) =>
        {
            var result = original(card, value, method);
            _changed();
            return result;
        }), out original);
    }

    private void WatchReferenceResult(Type type, string field)
    {
        ReferenceResultCall original = null!;
        Install(type, field, (ReferenceResultCall)((card, value, method) =>
        {
            var result = original(card, value, method);
            _changed();
            return result;
        }), out original);
    }

    private void WatchSlotResult(string field)
    {
        SlotResultCall original = null!;
        Install(CardOperations, field, (SlotResultCall)((card, slot, method) =>
        {
            var result = original(card, slot, method);
            _changed();
            return result;
        }), out original);
    }

    private void Install<T>(Type type, string field, T callback, out T original) where T : Delegate
    {
        original = null!;
        try
        {
            var target = NativeMethodPointer.Resolve(type, field);
            if (_targets.Contains(target)) return;
            var hook = INativeDetour.CreateAndApply(target, callback, out original);
            _callbacks.Add(callback);
            _hooks.Add(hook);
            _targets.Add(target);
        }
        catch (Exception error)
        {
            _log.LogWarning($"Cannot observe {type.Name}.{field}: {error.Message}; reconciliation remains enabled.");
        }
    }

    public void Dispose()
    {
        for (var i = _hooks.Count - 1; i >= 0; i--) _hooks[i].Dispose();
        _hooks.Clear();
        _callbacks.Clear();
        _targets.Clear();
    }
}
