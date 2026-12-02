using Mono.Cecil;
using Mono.Cecil.Cil;

if (args.Length != 1 || !OperatingSystem.IsMacOS() ||
    System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture !=
    System.Runtime.InteropServices.Architecture.Arm64)
    throw new ArgumentException("Use RuntimePatcher <preloader.dll> on macOS arm64.");

using var assembly = AssemblyDefinition.ReadAssembly(args[0],
    new ReaderParameters { InMemory = true });
var method = assembly.MainModule.Types
    .Single(type => type.FullName == "BepInEx.Preloader.Core.PlatformUtils")
    .Methods.Single(method => method.Name == "SetPlatform");
var setter = method.Body.Instructions.Select(instruction => instruction.Operand)
    .OfType<MethodReference>().Single(reference =>
        reference.FullName.Contains("MonoMod.Utils.PlatformHelper::set_Current"));
method.Body.Instructions.Clear();
method.Body.Variables.Clear();
method.Body.ExceptionHandlers.Clear();
var il = method.Body.GetILProcessor();
il.Emit(OpCodes.Ldc_I4, 0x49 | 2 | 0x10000); // MacOS | Bits64 | ARM
il.Emit(OpCodes.Call, setter);
il.Emit(OpCodes.Ret);
assembly.Write(args[0]);
Console.WriteLine("Configured the isolated preloader for macOS arm64.");
