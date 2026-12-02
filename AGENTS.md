# 项目开发约定与已验证经验

## 工程边界

- `equipment-ui/` 是装备与人物一览 C# UI 插件；`mod/` 是独立的 JSON 示例模组，`tools/` 是它的校验、打包和安装工具。游戏的「模组目录」只加载 JSON，不会加载 UI 插件 DLL。
- Python 工具与打包脚本仅用标准库，兼容本机 Python 3.9；不要引入第三方依赖。直接编辑目标配置，不恢复已移除的 `new` 脚手架入口。
- `equipment-ui/.runtime/` 保存本机开发加载器、游戏生成的 interop、编译输出和调试实例；`.reference/config/` 是原版数据字典。禁止将本机缓存整体分发；Windows AllInOne 允许包含固定官方 Windows 加载器与其运行时。
- `equipment-ui/runtime-patcher/` 是必需的 Mac 平台修正源码，不能当成临时逆向文件删掉。`dist/` 由 `package.py` 生成。
- 本项目尚未实现代码热重载。覆盖磁盘 DLL 不会更新进程内已加载程序集；修改 C# 后必须关闭调试游戏并重新启动。

## 平台与加载器

- 已验证的是 macOS Apple Silicon、Unity IL2CPP。原游戏包含原生 ARM64 `GameAssembly.dylib` 和 `il2cpp_data/`，不带 Mono 或 `Assembly-CSharp.dll`。
- 不要据此断言无法写 C# Mod：当前兼容加载器注入 .NET Runtime 后，插件经 interop 调用 Unity 和游戏对象。游戏自身的运行时与插件注入的运行时是两个层次。
- 已验证的 Mac 开发环境使用 `development/macos/setup-runtime.sh` 固定提交的社区 arm64 加载器与 `runtime-patcher/`。不能仅凭官方最新构建声称已适配本游戏；须独立验证其架构、注入入口及签名限制。
- Mac 调试启动器只复制并签名可执行文件，链接原版资源；不要修改或重签整个 Steam 游戏包，也不要要求关闭 SIP。先启动 Steam，直接运行原版 `.app` 可能因 `RestartAppIfNecessary returned true` 退出。
- 新运行目录默认 `UnityLogListening = true`，会通过 `IL2CPPUnityLogSource` 触发 ClassInjector，导致 `GenericMethod_GetMethod_Hook.FindTargetMethod` 报 `Sequence contains no elements`、链式加载失败。启动器必须在每次启动前设置 `[Logging] UnityLogListening = false`，覆盖已有配置或播种首次配置；游戏日志仍由 `Player.log` 读取。只测试旧运行目录会漏掉此问题。
- 固定保留 **1280×720 窗口模式**与标题栏。游戏会用 PlayerPrefs 覆盖 Unity 启动参数，因此启动器同时写入游戏的窗口配置。
- `Application.runInBackground = true` 只能在运行中设置；没有对应的 Unity 命令行参数。后台效果必须实机确认。
- Windows 使用 SultanSort 公布的官方 BepInEx **6.0.0-be.792+3448ef7 Unity.IL2CPP-win-x64** 基线。重新引用官方程序集并编译 x64 DLL，不能直接把 Mac DLL 塞入 Windows 包；使用 Mac 本机同版本 interop 编译的预览仍需 Windows 本机生成 interop 和最小加载验证。
- Windows 的托管模型/UI 逻辑可供移植；原生 hook、调用约定与方法布局必须独立核验。AllInOne 随包携带加载器，PluginOnly 依赖玩家已有兼容加载器，JSON 模组入口不能替代它。
- 用户最新分发要求：只提供 **AllInOne / PluginOnly** 两种游戏根目录 ZIP；玩家直接解压并从 Steam 启动，不增加启动器或安装脚本，不要求安装 SDK。PluginOnly 也包含 `BepInEx/plugins/SultanEquipment/` 层级。
- Mac 当前实现不满足仅复制到根目录自动加载的要求，不生成此类 Mac 玩家包；原脚本仅留在 `development/macos/` 供作者调试，不进入玩家包。不能偷偷加入 Mac 启动步骤或冒充跨平台支持。

## 原生调用与刷新

- Unity UI 与游戏对象操作只在游戏主线程执行；`GameUpdateHook` 在原生 Update 完成后调用插件。变化 hook 只置线程安全 dirty 标记，下一帧合并刷新。
- 主要刷新依赖装备、属性、仪式及读档变化；保留 10 秒校验覆盖直接修改列表/字典的情况，不能退回 500ms 主轮询。相同快照不重建表格。
- 原生回调的 ABI、参数顺序、原方法调用和托管 delegate 强引用必须保留。不要为缩短代码将不同签名强行合并。
- Mac ARM64 跳转桩需要至少 16 字节。解析方法时检查短函数；`Datapool.ClearPlayer` 只有 12 字节，覆盖它曾导致游戏退出；部分 setter 只有 8 字节，也必须跳过。
- `EventTrigger.OnBeginDrag` 等是短尾调用桩；应 hook 完整的 `EventTrigger.Execute`。变化 hook 装不上时记录并隔离错误，不能让整个插件停止。
- Mac 核心和已核验的 Windows .792 核心均依赖 `MonoMod.RuntimeDetour 22.7.31.1`：虽然插件没有直接使用其命名空间，它仍是 `INativeDetour` 基接口 `IDetour` 的编译依赖，删除会触发 CS0012。Windows .792 实际使用 Il2CppInterop **1.5.3**，Mac 开发核心为 **1.5.1**；Windows 构建必须引用前者，不需要加入该构建未包含的 `MonoMod.Core`。
- 初始化失败或读模型失败后保留刷新请求并延迟重试，避免非致命异常中断任务。

## 模型与交互的坑

- 从当前 `GameApplication.datapool.player` 读取实时状态，用 `Card.GetTag()` 取实例值，不能用存档快照或静态配置替代实时属性。
- 按实例 UID 去重；库存只包含玩家真正持有、数量大于零的装备，包含人物身上的装备，不显示模型里尚未取得的卡牌。
- 人物列表必须包含贝姬夫人：她兼具装备和人物身份，被装备后仍显示一次，并继承持有者的仪式锁定状态。
- 必须区分三态：进行中仪式为红锁，禁止移动人物和换装；未开始仪式的固定吸附槽 `open_adsorb` 为黄锁，禁止移动人物但允许换装；自由状态为绿手。普通可移动仪式槽不算锁定。
- 关闭仪式界面不会解除模型锁定；判定应读取仪式模型，而非依赖当前显示的 UI。
- 卡片池 `isValid` 是临时输入禁用，不是锁定。混用曾导致全部人物无法拖动。拿起时按模型与原生卡槽判断并暂时启用输入；仅未成功开始拖动时恢复原值，成功拖动后的状态交给游戏原生释放流程。
- 原生 `CardDropManager.CardGrabbed` 会禁用其他手牌，金币和其他背包也受影响；`CardReleased` 才会恢复输入。`CardController.OnEndDrag` 不发送释放事件，必须先调用 `OnPointerUp`，再放置并结束拖动。用 `dragProcessed` 避免重复释放；不要在释放后把旧 `isValid=false` 写回，也不要无条件强制所有卡片有效而绕过模型锁定。
- 自定义滚动和装备拖动不能只依赖 `EndDrag`：在松开、失焦、右键、Esc、面板隐藏或销毁时清理交互状态，并结束原生 `ScrollRect` 拖动。松开兜底留出一帧，让 EventSystem 先发送正常 `Drop/EndDrag`，避免在放置事件前清掉装备 UID。
- 寻思条件用独立 Rite/ConditionContext 评估，不移动实际寻思槽；纯文案反应不算可触发寻思事件。
- 换装提交时重新验证双方的当前状态、持有者和原生槽位，沿用游戏的替换、回收、事件更新和保存入口。
- 背包装备点击选中卡片；已穿戴装备点击打开持有者详情。人物名点击详情；人物拖拽仅由绿色手柄发起。
- 拖拽人物、点击详情、仪式、装备或寻思时保持面板展开。游戏中只有点击右上角 X 关闭面板；离开游戏时可以隐藏整个 UI。
- 侧栏内的滚轮、拖动不能带动背景画布；从侧栏开始的拖动捕获至释放。侧栏外地图操作和程序触发的镜头定位仍应工作。

## UI 保持事项

- 面板贴最左侧，展开时隐藏「一览」标签，宽度不超过画面 1/5；参考尺寸 256×518。
- 背包按名字宽度紧凑排列，每行最多 3 件、最多显示 3 行，超出滚动；装备少时人物表上移，空背包保留卸下接收区。
- 人物列只有名字、装备栏、状态；基础行高 36、间距 1、人物字号 17，锁定人物排末尾。空装备栏留白。
- 人物装备栏使用实时品级着色的类型图标，武器（含弓）、衣服、饰品和珠宝使用 `CardInfoNewController.EquipSlotPrefab` 中 `CardEquipSlotController.Types[type][1]` 的原生已装备图标，动物保留独立图形。按原始卡牌名称、ID 和描述识别种类，用户改名不应改变图标。
- 人物名悬停显示当前数值属性；装备悬停显示原名与加成；锁悬停显示仪式名并可点击；可寻思时名字后显示感叹号。
- 青铜绿色、白银略偏蓝；不增加装备原名常驻列、属性加成列、数量、说明文字或透明度控件。
- 窗口复用原生黑金纹理、金色边框和分隔线，关闭使用原生 X。0.2.13 已删除透明度滑条、配置读取及 `NativeSliderActions`；旧 `BackgroundOpacity` 不得继续影响页面。
- 原生存在多个同名 `bg`、`close` Sprite，不要只按名称匹配。关闭按钮取自 `GameController.CardInfoPanelPrefab`，背景取自设置窗口 `SettingsPanelNew/PanelBG/Group2/KeyMapKeyboard` 的可切片黑金边框；`NativeOverviewSkin` 持有原生引用，不复制游戏图片到分发包。
- 收起面板时缓存最新快照，展开后才创建、测量文字。未激活的 TMP 尚未 Awake，提前测量曾导致名字消失及装备标签宽度错误。
- 同类图标共享纹理；只销毁插件生成的动物 sprite 和 texture，原生窗口及装备 Sprite 归游戏所有，释放 UI 时只清空引用。绘制动物图标时批量写入像素，避免逐像素跨 IL2CPP 调用。

## 验证与存档

- 修改后执行 `dotnet build equipment-ui/SultanEquipment.csproj`；JSON 工具测试为 `cd tools && PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests`。
- 原生回归应覆盖换装/转交/卸下、红黄锁、人物拿起/放置/取消、详情/仪式/寻思、面板不自动关闭、品级/属性刷新、图标、折叠后文字与背景输入隔离。
- 游戏内回归脚本保存在作者本机临时目录，不属于分发代码；临时目录可能被系统清理，报告不能据此宣称其他机器可复现这些测试。
- 每次验证前重新备份**当时最新**的调试 `SAVEDATA/`。不要复用旧备份，也不要在用户继续游玩后覆盖其新操作。
- 自动化会修改测试卡牌与存档，必须先停游戏，备份、装测试夹具，验证后停游戏、恢复并检查文件，再移除测试插件，最后重开正常版本。
- 更安全的本机回归采用单独应用标识和存档域，例如 `local.sultan.dragverification`；测试夹具仅写入该域，运行时检查 `Application.persistentDataPath`，不停止用户当前游戏、不覆盖用户存档。
- 隔离加载器的 `interop/` 必须复制成独立目录，禁止链接作者目录后允许生成器更新；生成器会删除旧文件，曾连带清空共享缓存。已有完整缓存可设置 `UpdateInteropAssemblies=false`，但不能把残缺缓存当作可用。
- 0.2.12 隔离存档回归通过 726 项，原生松开、取消及实际寻思槽放置会恢复全部手牌；启动失败恢复旧输入值、离开游戏自动取消也已核验；独立前后对照确认金币卡恢复拖动。本轮屏幕输入注入状态不可靠，已明确跳过对应镜头、鼠标移动/射线与窗口缩放阶段，不得写成完整 764 项或真实鼠标测试通过。
- 0.2.13 同域回归通过 728 项，新增原生关闭按钮、可切片黑金背景、去透明度和原生装备 Sprite 指针一致性检查，并检查了实际渲染画面；仍不代表真实鼠标拖放或 Windows 实机通过。
- 启动器使用独立存档域 `local.sultan.equipmentdebug`，不会自动复制原存档。首次导入由用户显式复制；不要把调试存档冒充原档。
- 桌面模拟点击此前未被游戏响应，不能把它当功能失败或声称真实鼠标测试通过。进程内调用验证逻辑；实体鼠标悬停、命中与拖放仍需实测。
- GUI 可能因辅助功能权限（osascript -1719）或锁屏状态变化失败；必要时由用户执行界面操作，不反复调用失效工具。
- 日志首选 `.runtime/Player.log` 与 `.runtime/BepInEx/LogOutput.log`；JSON 模组加载问题看原游戏 ModLogger。静态校验不能代替运行时语义验证。

## JSON 配置

- 解析容忍字符串外 `//` 注释并检测重复键；原版真实存在重复键，引擎按后者覆盖。
- 自定义 ID 默认 5900000–5999999，支持 `SULTAN_MOD_ID_MIN/MAX`。仪式 23 个必填字段、事件 `op1/op2` 对应 `case:op1/op2` 分支必须闭合。
- 用 `.reference/config/` 查原版 ID 和引用；腾讯文档动态说明页不能作为已抓取来源。配置模式应以真实原版和上架模组为依据。
- 安装 JSON 模组目标可用 `SULTAN_MOD_DIR`，原版参考目录可用 `SULTAN_REFERENCE_DIR`；直接手写配置即可。

## 整理与发布

- 删除代码前检查实际引用、原生 ABI、运行时反射和回归脚本；可以移除未消费字段、重复构造与旧脚手架，但不能仅凭没有直接 using 就删程序集依赖。
- 只清理明确的中间产物、旧日志和临时逆向文件；保留运行时、interop、有效存档和用户配置。
- 打包执行 `python3 equipment-ui/package.py`，默认读取 `equipment-ui/dist/windows/SultanEquipment.dll`，或通过 `--binary` 提供明确的 Windows 构建。打包器拒绝非 Windows x64 托管 DLL，校验固定官方加载器 ZIP 的 SHA256。
- AllInOne 包含官方 Windows 加载器、运行时、本插件与许可文档；PluginOnly 仅包含本插件及文档，不覆盖已有核心或配置。两种包均不加顶层包装目录，不包含游戏程序/资源/interop、源码、安装脚本、启动器、测试存档和临时插件。
- 官方 Windows ZIP 的自动启动配置已核验：`General.enabled=true`、入口为 `BepInEx\core\BepInEx.Unity.IL2CPP.dll`，CoreCLR 为 `dotnet\coreclr.dll`，运行时版本 6.0.7、Doorstop 4.6.0。AllInOne 保留官方原文件字节，并另加 `BepInEx/licenses/SultanEquipment-loader/` 的完整许可文本。
- Windows DLL 使用官方核心编译，元数据确认 AMD64、插件 ID `local.sultan.equipment`；编译零警告、零错误。9 项打包回归命令为 `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s equipment-ui/tests -v`。实际两包的 CRC、根目录解压、已有存档与配置保留、官方文件字节一致和重复打包结果均已核验；这些结果不代表 Windows 游戏进程或鼠标交互验证通过。
- 本机 Python 3.9 的默认 CA 路径曾导致 HTTPS 验证失败；打包器在系统证书文件存在时补充 `/etc/ssl/cert.pem`，保持证书校验。官方构建服务对默认 Python User-Agent 曾返回 403；不要通过关闭 TLS 校验绕过，维护时可显式提供已下载且 SHA256 一致的 `--loader`。
- 更新插件版本、README 和分发 DLL；校验 ZIP 的 CRC 与 DLL 一致性。不要自动提交或发布。
