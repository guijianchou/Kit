# Kit 加载速度与稳定性审查 — 2026-11-30

审查基线：Kit **3.8.1**，提交 `b7fcc511f5050989baaa82b67ce074c18c32b575`；上游参考为本地 `Source/PowerToys-0.102.3101`。目标是降低首次打开、再次唤出和页面切换延迟，同时改善长时间运行、配置交付和进程退出可靠性；允许为有效缓存与预热增加内存。

建议先处理 **Awake 配置热更新、WinGet IPC 容量、Localserver 退出预算、AI Hub 首开同步初始化**，然后收敛 IPC/设置并发，再做驻留与预热。当前工程已经有大量有效优化，直接全量同步上游或一味增加后台并发都不合适。

本次对产品保持只读，仅新增此报告；没有修改产品代码、配置或构建产物，没有提交 Git，没有启动 Kit 或业务服务。执行了一个隔离 Windows 文件监听实验和一个纯内存 IPC 容量验证。**没有运行完整构建、单测、产品端到端回归或性能基准，不给出实际启动耗时或加速比例。**

**覆盖与证据边界**

| 范围 | 本次检查重点 |
| --- | --- |
| Runner / native common | 启动顺序、模块装载、生命周期执行器、托盘、Settings/QuickAccess 进程管理、双向 IPC、配置持久化与监听 |
| Settings / QuickAccess | App/窗口/导航、全部主要页面缓存、General/Home/AI 使用量、字体与本地化扫描、隐藏和退出路径 |
| 七个 Kit 模块 | Awake、LightSwitch、Localserver、UDPtest、NetMap、AIHub、Winget 的加载、任务、状态发布及退出链路 |
| 共享 AI 与 AIHub | 配置快照、存储锁、引擎创建、就绪状态、使用量存储、证据缓存、审计和周报生命周期 |
| 更新与构建 | 更新器入口/事务恢复结构、公共构建属性、Release 构建与 staging、现有性能/生命周期测试入口 |
| PowerToys | 深入对照 Kit 使用的 Runner/common/Settings/QuickAccess/Awake/LightSwitch；对其余模块做结构与可迁移策略筛选 |

这是以当前产品执行路径为中心的全项目审查，**不等于对 PowerToys 所有未接入模块逐文件、逐行验证，也不代表不存在其他问题**。旧审计仅用于找线索，以下结论都重新核对了当前源码。P1 表示优先修复的实际功能或明显响应风险，P2 表示后续可靠性或性能改进；“候选”需要测量后决定。

**优先修复的问题**

1. **[P1 / 已做隔离行为验证] Awake 漏掉原子替换配置通知。**

   [Awake 监听配置](C:/Users/Zen/Repos/Codings/Kit/src/modules/awake/Awake/Program.cs:501) 只使用 `LastWrite | CreationTime` 并订阅 Changed/Created；[Kit JSON 保存](C:/Users/Zen/Repos/Codings/Kit/src/common/utils/json.h:53) 已改为临时文件 + `MoveFileExW(REPLACE_EXISTING | WRITE_THROUGH)`。页面发送的配置经过原生模块保存后，运行中的 Awake 可以继续使用旧策略。Settings 中的 Awake 页面监听也没有完整处理重命名。

   隔离实验在临时目录连续替换同一 `settings.json` 三次：现有监听 **0 次事件**；加入 FileName 和重命名处理的对照 **6 次事件（Deleted、Renamed 各三次）**；最终内容正确，实验目录已删除。证明的是底层通知契约，尚未跑 Awake 产品 UI 端到端回归。

   [上游 JSON 保存](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/common/utils/json.h:35) 仍是原地写入，因此这是 Kit 改写保存方式后未同步调整消费者的回归。通用 [native FileWatcher](C:/Users/Zen/Repos/Codings/Kit/src/common/SettingsAPI/FileWatcher.cpp:29) 也仅监听 LastWriteTime，影响 LightSwitch；LightSwitch 有分钟 tick 重读兜底，Awake 没有同等兜底。

   建议保留原子写入，统一监听 FileName/LastWrite、重命名和删除重建；把一次替换产生的多个事件合并为一次后台重读，并处理 watcher Error 后重新同步。验收应覆盖修改模式、保持屏幕、原子替换、删除重建和连续快速修改。

2. **[P1 / 容量约束已验证] WinGet 合法批量结果会超过 IPC 报文上限。**

   [完成队列项](C:/Users/Zen/Repos/Codings/Kit/src/modules/Winget/WingetService/WingetServiceQueue.cs:364) 同时把结果保留在 Queue 与 History；每项最多保留 16,384 字符输出，队列允许 50 项、历史允许 100 项。[GetStatus](C:/Users/Zen/Repos/Codings/Kit/src/modules/Winget/WingetService/WingetServiceRuntime.cs:59) 返回完整数据，而 [管道读取器](C:/Users/Zen/Repos/Codings/Kit/src/common/ManagedCommon/ServiceHost/KitServicePipe.cs:196) 最多接受 1,048,576 字符。

   当 50 个完成项各保留允许的 16,384 字符输出时，仅 Queue 与 History 中的输出就有 `50 × 16,384 × 2 = 1,638,400` 字符，已经超限。纯内存构造同结构摘要响应得到 payload **1,660,363** 字符、简化 envelope **1,664,597** 字符；这不是实际服务序列化的精确长度，但只算 ASCII 输出也足够证明容量冲突。[磁盘存储裁剪](C:/Users/Zen/Repos/Codings/Kit/src/modules/Winget/WingetService/WingetStateStore.cs:96) 只裁存盘副本，不改变 live state。客户端异常会被映射成 ServiceUnavailable，活着的服务因此可能持续“不可用”。

   建议把状态摘要、包列表、历史、输出详情分开，按需分页并带 revision；以实际 wire 大小约束每条响应。当前每秒全量同步与逐字符 `ReadAsync` 也应一起改成有界分块读取和增量更新。单独放大消息上限不能消除重复传输和之后再次超限的问题。验收包括 50 项队列、100 项历史、长中英文输出及大包列表。

3. **[P1 / 源码确认，未运行慢退出服务] Localserver 的宿主强杀期限早于业务退出期限。**

   [原生停止 Worker](C:/Users/Zen/Repos/Codings/Kit/src/modules/Localserver/LocalserverModuleInterface/dllmain.cpp:319) 只等 8 秒便强杀；[Worker StopAllAsync](C:/Users/Zen/Repos/Codings/Kit/src/modules/Localserver/LocalserverWorker/ServiceSupervisor.cs:288) 串行等待服务停止。[ServiceRunner](C:/Users/Zen/Repos/Codings/Kit/src/modules/Localserver/LocalserverLib/Engine/ServiceRunner.cs:1043) 每项采用独立 StopTimeoutSec，模型默认 10 秒，合法范围 1–3600 秒，之后还可能有 2 秒强停确认和 1 秒输出收尾。

   触发条件是没有存活 Settings 帮助停止，且 Worker 监督的服务能接受窗口关闭请求，但单个或多个服务实际停止时间累计超过 8 秒。没有可用优雅退出通道的服务会立即进入强停，不能将其视为必然等待整个 StopTimeoutSec。[进程所有权保存后](C:/Users/Zen/Repos/Codings/Kit/src/modules/Localserver/LocalserverLib/Engine/ServiceRunner.cs:1743) Job 已关闭 kill-on-close，杀 Worker 不会自动杀业务服务，可能留下退出后仍运行的进程。ownership 仍可在下次恢复，不能描述成永久失去所有权。普通关窗有活动服务时可能保留 Settings，因此不以普通关窗作为必现前提。

   建议在 Worker 内以统一截止时间、有界并发停止进程树，返回明确退出确认；Native 超时处理应覆盖已验证归属的服务树。不要用再扩大一个固定等待时间代替生命周期协议。

4. **[P1 / 冷导航路径确认] AI Hub 字段初始化绕过了已有异步初始化。**

   [AIHubPage](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/AIHubPage.xaml.cs:47) 在 `InitializeComponent` 前同步创建 VM；[VM 字段](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.cs:156) 立即创建 `OptimizationAnalysisService`，其 [默认构造函数](C:/Users/Zen/Repos/Codings/Kit/src/modules/AIHub/AIHubLib/Services/OptimizationAnalysisService.cs:52) 获取 `AiHubEngine.Current`。首次直接打开 AI Hub 会在 UI 线程创建共享引擎，或等待另一线程持有的引擎工厂锁。

   引擎初始化会构造设置/策略存储；[AiHubStorageFiles](C:/Users/Zen/Repos/Codings/Kit/src/common/AiHub/Storage/AiHubStorageFiles.cs:30) 构造即获取跨进程锁并恢复事务，锁期限 10 秒。另一个 [VM 字段](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.cs:161) 直接构造 SecurityPolicyService，也会同步检查/迁移策略，即使引擎已经预热仍有这段工作。源码证明存在阻塞路径，不代表每次首开都等 10 秒。

   建议将这些服务构造纳入共享初始化 Task，先展示页面基本结构，异步完成后注入服务；保留单实例服务和页面缓存。现有 General 的 `AiHubViewModel.LoadConfigurationAsync` 已经移到后台，应沿用它而非另起初始化路径。测试必须覆盖新进程直接打开 AI Hub，不能只测先打开 General 后的 AI Hub。

**设置一致性与 IPC 稳定性**

5. **[P2 / 可达并发风险，未做时序复现] Settings 启动线程读取共享可变状态并回写旧快照。**

   [settings_window.cpp:818](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp:818) 创建后台线程，在 [480 行](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp:480) 获取 GeneralSettings、507 行写回文件；读取涉及全局字符串/标志、模块容器及 [无锁 startup 缓存](C:/Users/Zen/Repos/Codings/Kit/src/runner/general_settings.cpp:85)。主线程同时可以处理 QuickAccess/托盘/模块变更，并延迟插入 modules。启动线程的生命周期锁没有保护这些数据。

   风险包括无锁读写及启动快照覆盖稍后的配置。上游也有后台读写模式，Kit 的缓存和延迟装载使共享访问更多。建议主线程生成不可变 launch context，后台仅处理进程/IPC；配置单写者或按 revision 条件更新。增加并发启动、切开关和磁盘最终值一致性测试。

6. **[P2 / 关闭竞态] Settings 普通退出没有等待设置 IPC 交付。**

   General 变化经 [SendConfigMSG](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/GeneralViewModel.cs:1187) 到异步输出队列，Send 返回不代表 Runner 已保存；[普通关闭](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/MainWindow.xaml.cs:277) 最终直接 `Application.Current.Exit()`。现有 FlushPendingSettingsAsync 只由 Localserver 注册，不是全局 IPC flush。修改后立即关闭、发送线程尚未完成时，有丢失最近设置的窗口。

   建议统一异步关闭协调器，以 Runner 已确认的 revision 为准完成退出；重试、超时和未交付状态要可见。扩大驻留时间能减少触发，但不能代替交付确认。测试发送线程受阻时快速修改并关闭，再检查 Runner 和磁盘最终值。

7. **[P2 / 故障隔离] 原生 IPC 输出队列无总容量，忙管道与在途写缺总期限。**

   [async_message_queue.h](C:/Users/Zen/Repos/Codings/Kit/src/common/interop/async_message_queue.h:25) 无条数/字节预算；[发送线程](C:/Users/Zen/Repos/Codings/Kit/src/common/interop/two_way_pipe_message_ipc.cpp:531) 串行消费。缺失服务器有 5 秒期限，但 busy 路径没有总截止时间，491 行在途写可无限等待。接收进程挂起但未退出时，后续消息可能阻塞并继续堆积。单包上限、接收处理器限额和退出取消已经存在，但不约束发送队列。

   建议为队列加条数与字节预算；状态快照可按类别覆盖为最新值，动作/请求必须保序并报告拒绝或失败；发送需统一 deadline 和取消。上游同样存在该模式，不应将照搬作为可靠性证明。

**明确可减少的加载和交互工作**

8. **[P2] 一次普通设置变化会触发不必要的 Task Scheduler 工作和完整备份预检。**

   General 每次发全量配置，[Runner](C:/Users/Zen/Repos/Codings/Kit/src/runner/general_settings.cpp:406) 只检查 startup 字段是否存在，未检查值是否变化，就同步进入计划任务创建/删除并使缓存失效。该逻辑在主线程执行，启动阶段也会调用。现有“任务已匹配不重新注册”和 30 秒查询缓存应保留，但仍有 COM 连接/查询。

   同时 [GeneralPage](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/GeneralPage.xaml.cs:299) 每次启动新的 Task，延迟 500ms 后执行完整 DryRunBackup；延迟不是 debounce。连续修改会排入多个任务，在 [同一备份锁](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI.Library/SettingsBackupAndRestoreUtils.cs:833) 下反复枚举、读配置、导出 AI 备份并比较 JSON。这些结构主要继承上游，Kit 的 AI 备份增加了成本。

   建议只对启动项实际变化调用后台串行维护器；备份预检使用一个在途任务加一个待刷新标志，并缓存输入文件指纹。实际耗时收益需基准确认。

9. **[P2] AppearanceService 节流后仍因普通布局变化重复扫描视觉树。**

   [LayoutUpdated](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/AppearanceService.cs:284) 每次安排发现扫描；120ms 合并、2ms/64 步批次已经避免一次长时间阻塞，但 [扫描仍从根开始](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/AppearanceService.cs:369)，CPU/图表等数值更新也触发它。不能称为“每帧同步全树扫描”，准确问题是节流后的重复全树工作。

   建议保留元素注册表和字体/语言版本机制，新增页面、模板、列表实现、展开器和弹出层只扫描新增子树。普通数值引发布局不重做控件发现。验收必须覆盖动态新增控件及实时字体/语言变化。

10. **[P2] NetMap 隐藏时仍提交探测快照更新 UI。**

    [SetPageActive](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs:917) 隐藏仅取消数据库更新；[OnSnapshot](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs:988) 每份快照排队，当前快照会更新卡片、hops、属性和 MapChanged。已有 session.Current 校验能丢弃过期数据，地图也有非当前页面 guard；仍缺隐藏期间只保存最新快照、只排一个 UI 回调的机制。

    建议参考 UDPtest 已有的可见性门控和合并投递；后台探测与最新状态继续保留，返回页面时一次应用。最小化也应纳入可见性。路由 generation 变化对 AI 取消的处理必须保持，不能简单跳过整个状态更新。

11. **[P2] Localserver 首次导航仍同步读密钥并做 DPAPI 解密。**

    [构造链](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs:1437) 直接调用 InitializeAsync，其 [首次 await 前](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs:1482) 先执行 SecretStore.Load，内部同步读盘、解密、解析。async 方法名没有把这部分移出 UI 线程。

    建议受监督的后台初始化完整存储快照，页面先显示可用结构，成功后一次发布。继续保留页面/VM 和已解密状态，不应在切页时重复创建。

12. **[P2] Quick Access 每次唤出仍同步重读配置与更新状态。**

    [ShowWindow](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/QuickAccess.UI/QuickAccessXAML/MainWindow.xaml.cs:223) 在 dispatcher 返回前调用 RefreshIfAppsList；继而 ReloadSettings 和 [UpdatingSettings.LoadSettings](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI.Library/UpdatingSettings.cs:127) 同步读取/解析文件。窗口虽先 Show，慢盘仍可推迟第一帧或交互。

    建议先显示进程内快照，后台单任务刷新，用 watcher/revision 失效并只发布变化。Settings 的 UpdateStateSource 已有后台缓存思路；适合提升到公共层，而非添加独立高频轮询。

13. **[P2] AI Service 配置保存仍直接占用 UI 线程。**

    [IsEnabled setter](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AiHubViewModel.cs:423) 和 [SaveEndpoints](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AiHubViewModel.cs:1093) 同步调用 settingsStore.Update；[Update](C:/Users/Zen/Repos/Codings/Kit/src/common/AiHub/Storage/AiHubSettingsStore.cs:143) 获取跨进程锁、读取完整配置、保存事务。缓存只加速 Load 命中，不消除写操作。在备份/另一个写者占锁时，UI 仍可能等待至锁期限。

    建议 UI 捕获不可变草稿，后台串行保存，完成后按 revision 发布状态；保存期间明确 busy/错误和取消语义。不要直接在后台修改绑定中的 ObservableCollection，也不能为了速度去掉配置事务。

**允许多用内存时，建议采用的策略**

| 候选 | 预期作用 | 必须保持的边界 |
| --- | --- | --- |
| 托盘模式保留 Settings 壳和已访问页面 | 再次打开复用 CLR、WinUI、XAML、VM 和服务；目前普通关闭会退出，只有 Localserver 活跃时有保活 | 属于产品行为调整；明确区分关闭 UI、停止任务和退出 Runner，定义隐藏后任务的生命周期；隐藏停 UI 采样与动画，Runner 真退出须 flush/取消/释放；首批保留固定有限页面，后续若加入回收，须显式释放缓存并先保存草稿和交互状态 |
| 托盘就绪后低优先级预热 QuickAccess | 消除首次点击才创建进程的延迟；已有 `QuickAccessHost::start()` 和 cloaked 窗口预热可利用 | 仅启用 QuickAccess 时预热，首个可交互界面优先，不与冷启动抢占；启动失败可重试 |
| 首帧后分阶段预热常用页数据 | 在用户导航前准备配置、索引、近期报告 | 每次一个预热任务，先数据后重型视图，不启动网络探测、AI 调用或业务操作；避免一次构造所有 XAML |
| 保留 NetMap 数据库与查询缓存 | [NetMapSession](C:/Users/Zen/Repos/Codings/Kit/src/modules/NetMap/NetMapLib/NetMapSession.cs:169) 每次 Start 重建 GeoDatabase，[MMDB](C:/Users/Zen/Repos/Codings/Kit/src/modules/NetMap/NetMapLib/GeoDatabase.cs:193) 整体读入内存；跨会话复用可减少重新读盘和分配 | 数据库路径/版本/语言/查询策略变化失效；在线结果有 TTL 和数量上限；数据库替换采用引用计数快照 |
| General AI 区延迟实现后长期保留 | 后台初始化已存在，但 Opacity=0 不推迟 XAML 构造；延迟实现可缩短基础设置首帧 | 先实测导航构造成本，保留焦点、未保存草稿与展开状态 |
| 独立 Release 产物试验 ReadyToRun | 当前主要 WinUI 应用没有 R2R publish 步骤，可用更大映像尝试换少量 JIT 时间 | 对实际发布产物做 A/B；不把 IsAotCompatible 当已启用 AOT，不未经兼容验证就全量 NativeAOT |

内存策略应是“保留能省重建的对象、限制会随运行时间增长的数据”。页面和配置快照适合保留；无界 IPC 队列、重复历史报文、隐藏 UI 更新不属于有效缓存。当前证据缓存已有事件数/字符上限，先复用和测量，不应直接全局倍增。

NetMapService 与 UDPtestService 目前只提供生命周期宿主，实际探测仍在 Settings，启动时只构造 session/coordinator，业务命令返回 unsupported。若保持现有 UI 内探测架构，可评估去掉这两个无业务收益的常驻进程及“启用依赖其存活”的耦合；若确实需要 Settings 退出后持续探测，应完整下沉业务和重连协议。这是架构选择，不宜为节省一点内存临时拆掉半条生命周期链。

**PowerToys 其余模块值得借鉴的实现**

| 上游实现 | 源码与行为 | 迁移到 Kit 时的取舍 |
| --- | --- | --- |
| CmdPal 分阶段加载扩展 | [WinRTExtensionService](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/cmdpal/Microsoft.CmdPal.UI.ViewModels/Services/WinRTExtensionService.cs:54) 先等待一段启动预算，迟到扩展继续后台加载并通过 OnProviderAdded 加入；[ExtensionWrapper](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/cmdpal/Microsoft.CmdPal.UI.ViewModels/Models/ExtensionWrapper.cs:99) 后台激活进程外 COM | 适合先显示 Shell/基础设置/快照，再逐项发布模块就绪状态。不要照搬其 10 秒前台预算和全面并行；WaitAsync 超时不取消底层激活，必须追踪和清理迟到任务。Runner 内 LoadLibrary 线程化也不提供崩溃隔离 |
| PowerToys Run 按使用记录预热图标 | [ImageLoader](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/launcher/Wox.Infrastructure/Image/ImageLoader.cs:90) 后台预加载历史图标；[ImageCache](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/launcher/Wox.Infrastructure/Image/ImageCache.cs:53) 记录访问并做容量裁剪 | 适合 QuickAccess 图标、常用页面资源、报告 PNG；预算按解码字节而非简单数量，主题/DPI/语言/内容变化失效。不要复制 WPF Freeze 到 WinUI，也不直接照搬其 50 项预算 |
| CmdPal generation 缓存、FancyZones 处理旧对象使用者 | [MainListPage](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/cmdpal/Microsoft.CmdPal.UI.ViewModels/Commands/MainListPage.cs:504) 读取/重建缓存后验证 generation 再发布；[FancyZones](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/modules/fancyzones/FancyZonesLib/FancyZones.cpp:1207) 重建工作区前中止持有旧 WorkArea 的拖动 | 适合硬件、地图、配置和报告长期快照。缓存必须绑定输入版本，替换时隔离旧任务，迟到结果不能写回新会话；不是只增加一个无失效字典 |

这部分是结构筛选与源码核对，没有运行上游程序或测量迁移收益。可借鉴其分阶段就绪和有界缓存，同时保留 Kit 已经改善的模块生命周期与取消机制。

**当前已有效、应保留的机制**

- 主要页面 NavigationCacheMode=Required，导航历史限 16；反复切页不重建整套 VM。
- Home 隐藏停采样、保留快照、共享在途硬件采集；Localserver 每轮共享进程快照、环境检查 30 秒节流。
- UDPtest 样本有上限、隐藏期间聚合快照、异步释放；NetMap 有 generation 防迟到回写，逐跳同步存盘旧问题已修。
- AI 配置快照、后台初始化、就绪状态版本、有限并发、证据区间复用、失败/取消不覆盖完整报告，以及周报的独立取消和排空释放。
- 原生每模块有界执行器、意图与运行状态分离、失败退避；Settings/QuickAccess 的线程与进程所有权；LightSwitch 事件驱动分钟唤醒。
- 更新器有独立进程、操作互斥、写前日志与恢复结构；其 CLI 入口同步等待异步任务本身不能被当成 UI 阻塞问题。

**实施顺序与验收**

1. 先修 1–4，并增加真实文件替换、超大合法响应、慢退出服务、AIHub 冷入口测试。
2. 修 5–7，建立配置 revision/交付确认/单写者和有界发送队列；测试 Runner 忙、接收进程挂起、快速关闭与重新打开。
3. 修 8–13，移除热路径同步 I/O 和重复工作，再测长时间探测时切页/最小化的响应。
4. 独立评估 Settings 驻留、QuickAccess 预热和数据缓存；最后决定 R2R。先前几步会使预热更可控，避免预热只是更早触发同一个故障。

建议使用相同配置的 x64 Release 做基线与变更后对照，记录 Runner→托盘、启动→窗口首个可交互帧、各模块首次/再次导航、Settings 重新唤出、QuickAccess 首次/再次显示的 P50/P95；分别记录冷进程和热进程，不把 OS 文件缓存热的重复运行称作冷盘测试。每组至少 20 次用于初筛，关注尾延迟后增加样本。再做 8–24 小时稳定性测试，观察 UI 延迟、private bytes、句柄、线程、子进程数量、队列长度及退出残留；内存可以上升后稳定，不应随切页/刷新次数持续增长。

已有 [Runner 启动测量](C:/Users/Zen/Repos/Codings/Kit/tools/tests/NativeModules/Measure-RunnerStartup.ps1) 和 [导航性能 smoke](C:/Users/Zen/Repos/Codings/Kit/tools/tests/SettingsUI/NavigationPerformanceSmoke.cs) 可扩展。后者使用合成 UDP 历史、先打开 General、关闭 AI、停用 Home 实际采样，适合验证页面复用和布局，**不能证明 AIHub 冷首开、真实后台工作或全产品峰值内存**；Rendering 回调也不等于屏幕真正呈现。本次未执行这些会启动产品/调整测试配置的脚本，既有 TestResults 也不作为本次性能实测结果。
