using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.Runtime;

namespace SultanEquipment;

internal static class NativeMethodPointer
{
    public static unsafe IntPtr Resolve(Type type, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingFieldException(type.FullName, fieldName);
        var info = (IntPtr)field.GetValue(null)!;
        if (info == IntPtr.Zero) throw new InvalidOperationException($"{type.Name}.{fieldName} is null.");
        var target = UnityVersionHandler.Wrap((Il2CppMethodInfo*)info).MethodPointer;
        if (target == IntPtr.Zero)
            throw new InvalidOperationException($"{type.Name}.{fieldName} has no native pointer.");
        // The arm64 detour replaces 16 bytes. Reject short returns and tail-call stubs.
        if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
            for (var offset = 0; offset < 16; offset += 4)
            {
                var instruction = (uint)Marshal.ReadInt32(target, offset);
                if (instruction == 0xd65f03c0 || (instruction & 0xfc000000) == 0x14000000 ||
                    (instruction & 0xfffffc1f) == 0xd61f0000)
                    throw new InvalidOperationException($"{type.Name}.{fieldName} ends within 16 bytes.");
            }
        return target;
    }
}
