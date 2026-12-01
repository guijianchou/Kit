# Kit 3.8.2 加载与导航修复

日期：2026-11-30（America/Los_Angeles）。本轮针对 AI Hub 首开/标签切换、WinGet 就绪提示和返回 Home 的 Quick Access 重载画面，接续[上一轮实现记录](settings-navigation-fixes-2026-11-30.md)。版本和稀疏包身份同步到 3.8.2 / 3.8.2.0；README 与 changelog 同步更新。

## 实现与证据

### AI Hub

页面构造原先同步创建 `CacheCleanupService`，其构造器枚举浏览器 profile；审计与优化两块 XAML 即使隐藏，也随页面一起构造。现在缓存扫描器只在实际扫描/执行的后台路径创建，下载目录查询和历史存储初始化移至后台。先构造页面外壳，再以低优先级创建选中的标签；首帧后预建另一个分析标签，并保留已经创建的内容。任务策略编辑器、Markdown 预览和详情按使用加载，隐藏 Markdown 不再随每次输入解析。

历史恢复合并展示更新，优化历史首次加载后复用；手动刷新仍重新读取。隐藏的问题列表和折叠的报告、优化历史、Inventory 内容首次使用时才创建，之后保留。切换标签不再强制同步布局，正常布局后恢复滚动位置；跳转报告会作废旧滚动恢复，防止异步标签创建后旧回调把位置拉回。

延迟创建多行策略编辑器时，原双向绑定可能在 `AcceptsReturn` 完成初始化前将截断的控件文本写回草稿。编辑器现在在 Loaded 后显示当前策略，模型更新控件时阻止反向回写；真实输入仍同步更新草稿，重挂载恢复当前内容。

代码确认这些是同步路径上的工作，不据此声称已经量化每项占比。整块 XAML 创建仍是 UI 线程操作，低优先级调度不能使单次构造可抢占；专测记录首次进入、历史恢复和标签切换的调度间隔。

### WinGet

可用性检测成功但 CLI 版本号为空时，旧 `VersionText` 仍使用“等待检测”文案，使 Ready 与等待提示并存。现在将真实检测中、版本未知、检测失败分别显示。快速离页再返回时，旧状态请求的并发门控可能挡住新页面的立即查询；旧请求结束后会接续当前页面请求，保留旧结果、查询和选择。

成功的可用性结果在服务进程内最多缓存五分钟；首次、过期、时钟回拨、失败或服务重启后重新检测。每次更新检查仍实际扫描软件更新。缓存不持久化，版本变化最迟在下一次过期检测反映。日志中的 403–575 ms 是已有检测样本，4993 ms 是完整更新检查，不能将后者当成检测耗时或宣称已消除五秒首开瓶颈。

### Home Quick Access

旧图标 `Unloaded` 清空 Source，`Loaded` 再创建 `IgnoreImageCache` 的 BitmapImage，导致缓存页返回也重新异步解码。现在每个图标保留 WriteableBitmap 的 CPU 像素，已成功解码的图标重新挂载只 Invalidate 绘制表面，既不清空源也不重新解码。失败请求可在下一次真实挂载时重试，普通布局或主题刷新不会循环重试。路径改变时完成异步解码后一次替换，通过请求代次防止旧结果覆盖新路径；UI 对象操作显式调度到所属线程。

回归在六次真实 General/Awake → Home 往返的首个 Rendering 周期检查同一 Image、Source 和数据集合、零 Source 重置，并立即捕获图标区域检查可见像素。Rendering 回调和离屏截图不能替代物理屏幕的呈现延迟测量。

## 验证记录

- x64 Release 最终全项目构建成功：0 错误、30 警告，见 `TestResults/Release-3.8.2/build-release-final-console.log` 和根目录 MSBuild 日志。此前首轮全项目为 31 警告（含一次文件复制重试），定向 Settings 构建为 27 警告、Quick Access 为零警告；均零错误。警告主要来自既有模块分析器。最终全项目构建统一了局部构建遗留在不同进程目录中的共享库副本。
- 最新 Settings 单元测试 502/502、WinGet 单元测试 178/178，失败与跳过均为零。Settings 最终报告在 `TestResults/Release-3.8.2/SettingsUnitsResponsive`，WinGet 报告在 `WingetUnits`。
- WinGet 中英文 UI 回归通过，覆盖 Light/Dark 就绪状态、取消请求后的快速重入、保留数据与查询。重入测试停用定时器，确认恢复由当前页面立即查询驱动。
- Home UI 生命周期回归通过：六次 General/Awake → Home 往返首个渲染周期，图标 Source 零变化且像素可见；另覆盖主题变化、隐藏路径更新、过期请求和失败 URI 下次挂载恢复。报告见 `TestResults/Release-3.8.2/ui-lifecycle-refined-console.log`。独立 Quick Access 字体/More/Back 回归也已通过，见 `quickaccess-ui-final-console.log`。
- AI Hub 首开专项通过。交付目录在 13,379,002 字节合成历史、120 条当前发现下，导航同步返回 107 ms，首个标签 Loaded 524 ms，历史就绪 655 ms；已缓存标签同步切换 0–1 ms，下一渲染周期 11–31 ms。最大观测调度间隔 448.9 ms，大部分位于重型标签尚未创建的首次页面布局阶段，仍可能有冷启动停顿。数据来自一次本机 Release 测量，不是物理呈现延迟或与 3.8.1 的受控对照。报告见 `TestResults/Release-3.8.2/delivery-aihub-loading-console.log`。

完整 Typography 回归已在交付目录通过，覆盖实时字体/语言变化、页面与 ViewModel 复用、草稿、展开状态、滚动位置和 Home 图标；见 `TestResults/Release-3.8.2/delivery-typography-console.log`。图标恢复夹具现在等待真实 Unloaded 事件后再挂载，保留代际和像素断言。交付目录的独立 Quick Access 回归也通过，见 `delivery-quickaccess-console.log`。

完整 AI Hub UX 已在交付目录通过：策略初始内容、三份独立草稿、同步撤销、报告/扫描状态、独立标签滚动、详情以及 18 组主题/宽度/标签组合。Audit、Optimization、Inventory 的 7/3/3 个响应状态组均检查激活及目标绑定。报告见 `TestResults/Release-3.8.2/delivery-aihub-full-console.log`。中间失败日志保留：图标资源流、编辑器初始回写、普通容器中的响应状态未激活均已修复；测试改为等待真实加载/卸载/布局事件，保留内容、状态、宽度和像素断言。延迟区域采用具有独立状态根的 UserControl，宽窄布局恢复正常。

UI 回归使用隔离配置与合成数据/注入响应，不启动真实 AI 调用或软件安装；它验证状态、布局和可见像素，不替代实机冷启动体感或真实网络/AI 执行链路。未运行会改写自启动任务的新 Runner 托盘集成测试。

## 交付与恢复

交付目录：`C:\Users\Zen\Repos\Codings\Kit\bin\release\3.8.2`。入口 `Kit.exe` 为 3.8.2.0，1,309,696 字节，SHA256 `12D357AC3EF7B3B4A7752F17FCF2496F00131694D5975E0A45B8D512F8A60EC3`。完整目录共 1,023 文件、670,623,600 字节，无 PDB；8 个依赖清单无缺失，6 项共享库副本检查及 3 个稀疏包 Logo 引用检查通过。文件校验清单：`TestResults/FrameworkReview/Release-3.8.2.manifest.json`。

测试后再次逐文件核对交付目录：1,023 个文件与清单哈希完全一致，无缺失、无新增测试文件。见 `TestResults/Release-3.8.2/delivery-post-test-integrity.json`。

已按授权恢复测试配置，并重启原安装版 `C:\Users\Zen\Repos\Projects\Kit\Kit.exe --autorun`（3.8.1.0）。确认 Kit、AIHub、LightSwitch、NetMap、WinGet 五个进程全部从原安装目录运行，原入口哈希和自启动任务未改变；证据见 `TestResults/Release-3.8.2/installed-restored.json`。交付包独立存放，实机测试前先正常退出原安装版，再启动交付目录入口；需保留整套目录。

以上为本地验证记录。后续按用户授权提交并推送 GitHub；`main` 的版本文件变更会自动触发 CI 和 Release，发布流程要求同一提交的 Windows CI 成功后才创建正式 Release。
