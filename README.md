# 苏丹的游戏 Mod

当前主要项目为 **装备与人物一览 UI 插件**，版本 0.2.13。
玩家包改为 Windows x64 的 **AllInOne** 和 **PluginOnly**：

- 未安装 BepInEx：[下载 AllInOne](https://github.com/noanti/sultans-game-mod/releases/download/v0.2.13/SultanEquipment-Windows-x64-AllInOne.zip)。
- 已有兼容的 BepInEx 6 IL2CPP x64：[下载 PluginOnly](https://github.com/noanti/sultans-game-mod/releases/download/v0.2.13/SultanEquipment-Windows-x64-PluginOnly.zip)。

两种包均直接解压到 `Sultan's Game.exe` 所在目录，合并 `BepInEx/`，
然后从 Steam 正常启动。无额外启动器，无安装脚本，不要求玩家安装 .NET SDK。

**当前 Windows 包为未实机验证的开发预览。**
Mac Apple Silicon 暂无满足“复制即用、无启动器”的玩家包。
完整安装、升级、卸载、兼容性和验证范围见 [插件 README](equipment-ui/README.md)。
本次更新与验证范围见 [0.2.13 发布说明](docs/releases/v0.2.13.md)。
所有安装包见 [GitHub Releases](https://github.com/noanti/sultans-game-mod/releases)。

## 项目目录

```text
equipment-ui/                  C# UI 插件、Windows 双包打包器
equipment-ui/development/      仅供开发者的工具，不分发给玩家
equipment-ui/runtime-patcher/  原 Mac 平台修正源码
mod/                          独立的 JSON 示例模组
tools/sultanmod/               零依赖 Python JSON 校验、打包、安装工具
tools/tests/                   JSON 工具单元测试
.reference/                   本机原版配置字典（不分发）
```

开发约定、功能要求、验证方法与踩坑记录见 [AGENTS.md](AGENTS.md)。
构建、打包及测试命令见 [插件开发说明](equipment-ui/README.md#开发者构建与打包)。

## JSON 示例模组工具

Python 3.9+，仅用标准库。可直接编辑 `mod/config/`：

```sh
PYTHONPATH=tools python3 -m sultanmod.cli lint
PYTHONPATH=tools python3 -m sultanmod.cli pack
PYTHONPATH=tools python3 -m sultanmod.cli install --target "/游戏内模组目录"
cd tools
PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests
```

JSON 示例的 Mac 与 Windows 安装方式相同：在游戏内点击
「小刷子 → 模组目录」获取实际目录，提供给 `--target` 或 `SULTAN_MOD_DIR`。
这套工具不安装 C# UI 插件。
