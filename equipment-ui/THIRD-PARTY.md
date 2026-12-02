# 第三方组件与来源

Windows **AllInOne** 包随附官方 BepInEx Windows IL2CPP 加载器和运行时，
**PluginOnly** 不包含这些组件。Windows 包不使用 Mac 社区加载器或平台补丁。

## 固定分发来源

- 官方构建：[BepInEx 6.0.0-be.792+3448ef7 Unity.IL2CPP-win-x64 ZIP](https://builds.bepinex.dev/projects/bepinex_be/792/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.792%2B3448ef7.zip)。
- 构建源码：[BepInEx 提交 3448ef75c241d34293c72d27be0c69466f652d08](https://github.com/BepInEx/BepInEx/tree/3448ef75c241d34293c72d27be0c69466f652d08)，版权 © BepInEx Team。
- 原始 ZIP SHA256：`43ab6889490da347a0f35d4b740ec6c085b4aa0e7a6cec623dc484dd428b4aba`。
- 加载器、注入 DLL、运行时均保留官方 ZIP 中的原始文件内容；
  本项目另加插件、文档与许可文件，不改动上述第三方二进制。

完整许可文本位于 AllInOne 包的 `BepInEx/licenses/SultanEquipment-loader/`。
源码工程中的对应文件位于 `equipment-ui/licenses/`。
下列链接提供组件源码；许可文件保留原作者版权声明。

| 组件 | 版本 / 来源 | 许可 |
| --- | --- | --- |
| BepInEx | 上述固定提交 | LGPL-2.1 |
| Il2CppInterop | [1.5.3 / dbda1cb](https://github.com/BepInEx/Il2CppInterop/tree/dbda1cb353b0f4253345dc45136d170b9e50a5a0) | LGPL-3.0 |
| UnityDoorstop (`winhttp.dll`) | [4.6.0](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0) | LGPL-2.1 |
| Dobby | [官方加载器附带版本](https://github.com/jmpews/Dobby) | Apache-2.0 |
| .NET Runtime、Microsoft 辅助程序集 | [6.0.7 / 0ec02c8](https://github.com/dotnet/runtime/tree/0ec02c8c96e2eda06dc5b5edfdbdba0f36415082) | MIT 与随附 THIRD-PARTY-NOTICES |
| HarmonyX (`0Harmony.dll`) | [2.10.2](https://github.com/BepInEx/HarmonyX/tree/v2.10.2) | MIT |
| MonoMod RuntimeDetour、Utils 及辅助组件 | [22.07.31.01](https://github.com/MonoMod/MonoMod/tree/v22.07.31.01)；辅助组件见上游仓库 | MIT |
| Mono.Cecil | [0.11.4](https://github.com/jbevain/cecil/tree/0.11.4) | MIT |
| Cpp2IL、LibCpp2IL、StableNameDotNet、WasmDisassembler | [2022.1.0-development.1452 / 558ddd9](https://github.com/SamboyCoding/Cpp2IL/tree/558ddd98642010897d54316b51fbaa7889fda093) | MIT |
| AsmResolver | [6.0.0-beta.5 / 124e161](https://github.com/Washi1337/AsmResolver/tree/124e161a9bc0ebb83b4d97276ae3da3c9cfe2fc5) | MIT |
| AssetRipper.CIL | [1.2.2 / 06216e6](https://github.com/AssetRipper/AssetRipper.CIL/tree/06216e69825ccd6536dc17e9ca81c4d539ce9321) | MIT |
| AssetRipper.Primitives | [3.2.0 / d759b3d](https://github.com/AssetRipper/AssetRipper.Primitives/tree/d759b3db98bf2a1cb8c2181faf5d405610aac585) | MIT |
| Disarm | [2022.1.0-master.99 / 8574010](https://github.com/SamboyCoding/Disarm/tree/8574010015c8c56bb7faad7e407c50b0abe9cc72) | MIT |
| Iced | [1.21.0](https://github.com/icedland/iced/tree/v1.21.0) | MIT |
| Gee.External.Capstone / Capstone | [2.3.2](https://github.com/9ee1/Capstone.NET/tree/b90e380c14e857865c94a355954236e678bd557c) / [Capstone](https://github.com/capstone-engine/capstone) | MIT / BSD 及上游通知 |
| SemanticVersioning | [2.0.2](https://github.com/adamreeve/semver.net) | MIT |

## 仅用于 Mac 开发

本机 Mac 调试环境参考
[DadMych/fm26-player-export-macos](https://github.com/DadMych/fm26-player-export-macos/tree/463074f78ed86779cd5c72b5b3708fd1277ddbca)，
固定提交 `463074f78ed86779cd5c72b5b3708fd1277ddbca`，项目许可证 MIT，
版权 © 2026 TFP FM contributors。仅使用其加载器和依赖，不使用 FM26 插件。
其 arm64 Interop 补丁源码见原仓库 `docs/il2cppinterop-arm64.patch`；
本项目预加载器平台修正源码在 `runtime-patcher/Program.cs`。
这些开发环境组件不进入 Windows 玩家包。

两个玩家包均不包含游戏程序、游戏资源、生成的游戏 interop 或存档。
《苏丹的游戏》版权归其权利人，本项目无官方关联。
