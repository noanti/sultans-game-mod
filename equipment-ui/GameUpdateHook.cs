using System.Runtime.InteropServices;
using BepInEx.Unity.IL2CPP.Hook;

namespace SultanEquipment;

public sealed class GameUpdateHook : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void UpdateDelegate(IntPtr instance, IntPtr method);

    private readonly INativeDetour _hook;
    private readonly UpdateDelegate _original;
    private readonly Action _tick;

    public GameUpdateHook(Action tick)
    {
        _tick = tick;
        var target = NativeMethodPointer.Resolve(typeof(GameApplication),
            "NativeMethodInfoPtr_Update_Private_Void_0");
        _hook = INativeDetour.CreateAndApply<UpdateDelegate>(target, Update, out _original);
    }

    private void Update(IntPtr instance, IntPtr method)
    {
        _original(instance, method);
        _tick();
    }

    public void Dispose() => _hook.Dispose();
}
