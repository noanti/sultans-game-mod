using System.Runtime.InteropServices;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP.Hook;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SultanEquipment;

internal sealed class OverviewInputGate : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void UpdateCall(IntPtr instance, IntPtr method);
    private readonly INativeDetour _hook;
    private readonly UpdateCall _callback;
    private readonly Func<Vector2, bool> _contains;
    private readonly Func<bool> _interacting;
    private bool _captured;
    private bool _reported;

    public OverviewInputGate(Func<Vector2, bool> contains, Func<bool> interacting, ManualLogSource log)
    {
        _contains = contains; _interacting = interacting;
        UpdateCall original = null!;
        _callback = (instance, method) =>
        {
            try
            {
                if (BlocksCamera())
                {
                    var camera = new DesktopCameraController(instance);
                    camera.mouseMove = false;
                    // MoveTo animations precede manual input in the native Update method.
                    if (camera.moveTimeTotal <= 0) return;
                }
            }
            catch (Exception error)
            {
                if (!_reported) log.LogError($"Overview input isolation failed: {error}");
                _reported = true;
            }
            original(instance, method);
        };
        _hook = INativeDetour.CreateAndApply(NativeMethodPointer.Resolve(typeof(DesktopCameraController),
            "NativeMethodInfoPtr_Update_Private_Void_0"), _callback, out original);
    }

    private bool BlocksCamera()
    {
        var pointer = UnityEngine.InputSystem.Pointer.current;
        var over = pointer != null && _contains(pointer.position.ReadValue());
        var held = pointer?.press.isPressed ?? false;
        var interacting = _interacting();
        if (!held && !interacting) _captured = false;
        else if (interacting || (over && (pointer?.press.wasPressedThisFrame ?? false))) _captured = true;
        return over || interacting || _captured;
    }

    public void Dispose() { _hook.Dispose(); _captured = false; }
}
