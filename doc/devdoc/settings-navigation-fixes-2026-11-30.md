# Settings 打开与导航优化：实现和验证记录

日期：2026-11-30（本地）；部分测试目录按 UTC 标记为 2026-12-01。基线：Kit 3.8.1，HEAD `b7fcc511f5050989baaa82b67ce074c18c32b575`，实现尚未提交 Git。本文接续[专项审查](C:/Users/Zen/Repos/Codings/Kit/doc/devdoc/settings-navigation-performance-review-2026-11-30.md)，记录当前工作区已实现的行为、验证结果和覆盖边界。

本轮优先减少重复加载、隐藏页面呈现和导航时的集中 UI 工作，接受保留进程、页面与有界结果缓存的内存成本。没有实测前后对比的加速百分比，也没有把审查报告中的全部建议视为已完成。

## 已实现

| 场景 | 当前行为与主要实现 |
|---|---|
| 关闭后重新打开 Settings | Runner 启动的 Settings 普通关窗隐藏，保留进程、页面、草稿和用户已启动的任务；Runner 真退出通过 `CloseForShutdown` 走实际关闭和释放。独立启动仍保留原关窗退出语义。AIHub、NetMap、Localserver、UDP 页面按可见性暂停呈现或采样；未新增自动启动业务任务。[MainWindow](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/MainWindow.xaml.cs) |
| 托盘打开 Settings | QuickAccess 关闭时，单击立即请求 Settings，双击后的重复通知被合并；开启时保留单击 QuickAccess、双击 Settings 的区分。托盘读取内存开关，移除原有重复完整配置读取。[tray_icon.cpp](C:/Users/Zen/Repos/Codings/Kit/src/runner/tray_icon.cpp) |
| QuickAccess 打开页面 | 优先通过既有 IPC 向 Runner 发送带请求 ID 的白名单页面请求；Runner 主线程接收后 ACK。1.5 秒未确认或发送失败时，当前最新请求回退到已有 deep link。正常路径省去额外 Runner 进程；白名单和 ID 校验限制新增消息范围。[协调器](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/QuickAccess.UI/Services/QuickAccessCoordinator.cs)、[请求管理](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/QuickAccess.UI/Services/SettingsOpenRequestBroker.cs) |
| Settings 创建前写配置 | 将同一次读取的持久化 JSON 与 Runner 当前字段比较，仅字段变化时保存；保存时保留其他持久化字段。原子落盘保障仍保留。[settings_window.cpp](C:/Users/Zen/Repos/Codings/Kit/src/runner/settings_window.cpp)、[比较与合并](C:/Users/Zen/Repos/Codings/Kit/src/runner/general_settings_snapshot.h) |
| 缓存页复访 | 本地化按元素、Uid、语言版本跳过重复属性应用，第一次 Loaded 仍允许覆盖 XAML 初始化值，并缓存属性访问器。Appearance 保留容器子元素身份，发现变化的子树；动态模板、等数量替换、ComboBox 选择和复用弹出层仍能更新。低优先级扫描保留每批 64 工作单位或 2 ms 预算。[RuntimeLocalization](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/RuntimeLocalization.cs)、[AppearanceService](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Services/AppearanceService.cs) |
| Home 图标 | 同次挂载按路径、主题和 Source 身份去重；Unloaded 仍作废图片 surface，返回后仍创建必要的新 BitmapImage，保留 DComp 空白恢复路径。同一条目换图标路径也能触发更新。针对 WinUI 继承主题已变但动态子树未收到 `ActualThemeChanged` 的实测情况，每次挂载仅建立一次祖先 `RequestedTheme` 监听，低优先级合并刷新；卸载注销监听、清空持有的祖先和 Source，并以代次作废旧刷新。[QuickAccessList](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI.Controls/QuickAccess/QuickAccessList.xaml.cs) |
| Home 数据 | 直连、代理各保留一个最近观测及在途请求，以各自完成时间计算 10 秒新鲜度；离页取消页面等待，不取消共享请求。配置或网络地址变化使后续读取使用新键，真正释放时取消底层请求。完整与快速 GPU 查询共享进行中的采样，减少重复启动查询。[网络观测](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardNetworkObservations.cs)、[系统采样](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/Helpers/DashboardSystemInfo.cs) |
| AIHub 首开和隐藏更新 | 依赖服务在异步初始化路径准备；隐藏时继续任务状态、分析结果与持久化，呈现工作按七类保留最新待应用项，集合抑制隐藏期逐条通知，返回后低优先级恢复。报告、审计、关联证据、优化、清单和历史等视图共用呈现门控；不是把整个业务回调跳过。[呈现状态](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.Presentation.cs)、[VM](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/AIHubPageViewModel.cs) |
| Localserver 首开与日志复访 | SecretStore 读取移至后台；初始目录未成功加载前禁止新增，Refresh 可共享重试。日志取最多 2,000 行尾部，按最多 64 行或 2 ms 的低优先级批次追赶；隐藏、切换服务或清空日志使旧批次失效。退出等待初始化与恢复任务收尾。[VM](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/LocalserverViewModel.cs)、[日志尾部读取](C:/Users/Zen/Repos/Codings/Kit/src/modules/Localserver/LocalserverLib/Logging/LogRingBuffer.cs) |
| NetMap 首开、缩放与后台测量 | 基础/细节 JSON 和投影分别后台缓存；新增 22,035 字节的国家标签资源保留细节源全部 242 国元数据，世界视图无需提前解析完整细节。国家、海岸线、经纬网几何在 UI 线程低优先级分片，每片最多 256 工作单位或 2 ms；基础地图等待一次 Rendering 机会后构建。视区变化或隐藏取消旧构建，完整结果一起发布；保留三份世界横向副本和现有跨日界线路由投影。[WorldMap](C:/Users/Zen/Repos/Codings/Kit/src/modules/NetMap/NetMapLib/WorldMap.cs)、[地图加载](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/SettingsXAML/Views/NetMapPage.MapLoading.cs) |
| NetMap 隐藏快照 | 会话持续测量并保留最新不可变结果；至多一个低优先级 UI 发布，隐藏时普通快照不重建卡片、跳点或地图。运行状态和路由 generation 变化仍推进，包括取消旧 AI 分析；返回应用最新快照。普通关窗到托盘继续测量，真退出停止会话并释放。[NetMapViewModel](C:/Users/Zen/Repos/Codings/Kit/src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs) |

## 内存与生命周期取舍

- Settings 托盘驻留保留 CLR/WinUI、已访问页面与服务；这是有意增加的常驻内存开销，尚未量化长期峰值。当前没有增加启动时预建全部页面、自动预热所有服务或定时回收隐藏 Settings 的策略。
- NetMap 保留解析后的基础与细节数据、投影点、一个已完成的细节区域和最多四档经纬网几何；取消中的旧任务短时仍持有局部数据，完成清理后释放。CTS 由所属异步方法的 `finally` 释放，旧任务只清理匹配自己的槽位，避免快速隐藏/恢复时破坏新任务。
- AIHub 隐藏呈现队列按七类覆盖旧项；Localserver 可见日志上限 2,000；Home 各出口各保留一个缓存项。缓存有明确容量或有限输入集合，不代表所有业务历史、第三方库内存都已获得长期稳定性证明。
- 已有任务在隐藏后继续，显示工作应暂停；真退出仍取消、flush 和释放。未以停止用户任务换取切页流畅。

## 已确认验证

| 检查 | 本轮结果 | 证据与覆盖边界 |
|---|---|---|
| 全项目 x64 Debug 构建 | 通过，exit 0；0 errors、3 warnings | [build.debug.x64.all.log](C:/Users/Zen/Repos/Codings/Kit/build.debug.x64.all.log)。3 条为原有 LocalserverWorker、NetMapService、UDPtestService 的 CsWinRT1028 警告。统一构建会话 96662 早于最后一项 Localserver 初始化门控修正；随后 Settings 测试项目构建 22144 同时重建产品依赖，已包含该修正并通过。最后的图标主题修复后，Settings 81973 与 QuickAccess 76884 均再次构建 exit 0；这两次是目标项目构建，不称为最后全解决方案重跑。 |
| Settings UnitTests | 501/501 通过 | [TRX](C:/Users/Zen/Repos/Codings/Kit/TestResults/SettingsTests/539ddd9a0da14159bab2c1b9f270c5ad/Zen_R7000P_2026-12-01_05_59_10.771.trx)。测试项目及产品依赖构建 22144 通过后由验证任务 68567 运行；含新增呈现状态与导航数据保留单测。此轮发生在最后图标主题修复之前；修复后通过的是下列专用 UiLifecycle 回归，未把 501 项描述为最终 UI 修复后重跑。 |
| NetMap UnitTests | 135/135 通过 | [TRX](C:/Users/Zen/Repos/Codings/Kit/TestResults/NetMap/units-navigation/Zen_R7000P_2026-12-01_05_51_20.695.trx)。新增后台数据复用、标签元数据一致、投影和世界副本边界断言；已有测量、取消、重启等测试继续通过。 |
| NetMap 完整英文页面 smoke | 通过，日志末尾 PASS | [page-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/NetMap/en-US/20261201-055333-657-1af95af74ab74802a6f108b8c2e96fb6/page-smoke.log)。使用真实 WinUI 页面与合成测量/AI响应，覆盖地图及布局、最小化/隐藏/切页持续测量、隐藏 100 次结果无呈现、可见突发合并、隐藏 generation 取消旧 AI。完整 smoke 与 `-LifecycleOnly` 的真退出断言是不同分支，不能互相代替。 |
| NetMap 中文 `LifecycleOnly` | 通过，exit 0、日志末尾 PASS | [page-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/NetMap/zh-CN/20261201-062132-545-41b2d1868dfe46878ca1a883772e949b/page-smoke.log)，验证任务 37641。断言跨页/隐藏保留测量、禁用停止、ASN 更新取消、托盘关窗保留检测、Runner 真关闭停止并释放 VM 和窗口订阅；不等同完整中文页面布局验证。 |
| 原生入口策略、QuickAccess 请求管理独立检查 | 通过 | 统一验证任务已确认通过；入口为 [Invoke-SettingsEntryPolicySmoke.ps1](C:/Users/Zen/Repos/Codings/Kit/tools/tests/NativeModules/Invoke-SettingsEntryPolicySmoke.ps1) 及 [QuickAccess 测试目录](C:/Users/Zen/Repos/Codings/Kit/tools/tests/QuickAccess)。这些检查证明策略/消息处理逻辑，不代替实际托盘交互集成。 |
| AIHub 完整英文 UX smoke | 通过，exit 0、日志末尾 PASS | [aihub-ux-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/AiHubUx/Debug/en-us/aihub-ux-smoke.log)，验证任务 69204。新增切页、最小化、隐藏、关闭到托盘四种场景：各保留 12 份隐藏快照并恢复最新数据；同时通过既有 UX 检查。使用合成收集器/审核器，不代表真实日志采集或模型请求已测。 |
| Dashboard `LifecycleOnly` 驻留与真退出 | 通过，exit 0、日志末尾 PASS | [page-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/Dashboard/en-US/lifecycle/page-smoke.log)。验证 pending/failed flush、同窗口/HWND/page/VM/data 复开，以及真退出的 HWND 销毁和 XAML 循环退出。Home 采样在 Loaded 前关闭；此结果不证明真实采样、图标或布局检查通过。 |
| Dashboard 完整英文 smoke | 通过，exit 0、日志末尾 PASS | [page-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/Dashboard/en-US/page-smoke.log)，验证任务 6905。包含初始真实只读系统/存储采样、10 秒内直连/代理观测任务复用、缓存页和卡片复用、两主题图标/DComp 恢复、关窗复开及真实 HWND 销毁/XAML 循环退出。显示截图使用合成数据；这是功能与生命周期验证，不是修改前后性能基准。 |
| Localserver Plugins 布局 smoke | 通过，exit 0、日志末尾 PASS | [typography-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/Plugins/Debug/en-us/system-14/20261201T060742287Z-4b12ea7e17a4432384a486b42eefb5cb/typography-smoke.log)，验证任务 80250。覆盖真实页面 Light/Dark、1280/760、滚动与文本几何，后台 worker 关闭；新日志分批断言当时尚未接入，不能据此称分批行为已经通过。 |
| Localserver / UDPtest 新回归及布局 smoke | 通过，exit 0、日志末尾 PASS | [typography-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/Plugins/Debug/en-us/system-14/20261201T061918576Z-d72bf6518484443ba95ba7f168a3d53a/typography-smoke.log)，验证任务 2614。此次实际接入并通过 Localserver 初始目录门控、失败/成功共享重试、日志追赶让出输入/有界尾部/唯一递增行号；通过 UDPtest 缓存历史、隐藏采样呈现、单批更新、主题和几何保留。真实页面配合惰性测试数据，未启动服务或网络探测。 |
| UiLifecycle 独立 UI 回归 | 最后图标主题修复后通过，日志末尾 PASS | [typography-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/UiLifecycle/Debug/en-us/system-14/20261201T063459454Z-31965210ffe249809fd908d47ca9ac71/typography-smoke.log)。实际挂载控件，覆盖图标重挂载/换路径/换主题、本地化代次、动态结构、弹出层复用和 QuickAccess 两种模式。日志重现 list/image 主题事件均为 0，但最终缓存主题更新且 Source 已替换；该回归使用隔离的 Home 数据，未进行业务操作或真实 IPC。 |
| QuickAccess 独立 UI | 通过，wrapper exit 0、日志末尾 PASS | [quickaccess-typography-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/QuickAccessTypography/Debug/system-14/20261201T064211139Z-352caf87e88e49f5a49e016d3afdd7c2/quickaccess-typography-smoke.log)。真实 QuickAccess App/MainWindow 配合不执行导航的测试协调器，只操作 More/Back；覆盖启动、字体与字号 14→20→14、缩放后的首次应用列表、缓存往返、模块标签和固定图标尺寸。wrapper 已逐字节恢复配置；此测试不验证真实 Runner IPC 跳转。 |
| Typography 完整套件 | 最终通过，wrapper exit 0、日志末尾 PASS | [typography-smoke.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/Typography/Debug/en-us/system-14/20261201T065613662Z-735cc8867f23466e8a9ff67cdb16bb5d/typography-smoke.log)，验证任务 92614。覆盖 General/Dashboard/AIHub/Winget 实际字体与字号、语言往返、12 次导航周期、图标像素、独立 UI 生命周期、草稿/滚动/展开/页面与 VM 身份保留。[最终控制台记录](C:/Users/Zen/Repos/Codings/Kit/TestResults/FrameworkReview/typography-final-verified-console.log)确认原配置和 AIHub 报告/分析缓存逐字节恢复、测试新增文件及临时 runtime 清理。业务数据使用测试场景，不代表真实后台重负载性能。 |
| 导航性能合成 smoke | 通过，exit 0、日志末尾 PASS | [navigation-performance.log](C:/Users/Zen/Repos/Codings/Kit/TestResults/NavigationPerformance/Debug/current/navigation-performance.log)，验证任务 27180。Home/AIHub/General/UDP 各 6 次复访，始终单页面/单 VM，导航历史上限 16；UDP 6 条线路、每条 240 个合成样本。AI 与网络测量关闭，Home 采样在 Loaded 前释放；每次 Rendering 后观察 UI 队列至少 300 ms。 |

本次 Debug 合成导航读数如下，单位 ms；来自上述导航测试时的实现，早于最后图标祖先主题监听修复，没有修改前基线，不能据此称“提速”。Loaded 从测试内调用 Navigate 前计时，未覆盖用户输入进入 UI 队列之前的等待；Rendering 列为下一次回调而非屏幕呈现。General 已作为 App 启动页，不把它的首次测试访问当作进程冷启动。

| 页面 | 首次访问 Loaded | 6 次复访 Loaded 中位数 / 最大值 | 复访下一次 Rendering 中位数 / 最大值 | 复访期间 UI 队列心跳最大延迟 |
|---|---:|---:|---:|---:|
| Home | 489.80 | 43.39 / 119.40 | 46.41 / 122.47 | 63.13 |
| AIHub | 603.66 | 63.47 / 126.89 | 74.06 / 137.90 | 65.22 |
| General | 52.98（已预先访问） | 53.15 / 66.79 | 53.22 / 69.13 | 50.24 |
| UDPtest | 517.92 | 72.06 / 85.98 | 73.40 / 87.37 | 65.17 |

这些样本仅能说明此合成场景的耗时和复用状态；样本量小，心跳延迟也不代表真实后台负载或输入延迟的 P95。

## 可交付 Debug 构建

`Stage-Debug` 已成功完成（exit 0）。测试入口为 [Kit.exe](C:/Users/Zen/Repos/Codings/Kit/bin/debug/3.8.1/Kit.exe)，完整目录为 [bin/debug/3.8.1](C:/Users/Zen/Repos/Codings/Kit/bin/debug/3.8.1)；Settings 位于其 `WinUI3Apps/Kit.Settings.exe`。最后 stage 之后仅调整测试代码，没有产品源码改动。

[构建清单](C:/Users/Zen/Repos/Codings/Kit/TestResults/FrameworkReview/Debug-3.8.1.manifest.json)记录 x64 Debug 3.8.1，共 1,417 文件、1,078,869,384 字节、45 个 PDB；8 份 deps 的运行时资产缺失数均为 0。`Kit.exe` SHA-256 已读回核对：

```text
FCDD72FFA72E2CF76484CC6EFE8E876F2F981B2B284E68B3CB403B838A410549
```

此目录已整理成完整本地测试产物；不等同 Release 发布或安装版替换。

## 验证中的修正

早期 Typography 运行遇到旧 header/General 根元素转型假设、flyout 提前关闭超时、图片像素和 popup 几何断言失败。测试修正根元素定位，并按真实异步就绪条件等待图标解码（上限 15 秒）及跨两次 Rendering 的稳定几何（上限 5 秒），保留原断言；最终完整套件通过。前序失败仍保留在测试记录中，最初 flyout 提前关闭的原因仍未确定。

## 限制与未覆盖项

1. 目前是 Debug 构建、单测和部分合成 UI 场景验证；没有同环境 Release 修改前后基线，也没有实际使用负载的 P50/P95/最大输入延迟、ETW 帧呈现和长期内存曲线。不能给出实机提速百分比；`Loaded`/`Rendering` 也不等于物理屏幕已呈现。
2. TrayClick 实际集成检查未运行：本机真实配置 `StartupEnabled=true`，实时只读确认任务为 `\Kit\Autorun for Zen`，Action 为 `C:\Users\Zen\Repos\Projects\Kit\Kit.exe --autorun`。为保留原安装版启动任务，本轮未运行此集成测试；独立入口策略和请求管理检查通过不能替代此项。
3. QuickAccess 本地请求管理抑制旧请求触发本地 fallback，但远端已排队的旧 `open_settings` 与新 fallback 跨通道到达顺序没有全面解决。极端延迟/连续点不同页面时，不能保证最后目标页严格等于最后一次用户意图；需要端到端序号或统一仲裁继续处理。
4. 未实施所有审查候选：后台预热 Shell/全部页面、UDP 长历史聚合索引、异步日志系统、发布配置优化及全面原生 IPC 队列治理不属于本次已完成项。Source/PowerToys 作为对照，本轮未修改其源码。

测试报告和截图保留在上述 TestResults 路径。原配置和测试涉及的派生状态已逐字节恢复，原安装版进程及服务已恢复：[恢复核验](C:/Users/Zen/Repos/Codings/Kit/TestResults/FrameworkReview/installed-restore.json)记录 Kit PID 23800 及其 AIHub、LightSwitch、Winget、NetMap 服务的可执行路径均位于 `C:\Users\Zen\Repos\Projects\Kit`，服务参数关联 `--pid 23800`；启动任务仍指向该安装目录的 `Kit.exe --autorun`。Debug stage 与安装目录分离，未执行安装替换。`git diff --check` 通过，HEAD 仍为上述基线，未提交 Git。
