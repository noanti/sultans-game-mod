using System.Runtime.InteropServices;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP.Hook;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UIEventTrigger = UnityEngine.EventSystems.EventTrigger;

namespace SultanEquipment;

internal sealed class NativeDragActions : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void EventCall(IntPtr instance, EventTriggerType type, IntPtr data, IntPtr method);
    private sealed record Target(int Equipment, int? Character, ScrollRect Scroll, bool Viewport, int Pickup = 0);
    private readonly Dictionary<IntPtr, Target> _targets = new();
    private INativeDetour? _hook;
    private EventCall? _callback;
    private readonly Func<int, bool> _canDrag;
    private readonly Action<int, int> _drop;
    private readonly Action<int, Vector2> _ghost;
    private readonly Action _cancel;
    private readonly Func<int, bool> _pickup;
    private readonly ManualLogSource _log;
    private int _uid;
    private int _pointerId;
    private int _startedFrame;
    private int _releasedFrame = -1;
    private int _suppressClickFrame = -1;
    private bool _dropped;
    private ScrollRect? _scrolling;
    private PointerEventData? _scrollPointer;
    public bool IsDragging => _uid != 0;
    public bool IsInteracting => IsDragging || _scrolling != null;
    public bool SuppressClick => IsDragging || Time.frameCount == _suppressClickFrame;

    public NativeDragActions(Func<int, bool> canDrag, Action<int, int> drop,
        Action<int, Vector2> ghost, Action cancel, Func<int, bool> pickup, ManualLogSource log)
    {
        _canDrag = canDrag; _drop = drop; _ghost = ghost; _cancel = cancel; _pickup = pickup; _log = log;
        try
        {
            EventCall original = null!;
            _callback = (pointer, type, data, method) =>
            {
                original(pointer, type, data, method);
                if (type is not (EventTriggerType.PointerDown or EventTriggerType.BeginDrag or EventTriggerType.Drag or
                    EventTriggerType.EndDrag or EventTriggerType.Drop or EventTriggerType.Scroll) ||
                    data == IntPtr.Zero || !_targets.TryGetValue(pointer, out var target)) return;
                try { Dispatch(type, target, new PointerEventData(data)); }
                catch (Exception error) { Cancel(); _log.LogError($"Overview drag failed: {error}"); }
            };
            // OnBeginDrag etc. are short tail-call stubs; hook their shared, full-sized dispatcher.
            _hook = INativeDetour.CreateAndApply(NativeMethodPointer.Resolve(typeof(UIEventTrigger),
                "NativeMethodInfoPtr_Execute_Private_Void_EventTriggerType_BaseEventData_0"),
                _callback, out original);
        }
        catch { Dispose(); throw; }
    }

    public void BindPickup(GameObject node, ScrollRect scroll, int uid)
    {
        var trigger = node.GetComponent<UIEventTrigger>() ?? node.AddComponent<UIEventTrigger>();
        _targets[trigger.Pointer] = new(0, null, scroll, false, uid);
    }

    public void Bind(GameObject node, ScrollRect scroll, int equipment = 0,
        int? character = null, bool viewport = false)
    {
        var trigger = node.GetComponent<UIEventTrigger>() ?? node.AddComponent<UIEventTrigger>();
        _targets[trigger.Pointer] = new(equipment, character, scroll, viewport);
    }

    private void Dispatch(EventTriggerType type, Target target, PointerEventData data)
    {
        if (type == EventTriggerType.Scroll)
        {
            if (!target.Viewport) target.Scroll.OnScroll(data);
            return;
        }
        if (data.button != PointerEventData.InputButton.Left) return;
        if (target.Pickup != 0)
        {
            if (type == EventTriggerType.PointerDown && _pickup(target.Pickup))
            {
                data.eligibleForClick = false;
                data.useDragThreshold = false;
            }
            return;
        }
        if (type == EventTriggerType.BeginDrag)
        {
            Cancel();
            _startedFrame = Time.frameCount;
            _pointerId = data.pointerId;
            if (target.Equipment == 0 || !_canDrag(target.Equipment))
            {
                data.eligibleForClick = false;
                _scrolling = target.Scroll;
                _scrollPointer = data;
                if (!target.Viewport) _scrolling.OnBeginDrag(data);
                return;
            }
            _uid = target.Equipment; _dropped = false;
            data.eligibleForClick = false;
            _ghost(_uid, data.position);
        }
        else if (IsDragging && data.pointerId == _pointerId)
        {
            data.eligibleForClick = false;
            if (type == EventTriggerType.Drag) _ghost(_uid, data.position);
            else if (type == EventTriggerType.Drop && !_dropped && target.Character.HasValue)
            {
                _dropped = true;
                _drop(_uid, target.Character.Value);
            }
            else if (type == EventTriggerType.EndDrag) Cancel();
        }
        else if (_scrolling != null && data.pointerId == _pointerId)
        {
            if (type == EventTriggerType.Drag && !target.Viewport) _scrolling.OnDrag(data);
            else if (type == EventTriggerType.EndDrag)
            {
                if (!target.Viewport) _scrolling.OnEndDrag(data);
                _scrolling = null; _scrollPointer = null;
                _suppressClickFrame = Time.frameCount;
            }
        }
    }

    public void Tick()
    {
        if (!IsInteracting) return;
        var mouse = Mouse.current;
        if (!Application.isFocused || mouse == null ||
            (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
            mouse.rightButton.wasPressedThisFrame) { Cancel(); return; }
        if (mouse.leftButton.isPressed) { _releasedFrame = -1; return; }
        if (Time.frameCount <= _startedFrame) return;
        // Let EventSystem deliver this frame's Drop/EndDrag before recovering a lost release.
        if (_releasedFrame < 0) _releasedFrame = Time.frameCount;
        else if (Time.frameCount > _releasedFrame) Cancel();
    }

    public void Cancel()
    {
        if (IsInteracting) _suppressClickFrame = Time.frameCount;
        var scroll = _scrolling;
        var pointer = _scrollPointer;
        _uid = 0;
        _releasedFrame = -1;
        _scrolling = null; _scrollPointer = null;
        try { if (scroll != null) scroll.OnEndDrag(pointer); }
        finally { _cancel(); }
    }

    public void Clear() { Cancel(); _targets.Clear(); }
    public void Dispose()
    {
        _hook?.Dispose();
        _hook = null; _callback = null;
        Clear();
    }
}
