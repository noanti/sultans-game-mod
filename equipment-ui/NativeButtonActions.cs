using System.Runtime.InteropServices;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP.Hook;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SultanEquipment;

internal sealed class NativeButtonActions : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void EventCall(IntPtr button, IntPtr data, IntPtr method);

    private readonly List<INativeDetour> _hooks = new();
    private readonly EventCall _originalClick;
    private readonly EventCall _originalSubmit;
    private readonly EventCall _originalEnter;
    private readonly EventCall _originalExit;
    private readonly ManualLogSource _log;
    private readonly Dictionary<IntPtr, Action> _actions = new();
    private readonly Dictionary<IntPtr, Action> _persistent = new();
    private readonly Dictionary<IntPtr, (Action<UnityEngine.Vector2> Enter, Action Exit)> _hovers = new();
    private readonly EventCall _clickCallback;
    private readonly EventCall _submitCallback;
    private readonly EventCall _enterCallback;
    private readonly EventCall _exitCallback;

    public NativeButtonActions(ManualLogSource log)
    {
        _log = log;
        _clickCallback = Click;
        _submitCallback = Submit;
        _enterCallback = Enter;
        _exitCallback = Exit;
        try
        {
            _hooks.Add(INativeDetour.CreateAndApply(
                NativeMethodPointer.Resolve(typeof(Button), "NativeMethodInfoPtr_OnPointerClick_Public_Virtual_New_Void_PointerEventData_0"),
                _clickCallback, out _originalClick));
            _hooks.Add(INativeDetour.CreateAndApply(
                NativeMethodPointer.Resolve(typeof(Button), "NativeMethodInfoPtr_OnSubmit_Public_Virtual_New_Void_BaseEventData_0"),
                _submitCallback, out _originalSubmit));
            _hooks.Add(INativeDetour.CreateAndApply(
                NativeMethodPointer.Resolve(typeof(Selectable), "NativeMethodInfoPtr_OnPointerEnter_Public_Virtual_New_Void_PointerEventData_0"),
                _enterCallback, out _originalEnter));
            _hooks.Add(INativeDetour.CreateAndApply(
                NativeMethodPointer.Resolve(typeof(Selectable), "NativeMethodInfoPtr_OnPointerExit_Public_Virtual_New_Void_PointerEventData_0"),
                _exitCallback, out _originalExit));
        }
        catch { Dispose(); throw; }
    }

    public void Bind(Button button, Action action) => _actions[button.Pointer] = action;
    public void BindPersistent(Button button, Action action) => _persistent[button.Pointer] = action;
    public void BindHover(Button button, Action<UnityEngine.Vector2> enter, Action exit) =>
        _hovers[button.Pointer] = (enter, exit);

    public void Clear()
    {
        _actions.Clear();
        _hovers.Clear();
    }

    private void Enter(IntPtr pointer, IntPtr data, IntPtr method)
    {
        _originalEnter(pointer, data, method);
        Hover(pointer, data, true);
    }

    private void Exit(IntPtr pointer, IntPtr data, IntPtr method)
    {
        _originalExit(pointer, data, method);
        Hover(pointer, data, false);
    }

    private void Hover(IntPtr pointer, IntPtr data, bool enter)
    {
        if (!_hovers.TryGetValue(pointer, out var hover)) return;
        try
        {
            if (!enter) { hover.Exit(); return; }
            var button = new Button(pointer);
            if (data != IntPtr.Zero && button.IsActive() && button.IsInteractable())
                hover.Enter(new PointerEventData(data).position);
        }
        catch (Exception error) { _log.LogError($"Equipment hover failed: {error}"); }
    }

    private void Click(IntPtr pointer, IntPtr data, IntPtr method)
    {
        _originalClick(pointer, data, method);
        if (data != IntPtr.Zero &&
            new PointerEventData(data).button == PointerEventData.InputButton.Left) Invoke(pointer);
    }

    private void Submit(IntPtr pointer, IntPtr data, IntPtr method)
    {
        _originalSubmit(pointer, data, method);
        Invoke(pointer);
    }

    private void Invoke(IntPtr pointer)
    {
        if (!_actions.TryGetValue(pointer, out var action) &&
            !_persistent.TryGetValue(pointer, out action)) return;
        try
        {
            var button = new Button(pointer);
            if (button.IsActive() && button.IsInteractable()) action();
        }
        catch (Exception error) { _log.LogError($"Equipment click failed: {error}"); }
    }

    public void Dispose()
    {
        for (var index = _hooks.Count - 1; index >= 0; index--) _hooks[index].Dispose();
        _hooks.Clear();
        Clear();
        _persistent.Clear();
    }
}
