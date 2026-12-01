# Settings 打开、插件切换与返回 Home 专项复审

审查日期：2026-11-30。基线：Kit 3.8.1，HEAD `b7fcc511f5050989baaa82b67ce074c18c32b575`；对照 `Source/PowerToys-0.102.3101`。本轮新增审查文档，未修改产品源码、配置或构建产物，未运行产品性能测试。

本报告接续[全项目加载与稳定性审查](C:/Users/Zen/Repos/Codings/Kit/doc/devdoc/loading-stability-review-2026-11-30.md)，重新按“打开 Settings → 首次进入插件 → 已访问插件间切换 → 返回 Home → 关闭后重新打开”排序。以下优先级针对本轮响应速度目标；确定的是代码执行路径和数据规模，实际延迟贡献需要测量。

**核心判断**

主要页面已经缓存。当前需要处理的是缓存页面重新挂载时仍执行的工作、隐藏页面的 UI 更新、个别模块首开同步初始化，以及 Settings 退出后丢失全部进程内缓存。继续增加 `NavigationCacheMode` 无法覆盖这些问题。内存可以用于保留页面、解析后的数据、最新快照和聚合结果，同时应停止隐藏页面不必要的呈现工作。

| 用户操作 | 当前确定路径 | 优先处理方向 |
|---|---|---|
| 打开 Settings | 托盘入口可能等待双击；新进程创建前读写配置；QuickAccess 入口额外启动 Runner 中转；Shell 和目标页面同步构造 | 分入口测量；减少中转和无变化写入；首帧前保留最小必要初始化 |
| 首次进入 AIHub / NetMap | AIHub 服务字段同步构造；NetMap 同步解析地图并创建几何，国家标签提前触发完整细节资源解析 | 服务/纯数据后台初始化；UI 几何分段创建；完成后保留 |
| 已访问插件间切换 | 每个本地化元素重新处理属性；Appearance 重新发现视觉树；Localserver 可能同步补齐日志 | 语言/结构版本判断；批量或分段发布 |
| AIHub / NetMap 运行时返回 Home | 隐藏 VM 继续在同一 UI 队列发布结果；Home 自身也有图标重建、数据发布 | 后台保留任务，隐藏时合并呈现；限制每次 UI 回调工作量 |
| 普通返回 Home | 页面、卡片数据已保留；快捷图标重新创建；未完成网络请求被取消，返回后可能重试 | 去掉重复图标刷新；按来源共享短期在途请求与最后有效快照 |
| 关闭后再次打开 Settings | 通常退出进程，所有页面缓存随之失效 | 评估托盘模式驻留，隐藏时暂停显示工作 |

**1. [P1] AIHub 隐藏后仍执行累计结果合并与集合重建，影响当前页面**

触发场景是启动多批 AI 分析后切回 Home，或第一次进入 AIHub 后离开、历史恢复稍后完成。[AIHub 离页处理](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/AIHubPage.xaml.cs:204)没有给 VM 设置隐藏呈现状态。[每批结果回调](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.Audit.cs:237)通过默认优先级投递 UI；[ApplyAiAnalysis](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.Analysis.cs:139)在回调内去重、合并证据与问题，随后 Clear/Add `AllIssues`、调用 `RebuildSections`，并重建报告条目。已经离开页面也继续走这条路径。[历史恢复](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.Audit.cs:511)也会迟到后发布完整结果。

这能解释“Home 已出现，过一会儿又卡一下”的可达干扰路径；还不能证明它在用户最近一次卡顿中占了多少时间。建议把纯数据合并、排序和证据映射放到后台，以不可变结果快照发布；隐藏时仅更新任务状态和必要徽标，保留最新呈现快照；可见时按差异、低优先级、有预算地应用。不能直接跳过包含结果持久化、风险下限或任务取消的整个业务回调。

**2. [P1] NetMap 首开为了国家标签提前解析完整细节地图**

[首次 Loaded](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/NetMapPage.xaml.cs:116)同步读取 `WorldMap.Countries` 并构建基础地图。[BuildMapGeometry](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/NetMapPage.Map.cs:33)为每个环投影坐标，创建左、中、右三份路径图形。随后 `DrawPoints` 调用地理标签绘制；[DrawGeographicLabels](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/NetMapPage.Map.cs:136)在缩放级别过滤之前就访问 `WorldMap.DetailedCountries`，因此普通世界视图也会触发[完整细节资源解析](C:/Users/Zen/Repos/Codings/Kit/src/modules/NetMap/NetMapLib/WorldMap.cs:65)。

本轮只读统计：基础资源 190,734 字节、10,642 个坐标；细节资源 1,823,803 字节，包含 60,403 个国家边界坐标、40,358 个海岸线坐标及 1,140 个城市。它们的解析和首轮基础 UI 几何构建位于 UI 路径；这不是实际耗时测量。静态 Lazy 与 `mapLoaded` 已缓存，不能说每次切回 NetMap 都重读 JSON。

建议把国家标签从细节几何数据分离，后台预解析纯数据；基础页面先可交互，UI 几何在首帧后分段生成，细节几何到需要时生成并保留。把 Lazy 换成后台任务后，UI 不能再同步等待该任务完成，否则只是转移阻塞位置。

**3. [P2] Localserver 复访可能在一个 UI 回调内补齐 2,000 行日志**

触发条件是输出抽屉之前已展开，离开期间有大量服务日志。页面 Loaded 恢复活动状态后，[ApplyPageActivity](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs:1463)直接调用 [RefreshLogPanel](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs:1225)。它取最新最多 2,000 行，逐条 `RemoveAt(0)` 清理旧行，再逐条创建 `LogLineViewModel` 并 Add。旧列表已满且新增达到上限时，一次返回最多产生 2,000 次删除加 2,000 次添加通知；新行还进行时间格式化、关键词分类和资源查找。

ListView 虚拟化和低优先级滚动已经存在，但数据集合的这段同步工作仍在 Loaded 路径。建议导航先保留原视图，日志以行序号复用 VM，只取需要的尾部，做范围更新或有预算的分批追加。验收应覆盖抽屉展开/收起、跟随滚动关闭、选择文本，以及离开后累计超过 2,000 行的情况。

**4. [P2] Home 复访的图标恢复有两条重复创建路径**

[QuickAccessList](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI.Controls/QuickAccess/QuickAccessList.xaml.cs:54)中，图标自身 Loaded 创建新图片源；Unloaded 清空 Source。整个列表复访 Loaded 后，第 88 行又低优先级遍历图标并再次刷新。[ApplyFreshIconSource](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI.Controls/QuickAccess/QuickAccessList.xaml.cs:141)每次 `new BitmapImage`、设置 `IgnoreImageCache`，再清空和重设 Source。[Home 确实使用该列表](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/DashboardPage.xaml:231)。首次列表加载会跳过列表级补刷，重复路径主要出现在复访。

代码确认重复对象创建和图片加载请求，不能据此声称底层一定完成两次解码，也不能仅凭最多七个图标认定它主导了总卡顿。此前这段逻辑用于修复缓存页面返回后 DComp 图标空白；应按元素加载代次、图标路径和主题版本去重，保证每次返回只进行一次必要的 surface 恢复，保留有条件的失败恢复。不能直接删掉恢复逻辑或恢复旧 BitmapImage 复用。验证必须同时观察图标出现、是否闪烁、ImageOpened/ImageFailed 以及每次进入的创建次数。

**5. [P2] 缓存页复访仍重复本地化和视觉树发现**

[RuntimeLocalization](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/RuntimeLocalization.cs:82)给每个标记元素永久订阅 Loaded，第 96 行无条件 Apply。虽然资源字符串已经缓存，后续仍逐属性反射查找、类型转换和取值比较；Automation/ToolTip 附加属性直接设置。语言没变化也重复做这些工作。建议增加“元素已应用语言版本”及属性访问器缓存；仍需保留第一次有效 Loaded 的应用，因为 XAML 初始化可能覆盖更早写入的值。

[AppearanceService](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/AppearanceService.cs:282)在根 Loaded 时重新排视觉树发现，普通 LayoutUpdated 也通过 120 ms 定时合并触发。[遍历](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/AppearanceService.cs:369)从已加载根开始，发现每个元素后才检查版本；版本命中不能省掉整树发现。现有每批 64 个工作单位或 2 ms 预算有效，问题是累计的重复全树工作，不是每帧一次同步全树遍历。

建议把本地化版本和结构发现版本分开：普通数值变化不重新发现整个页面；新增模板、展开内容、列表实例与弹出层只发现新增子树。保留字体/语言即时切换、草稿、滚动位置和焦点。单纯增大扫描间隔只会降低频率，不能消除同一结构的重复工作。

**6. [P2] NetMap 隐藏时仍逐份向 UI 队列提交完整快照应用**

[SetPageActive(false)](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs:917)只取消数据库更新相关工作；[OnSnapshot](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs:988)仍为每份快照默认优先级排 UI 回调，更新卡片、hops、多个属性及 MapChanged。已有当前快照判断可以丢弃过期内容，但不能避免排队；UI 跟得上时，隐藏页仍执行完整 VM 更新。地图自身有非当前页 guard，因此不能描述成隐藏时每份快照都重画地图。

建议复用 UDPtest 已有的低优先级合并思路：后台保留最新快照，最多一个待处理呈现回调；隐藏时保留测量与状态推进，返回时应用最新快照。路由 generation 变化引起的 AI 取消仍需执行，不能为了隐藏而取消用户测量或跳过所有业务状态处理。

**7. [P2] 新 Settings 进程启动前还有可移除的入口工作**

| 路径 | 证据与边界 | 建议 |
|---|---|---|
| 托盘单击 | [GetDoubleClickTime 定时器](C:/Users/Zen/Repos/Codings/Kit/src/runner/tray_icon.cpp:435)等待区分单双击；本轮读到系统配置为 500 ms，这不是端到端实测。QuickAccess 关闭时单击直接目标才是 Settings；开启时单击目标是 QuickAccess。双击和右键 Settings 菜单不走该单击等待 | QuickAccess 关闭、单双击目标相同时可立即激活并合并请求；两种目标不同时保留明确点击语义 |
| QuickAccess → Settings | [SettingsDeepLink](C:/Users/Zen/Repos/Codings/Kit/src/common/Common.UI/SettingsDeepLink.cs:61)即使已有 Settings 也启动 `Kit.exe --open-settings`；新 Runner 在[单实例检测前](C:/Users/Zen/Repos/Codings/Kit/src/runner/main.cpp:352)已经执行 GDI+/COM/安全及日志初始化 | 已连接 QuickAccess 通过受限 IPC 直接请求现有 Runner 激活；外部 deep-link 保留启动回退 |
| 创建 Settings 前配置持久化 | [settings_window.cpp](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp:480)读取配置后，第 507 行只要读取成功就保存，即使配置没变化；[原子保存](C:/Users/Zen/Repos/Codings/Kit/src/common/utils/json.h:53)包含 FlushFileBuffers 和 write-through 替换。托盘单击还会[连续读取两次](C:/Users/Zen/Repos/Codings/Kit/src/runner/tray_icon.cpp:228) | 入口读取不可变内存快照；需要初始化或配置确实变化时才保存，不要用取消持久化保障来换速度 |

新 Settings 的主要创建逻辑已经在生命周期线程，不应笼统称作全部阻塞 Runner 主线程。但[启动锁](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp:738)也被后续打开请求获取，重复点击可能等待正在进行的创建工作；可以合并待打开页面，避免主线程等待整个启动临界区。上述变化的收益均未量化。

**8. [P2] 首次直接打开 AIHub 的同步服务构造仍需移出 UI 临界路径**

上一轮的此项仍与本轮目标直接相关：[AIHub VM 字段](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.cs:156)同步构造 `OptimizationAnalysisService`，其[默认构造函数](C:/Users/Zen/Repos/Codings/Kit/src/modules/AIHub/AIHubLib/Services/OptimizationAnalysisService.cs:52)获取共享引擎；第 161 行还同步构造 SecurityPolicyService。它们早于构造函数内已有的异步初始化，涉及设置/策略存储与锁。先进入 General 可能预热引擎，从而掩盖直接冷开 AIHub 的问题。

建议用受监督的共享初始化 Task，先呈现基本页面，再发布服务就绪；保留服务与 VM。Localserver 的[首次 await 前 SecretStore.Load](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs:1482)同样适用，但它解释首次创建，不能用来解释缓存页每次复访。

**Home 的“加载”需要分开看**

[SetOverviewActive](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/DashboardViewModel.Overview.cs:274)离页停止计时器，但不会清空已显示的系统、磁盘、GPU 和出口卡片。返回先保留旧数据，低优先级检查网络 10 秒和系统 1 分钟的刷新期限。[硬件缓存](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardSystemInfo.cs:320)还共享同类在途任务；取消页面等待不等于重启底层硬件读取。这些机制应该保留。

未完成的网络请求不同：离页会取消 `overviewCancellation`；[RefreshOverviewAsync](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/DashboardViewModel.Overview.cs:743)为两路出口重新发起观测，只在两路都结束且 UI 发布被接受后设置共同的 `lastOverviewRefresh`。若第一次数据未就绪就频繁切走，返回会重新请求；其中一路已成功也不能独立推进这组刷新时间。建议按来源保留最后有效值、独立新鲜度和有期限的共享在途请求，隐藏时停止新一轮周期调度，允许已经开始的短请求完成；配置和路由变化须使对应缓存失效。

`SystemStatus` / `OverviewStatus` 虽会赋“加载中”，当前 Home XAML 没有绑定这两个属性，**不能据此断言每次返回都会显示加载中文字**。初次出口卡片确实以 `—` 和 Waiting 状态开始；已有成功卡片则在刷新开始时保留。更准确的验收指标是“已有内容立即可见”和“各卡片的数据何时更新”，而非仅检查 Loaded 事件。硬件、网络读取在后台，不能把请求超时直接算作 UI 阻塞。

**“内存换打开速度”的推荐落点**

| 策略 | 收益来源 | 必须保持的行为 |
|---|---|---|
| 托盘模式保留 Settings 隐藏实例 | [普通关闭](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/MainWindow.xaml.cs:294)通常 Exit；缓存页、CLR/WinUI 和服务都丢失。已有实例则走[激活路径](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp:748) | 这是生命周期行为调整；明确关窗、停止任务、退出 Runner 的区别。隐藏暂停采样/动画/呈现，保留草稿和任务，真正退出 flush、取消与释放 |
| 首次使用后持续保留页面、地图纯数据/几何、最近结果 | 减少重复构造和解析；当前页面缓存已实现，重点清除回访重复工作 | 数据随配置/语言/数据库版本变化失效；增长型数据有数量上限 |
| Runner 就绪后分阶段预热 Shell/Home/常用服务 | 将第一次需要的初始化提前，改善首次交互等待 | 先保证托盘可用，限并发；纯数据后台准备，XAML 在 UI 线程低优先级分段构造。不得自动开始审计、网络测试或服务任务 |
| UDP 历史按线路保留聚合/分桶缓存；Localserver 保留行 VM | 用额外索引和快照换取复访及持续更新速度 | 历史容量有界，按线路/时间窗/配置失效；不复制无界全量历史 |

这些策略不应以“预创建所有页面并同时启动所有后台初始化”实现，那会把第一次导航卡顿集中到进程启动。

**PowerToys 对照及需要测量的候选**

上游 [Settings 启动](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/settings-ui/Settings.UI/SettingsXAML/App.xaml.cs:245)先 Activate 再导航；Kit [当前顺序](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/App.xaml.cs:229)是构造、导航、显式 Activate。不过 Kit [MainWindow 构造](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/MainWindow.xaml.cs:61)已调用 SetWindowPlacement，可能提前显示空壳。不能仅据两行顺序声称窗口完全不显示，也不能承诺交换顺序就改善首个可交互帧。应分别测 HWND 可见、Shell 首绘、目标页首绘与输入响应。

上游 [OOBE 隐藏 Settings 实例](C:/Users/Zen/Repos/Codings/Kit/Source/PowerToys-0.102.3101/src/settings-ui/Settings.UI/SettingsXAML/App.xaml.cs:255)说明隐藏预备窗口的模式可借鉴，但不等于上游普通关窗后全部驻留。上游也保留托盘单双击等待；同步上游版本本身不会消除这项入口延迟。

次级候选按测量结果决定，不与上述确定重复工作混为已测瓶颈：

- [导航 Loaded 日志](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/NavigationService.cs:136)和启动里程碑同步调用 Logger；[Logger](C:/Users/Zen/Repos/Codings/Kit/src/common/ManagedCommon/Logger.cs:186)启用 StreamWriter/Trace AutoFlush。它会在调用线程同步写文件流，但不等于强制刷盘持久化。可采用有界后台日志与诊断开关，观察慢盘尾延迟。
- [Home 使用率动画](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/UsageProgressBar.cs:104)每次变化创建 450 ms 的 Value 依赖动画。它与每秒采样、布局发现可能叠加；评估合成层动画或缩短/取消数值条动画。不能把全部切页动画都判为问题：[公共入场动画](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/NavigablePage.cs:50)仅作用于非初始页的首次呈现，缓存页回访不会每次重播。
- [GPU 完整采样](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardSystemInfo.cs:384)与[快速采样](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardSystemInfo.cs:583)使用不同在途缓存，而 [GpuInspector](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardSystemInfo.cs:55)只共享已完成结果。冷查询慢或适配器枚举延迟时，两条路径可能同时启动 nvidia-smi。可统一底层采样任务；本轮未观察实际重复进程。
- [UDP 图表数据](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/UDPtestViewModel.cs:626)与健康摘要分别扫描历史，历史上限 65,536。低优先级合并已存在，仍适合测长历史下 UI 批次耗时，再决定按线路聚合缓存。

**建议实施与验收次序**

1. 先建立真实交互基线，同时修 Home 图标重复刷新、本地化代次及 Localserver 日志突发等明确重复工作。
2. 为 AIHub/NetMap 增加隐藏呈现门控、最新结果合并和 UI 批次预算；然后处理 Appearance 的结构发现，确保后台运行时当前页面仍能响应。
3. 移出 AIHub 服务和 NetMap 纯数据的首开同步初始化，减少 Settings 入口中转及无变化写入；按来源管理 Home 刷新。
4. 在前述工作受控后实施 Settings 驻留与分阶段预热，验证任务生命周期；最后再评估发布优化及其他测量候选。

| 必测场景 | 记录与断言 |
|---|---|
| 新进程分别直接打开 Home、General、AIHub、NetMap | 从入口请求到窗口可见、Shell/目标页首绘、首个可响应输入；同时记录页面构造与数据就绪。冷进程不等同冷文件缓存 |
| 右键 Settings、双击、单击、QuickAccess → Settings | 分开统计；QuickAccess 开/关各测，避免把 500 ms 点击识别等待误计为 XAML 构造 |
| 全部七插件与 Home/General 相互切换，首次和复访分开 | 页面/VM 实例保持；点击排队时间、首帧、随后 2 秒 UI 响应、图标是否完整；记录 P50/P95/最大值 |
| 离开 Home 2 秒、15 秒、90 秒再返回 | 已有卡片立即保留；首次请求未完成、单路慢/失败、两路完成分别测；按卡片记录数据就绪和请求数 |
| AIHub 分析/恢复历史、NetMap 测量进行中切回 Home | 任务继续；隐藏页呈现回调次数/耗时下降；当前页输入与滚动延迟保持稳定 |
| Localserver 输出抽屉展开，离开期间新增超过 2,000 行 | 返回先显示旧快照，日志逐步追上；无单次大量集合通知阻塞，滚动/选择语义保持 |
| UDP 长历史、WinGet 大列表；字体/语言/主题切换 | 检查聚合成本与动态控件正确性，不因缓存引入陈旧文本、丢草稿或空白图标 |
| 关窗复开、最小化恢复、Runner 真退出 | 区分冷/热进程；驻留后隐藏 UI 工作停止；进程、句柄、内存经多轮操作趋于稳定，真正退出完整收尾 |

测量应从入口或输入事件开始，包含进入 UI 队列之前的等待；仅在 Navigate 内启动秒表会漏掉被后台 UI 工作阻塞的那一段。Loaded/CompositionTarget.Rendering 是阶段标记，Rendering 不等于屏幕已呈现。先用相同 x64 Release 配置每场景至少 20 次初筛，再增加尾延迟样本；用 ETW/WPA 或等价帧呈现跟踪辅助区分 UI CPU、布局、图片、IO 和调度等待。验收阈值应在实际基线上确定，本轮不提供未经测量的加速百分比。

现有 [NavigationPerformanceSmoke](C:/Users/Zen/Repos/Codings/Kit/tools/tests/SettingsUI/NavigationPerformanceSmoke.cs:100)仅覆盖 Home/AIHub/General/UDP，关闭 AI、Dispose Home 真实采样、停止 UDP 初始化并注入人工历史；复访停留 75 ms，短于 Appearance 的 120 ms 定时。它有页面复用和导航历史边界的价值，但不能证明后台负载下的真实切页流畅，未覆盖 NetMap 地图首开和 Localserver 日志补齐，也没有对 Home 图标出现、空白恢复或重复创建作专门断言。

本轮未构建或启动产品。当前根目录无完整 `x64/Debug` / `x64/Release` 运行目录，旧零散产物与 Runner 启动日志不作为当前 Settings 性能基线。以上是源码复核、资源规模统计及测试覆盖审查；文档链接与行号另行校验。产品代码保持不变。
