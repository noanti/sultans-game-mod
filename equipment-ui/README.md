# 苏丹的游戏：装备与人物一览

版本 **0.2.13**。左侧新增装备背包和人物表，支持换装、人物拖放、
详情、仪式与寻思。

当前玩家包面向 **Windows x64 Unity IL2CPP**，分为 AllInOne 与 PluginOnly。
两种包均直接解压到游戏根目录，再从 Steam 正常启动游戏。
包内没有专用启动器或安装脚本，不要求玩家安装 .NET SDK。

**Windows 版为开发预览：已完成编译和打包检查，尚未在 Windows 游戏进程中验证。**
目前不提供“复制到根目录即可运行”的 Mac 包。

## 选择与安装

| 下载包 | 适用情况 | 内容 |
| --- | --- | --- |
| `SultanEquipment-Windows-x64-AllInOne.zip` | 尚未安装 BepInEx | 官方 BepInEx 6.0.0-be.792+3448ef7、Windows x64 .NET 运行时、插件 |
| `SultanEquipment-Windows-x64-PluginOnly.zip` | 已安装相同或已确认兼容的 BepInEx 6 IL2CPP x64 | 仅插件与文档，保留已有加载器和配置 |

1. 关闭游戏，在 Steam 中选择「管理 → 浏览本地文件」。
2. 将所选 ZIP **直接解压到 `Sultan's Game.exe` 所在目录**，合并 `BepInEx/`。
   不要再套一层 `SultanEquipment/` 或压缩包名称目录。
3. 从 Steam 正常启动游戏。首次启动需生成 IL2CPP interop，黑屏或短暂无响应时等待完成。
4. 载入存档或开始新游戏后，左侧出现一览面板。

AllInOne 安装后的关键路径：

```text
Sultan's Game/
├── Sultan's Game.exe                         原有游戏
├── winhttp.dll                              自动加载入口
├── doorstop_config.ini
├── .doorstop_version
├── dotnet/                                  Windows 运行时
└── BepInEx/
    ├── core/                                加载器
    ├── licenses/SultanEquipment-loader/     第三方许可
    └── plugins/
        └── SultanEquipment/
            ├── SultanEquipment.dll
            ├── README.md
            └── THIRD-PARTY.md
```

PluginOnly ZIP 已包含 `BepInEx/plugins/SultanEquipment/` 的层级，因此也解压到
**游戏根目录**，不用手动定位插件目录。
`winhttp.dll` 随原游戏启动加载 BepInEx，BepInEx 再加载插件。
游戏内 JSON「模组目录」不会加载该 DLL。

## 兼容性与验证范围

- 游戏：Steam App ID **3117820**，64 位 Windows Unity IL2CPP。
- 加载器：官方 **BepInEx 6.0.0-be.792+3448ef7，Unity.IL2CPP-win-x64**，
  与 SultanSort 公布的加载器构建基线相同。
- 游戏模型参考：本机 Unity **2022.3.62f2** 的《苏丹的游戏》。
- 当前 Windows DLL 使用官方 Windows 加载器程序集及本机游戏生成的 interop 编译，
  不将 Mac 加载器、原生库或调试可执行文件装进 Windows 包。
- 尚需 Windows 实机验证本机生成 interop 的一致性、原生 hook、鼠标命中及全部交互。
  成功编译与 ZIP 检查不能代替这些验证。

沿用游戏现有存档目录，首次试用前备份自己的存档。
插件换装会改变游戏状态并调用游戏保存入口，不宣称“完全不改变存档”。

## 更新与卸载

更新：关闭游戏，将新 PluginOnly 包解压到游戏根目录，替换本插件 DLL。
如果以前手动把 DLL 放在 `BepInEx/plugins/SultanEquipment.dll`，
先移除该旧副本，确保只加载一个版本。

卸载插件：关闭游戏，删除 `BepInEx/plugins/SultanEquipment/` 即可。
其他 Mod 共用 BepInEx 时保留加载器。
确认没有其他插件且希望完整移除加载器时，再删除
`BepInEx/`、`dotnet/`、`winhttp.dll`、`doorstop_config.ini` 和 `.doorstop_version`。

## 功能与操作

- 上方未穿戴装备按名字宽度紧凑排列，每行最多 3 件，最多显示 3 行，
  超出滚动；装备少时人物表上移，空背包保留卸下接收区。
- 下方人物表只有名字、装备栏、状态，基础行高 36、间距 1、人物字号 17。
  已穿戴装备显示品级着色的类型图标；武器、衣服、饰品与珠宝复用
  游戏装备栏的原生图标，弓使用原生武器图标；猫、马、犀牛等动物各有图形。
  悬停显示装备原名及当前加成，人物名悬停显示实时属性。
- 人物名点击打开详情，贝姬夫人同时保留装备与人物身份，并在列表中出现一次。
- 红锁表示仪式进行中，禁止移动和换装；黄锁表示固定在未开始仪式中，
  禁止移动人物但允许换装；绿手支持按住拖动人物、松开放置。
  锁悬停显示仪式名，点击进入仪式；锁定人物排在末尾。
- 从背包拖装备到人物行可装备，从人物装备栏拖到其他人物可转交，
  拖回背包任意格子或空白处可卸下。沿用游戏的槽位、替换和仪式限制。
- 点击背包装备选中卡片，点击已穿戴图标打开持有者详情；
  可寻思人物名字后出现可点击的感叹号。
- 窗口采用原生黑金纹理与金色边框，右上角使用原生 X 按钮。
  拖动人物、打开详情、仪式或寻思时保持面板展开，仅点击 X 关闭。
- 背包与人物表独立滚动，
  侧栏内滚轮和拖动不会带动背景画布，侧栏外地图操作正常。
- 装备和人物拖动均支持右键、Esc 和失焦取消。

## 0.2.13 界面调整

- 「收起」替换为游戏原生 X 按钮。
- 移除透明度滑条及其配置逻辑，旧透明度设置不再影响页面。
- 复用原生黑金窗口背景、金色边框和分隔线，移除灰蓝底色。
- 武器、衣服、饰品与珠宝图标取自原生装备栏；插件只引用游戏资源，
  不随包复制游戏图片，不在卸载插件时销毁游戏共享图标。

## 0.2.12 修复

- 修复从一览面板拖动人物后，底部手牌（包括金币）偶尔无法拖动的问题：
  结束或取消拖动时补齐原生松开事件，让游戏恢复全部手牌的输入。
  只有未成功开始的拖动才恢复人物原先的临时输入状态。
- 滚动或装备拖动遗漏结束事件时，在松开鼠标后自动清理交互状态；
  清理留出一帧供游戏正常处理放置，避免影响装备落点。

## 日志

加载器日志通常为 `BepInEx/LogOutput.log`，部分构建使用 `LogOutput.txt`；
以本机实际生成的日志为准。

## 开发者构建与打包

以下只供维护源码，不属于玩家安装流程。
准备官方 Windows 加载器目录和目标游戏的 interop 后，在项目根目录构建：

```sh
dotnet build equipment-ui/SultanEquipment.csproj -c Release \
  -p:WindowsBuild=true \
  -p:RuntimeRoot="/本机缓存中的Windows加载器" \
  -p:InteropRoot="/Windows游戏/BepInEx/interop"
python3 equipment-ui/package.py \
  --binary "/本机缓存中的Windows加载器/build/bin/net6.0/SultanEquipment.dll"
```

打包器使用 Python 3.9+ 标准库，将固定官方加载器 ZIP 缓存在系统临时目录，
校验 SHA256 后生成两种包。也可用 `--loader` 指定已下载的同一构建，
或用 `--output` 指定输出目录。没有 Windows x64 构建时拒绝把 Mac DLL 代入。

分发包不含游戏程序、资源、interop、源码、测试插件、存档、缓存或开发脚本。
加载器和运行时来源、许可见 `THIRD-PARTY.md`。

Windows x64 编译已通过，零警告、零错误；打包回归为 9 项，
检查根目录解压、已有配置保留、可重复打包、错误架构拒绝、
加载器完整性和禁止混入启动器、安装脚本或游戏 interop：

```sh
PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s equipment-ui/tests -v
```

## Mac 状态

当前 Apple Silicon 实现依赖注入环境和单独签名的调试可执行文件，
尚不能通过仅复制文件到游戏根目录而自动加载。
按照目前“无启动器、无安装脚本”的分发要求，**不生成 Mac 玩家包**。
这不影响保留 Mac 上已验证的 UI 业务逻辑与本机开发环境。

原 Mac 调试工具移至 `development/macos/`，仅供开发者使用，不进入任何玩家包：

```sh
cd equipment-ui
dotnet build SultanEquipment.csproj
development/macos/launch.sh
```

Mac 旧版游戏内基线已通过 764 项检查。0.2.12 在隔离存档域通过 726 项
进程内回归，覆盖原生人物松开、取消、寻思槽放置、手牌恢复及红黄锁、
换装与界面逻辑；另已复现并验证金币卡在人物拖动后恢复原生拖拽。
本轮跳过环境无法可靠注入的屏幕输入与窗口缩放测试，真实鼠标命中、
悬停及拖放仍需实测。这些结果不代表 Windows 实机通过。
0.2.13 在相同隔离环境通过 728 项回归，新增原生 X、黑金可切片背景、
透明度控件移除与原生装备 Sprite 引用检查；同时检查了实际渲染画面。
开发约定与踩坑记录见项目根目录 `AGENTS.md`。
