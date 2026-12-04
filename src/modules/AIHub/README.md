# AI Hub (AIHub) 模块与插件开发文档

[English](README.md) · [简体中文](README.md)

本文档记录了将 **Locals (Essential Toolbox)** 移植为 **Kit** 原生插件模块（`AIHub`）的系统架构、关键设计决策、安全边界策略、踩坑教训与工程实践，供后续功能演进与长期维护参考。

---

## 1. 模块基本信息与架构定位

`AIHub` 是 Kit 面向 Windows 11 的智能桌面分析与系统维护中枢。它整合了**系统空间与下载整理优化（Optimization）**与**系统事件安全合规审计（Security Audit）**两大核心模块，并与 Kit 主框架的 AI 服务（AI Services）深度互联，支撑基于本地 LLM / 外部 Agent（如 Codex / Pi CLI）的深度诊断、安全合规与智能修复决策链路。

| 属性 | 配置 / 路径 | 说明 |
| --- | --- | --- |
| **模块名称** | `AIHub` | 统一规范标识符，保持与模块接口大小写一致 |
| **模块键名 (Key)** | `AIHub` | 用于设置序列化、GPO 策略匹配及路由注册 |
| **原生接口 DLL** | `Kit.AIHubModuleInterface.dll` | C++ 原生 DLL，导出 `kit_create()`，实现 `KitModuleIface` |
| **托管业务库** | `Kit.AIHubLib.dll` | 基于 **.NET 10** (`net10.0-windows10.0.26100.0`)，提供日志审计、空间扫描与受控缓存清理 |
| **设置与交互界面** | `AIHubPage.xaml` / `AIHubPageViewModel.cs` | WinUI 3 + Mica Alt 界面体系，内嵌于 Kit Settings 进程中 |
| **设置与 DTO** | `AIHubSettings.cs` / `AIHubProperties.cs` | 注册至 `KitModuleCatalog`、`EnabledModules` 与 `SettingsSerializationContext` |
| **持久化数据目录** | `%LOCALAPPDATA%\Kit\AiHub\` | `State\audit_history.json`（审计历史存档，最多保留 200 条 + 30 天轮转）与 `chains\`（任务策略与 Agent 上下文） |
| **路由与深度链接** | `kit://settings/AIHub` | 注册于 `Common.UI/SettingsDeepLink.cs`，支持外部或全局搜索直接跳转 |

---

## 2. 架构拓扑与执行链路

### 2.1 分层架构
```
┌────────────────────────────────────────────────────────────────────────┐
│                        Kit Settings UI (WinUI 3)                       │
│  - AIHubPage.xaml (Optimization 选项卡 & Security Audit 选项卡)         │
│  - AIHubPageViewModel (双模式扫描、响应式状态绑定、防重入调度)              │
│  - FindingDetailsPane.xaml (非阻塞审计事件详情与依据侧边抽屉)            │
│  - Settings -> AI Services -> Essential Policy 策略配置面板            │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │ Managed Ref / In-process
┌───────────────────────────────────▼────────────────────────────────────┐
│                  Kit.AIHubLib (.NET 10 Managed Library)                │
│  - EventLogService: System/Application/Setup/Forwarded 聚合；Full 模式另读 Security/防火墙 │
│  - HealthScoreCalculator: 0-100 加权健康评分算法与风险严重等级归纳         │
│  - CacheCleanupService: 安全白名单临时缓存扫描与生命周期分析               │
│  - DownloadOrganizerService: Downloads 根目录分类扫描与单层归档整理      │
│  - RecycleBinHelper: Windows COM IFileOperation 回收站封装（未接线）   │
│  - AuditHistoryStorage: 历史审计 JSON 结构化存储与版本轮转管理           │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │ IPC / Lifecycle Sync
┌───────────────────────────────────▼────────────────────────────────────┐
│                    Kit.exe Runner (C++ Win32 Core)                     │
│  - 动态加载 Kit.AIHubModuleInterface.dll                                │
│  - 模块生命周期（Enable/Disable/Init/Destroy）与设置消息分发             │
└────────────────────────────────────────────────────────────────────────┘
```

### 2.2 Essential Policy 决策闭环链路

AI Hub 设立了统一的 AI 驱动策略链路，将系统规则策略、智能体分析与桌面操作安全缝合：

$$\text{Codex / Pi CLI} \longrightarrow \text{Essential Policy} + \text{对应 AGENTS.md} \longrightarrow \text{Analysis Summary} \longrightarrow \text{Suggested Action}$$

1. **Essential Policy 全局策略配置**：
   位于 Kit Settings &rarr; AI Services，通过 `Essential Policy` Expander 折叠组暴露，包含：
   - **Security Audit Policy** (`chains/security-audit/AGENTS.md`)
   - **System Optimization Policy** (`chains/system-optimization/AGENTS.md`)
   - **Weekly Stability Report Policy** (`chains/windows-stability-report/AGENTS.md`)：独立周报模板，包含双语结构、证据引用、覆盖盲区及 P0–P2 建议。源码模板嵌入资源并在首次使用时部署；不覆盖自定义内容。
2. **策略沙箱与隔离加载 (`SecurityPolicyService`)**：
   - 外部扩展模块只能从自身专属目录 (`modules/<pluginId>/Chains/<taskId>/`) 加载策略，严格禁止跨模块覆盖或回退至用户目录。
   - 内建 `aihub` 模块优先读取 `%LOCALAPPDATA%\Kit\AiHub\chains\` 中的自定义策略；若文件缺失则安全降级使用 `TaskPolicyDefaults.cs` 中的内置基准策略，杜绝因外部文件损坏造成服务瘫痪。
3. **结构化产出**：
   Agent 在策略约束下分析 EventLog 异常指标或临时空间沉冗，生成结构化摘要与操作建议，提交给用户确认后方可进入执行流。

---

## 3. 核心功能与安全边界设计

### 3.1 空间优化 (System Optimization)

在“空间占用分析”中展开一个位置，可以查看相较上次扫描增加或减少的容量。两次扫描都完整测量同一路径、且排除的嵌套位置相同时才显示差值。两次测量相同会显示占用未变。

针对磁盘空间清理与下载归档，界面与交互严格对齐原型标准（`media_1789645291159.png`）：

1. **工作流卡片 (Workflow Card)**：
   - 扫帚图标与清晰操作指引，支持“快速扫描 (Fast scan)”与“深度扫描 (Deep scan)”。
   - 具备实时进度环与动态取消机制 (`CancellationTokenSource`)；执行阶段显示 `(n/N)` 进度。**扫描耗时统计尚未实现**（README 此前声称具备，属超前描述）。
2. **三组核心度量磁贴 (Metric Tiles)**：
   - `Candidates`：扫描发现的可优化文件总数与总体积。
   - `Selected items`：当前勾选待处理的文件项数与体积（支持全部全选/按分类多选）。
   - `Safety boundary`：标注 `Read-only` / `Reviewed snapshot` 安全保护边界（文案定义于 ViewModel，当前视图尚未绑定）。
3. **两大受控扫描区域 (Scan Areas)**：
   - **Downloads 根目录归档**：严格仅针对 Windows Downloads 根目录下至少 10 分钟未修改的孤立文件，按扩展名进行单层分类（`Documents`, `Compressed`, `Programs`, `Music`, `Video`, `Pictures`）。图片整理到 `Downloads/Pictures`，支持 JPG/JPEG/JPE/JFIF、PNG/APNG、GIF、BMP/DIB、TIF/TIFF、WebP、AVIF、HEIC/HEIF、SVG 和 ICO，扩展名不区分大小写；未知类型和未完成下载留在原处。**绝不递归扫描或移动子文件夹**。
   - **临时文件白名单清理**：仅针对系统用户 `AppData\Local\Temp`、浏览器安全缓存目录进行白名单匹配。
4. **绝对安全三边界 (Triple Safety Boundaries)**：
   - **严格排除系统敏感路径**：绝对禁止扫描或触碰 `C:\Windows`、`Program Files`、`Program Files (x86)`、`System32` 等关键目录。
   - **复核式清理，永久删除**：清理仅针对扫描时固定的已审核快照逐文件执行；执行前重新复核范围、白名单、时效、链接、占用与修改时间，新文件、变更、锁定或不可访问的文件一律跳过。删除为**永久删除**，不经过回收站、无法 Ctrl+Z 还原；错误不会扩大范围或提升权限，取消仅停止后续文件。
   - **只读建议模式**：扫描结果默认仅供查看，必须经用户主动勾选与二次确认才能触发整理或入站操作。

### 3.2 安全审计 (Security Audit)

AI Hub 使用紧凑的固定页头：标题与模块开关位于同一行，下方是服务状态和三个功能页签。审计主卡片按“扫描操作与历史 → 健康评分 → 系统概况 / 问题清单”排列，两个结果视图互斥显示，AI 分析位于下方；优化和任务策略沿用同一套卡片表面、16 DIP 内边距与标题层级。功能页保留各自滚动位置，窄窗口将双列内容改为单列，模块开关、服务设置和页签始终可达。

“系统问题概况”绑定已经完成的扫描快照：Full scan 的 2D、1W、1M 分别对应 2、7、30 天。概况先显示实际起止时间与高、中、低风险数量，再用分类卡片展示问题数、优先问题和发生次数；点击卡片进入该类全部问题的清单，风险数字进入对应风险筛选，“查看全部”清除筛选并打开完整清单。清单先按风险排序，同为 High 时优先展示含 Critical 原始证据的问题，再按发生次数排序，不再默认截取前三条；分类、日志来源和风险独立组合，清除筛选恢复全部结果。返回概况时恢复到原分类卡。宽窗口的详情与清单并排，窄窗口使用可关闭的详情侧栏；上/下一项只在当前匹配结果中导航，筛掉当前问题时关闭详情。宽窗口使用两列卡片，窄窗口自动改为单列。健康评分只在主卡片的摘要展示，检查事件数和问题总数放在概况底部，统计口径通过信息按钮查看。修改下次扫描范围时保留上一份概况，完成新扫描后更新；明细筛选不改变概况。历史加载使用快照原来的时间范围，不使用当前下拉选项重新标注。没有时间范围的旧快照明确标为已记录时段。日志读取失败、达到每通道事件数量上限和 AI 分析未完整完成时，概况保留对应说明。发生次数按问题分别统计，不同问题可能引用同一原始事件，不能当作唯一事件数。旧版审计周/月报归档的健康分取每天最后一次扫描，问题则汇总当天所有扫描；同一扫描的 AI 修订替换原贡献，重叠扫描次数不相加。

Windows 事件等级与审计风险分开：Critical（1 级）或 Error（2 级）标签不自动产生 High。规则联合校验日志、提供者和事件编号，按已知应用或服务区分故障，不将 Hyper-V 等来源复用的编号误判为磁盘损坏。普通应用崩溃、搜索索引错误和服务故障默认为待核验的可靠性问题，完整 AI 审核可按影响、恢复和关联证据降低或排除；未完成审核时保留未覆盖的本地证据。确认的严重整机中断或数据完整性事件保留 High，未知原因不写成确定诊断。新报告记录风险策略版本，旧版已被抬级的报告明确提示重新审计，不能仅凭已存事件等级再次升 High。精确匹配、完整且未截断的七天原始快照可重建本地判断；缺失或错配的证据不用于猜测，旧报告不能作为现行完整评分或 AI 审核证明。

AI 分析默认采用增量模式。`State/audit_analysis_cache.json` 只保存最近一次完整成功分析的证据指纹、时间、通道/提供者上下文与已验证问题，最多 400 条证据、8 MiB，不保存原始日志。新增、修改、移出扫描窗口的事件会使对应来源重新分析；同时补入变化事件前后 5 分钟的来源上下文，以及新摘要明确提到的既有受影响对象，再重查相关问题的证据链。时间关联只从变化事件扩展一次，不沿邻近时间无限扩展。未受影响的问题复用，正文和结构化字段的证据编号同步转换；正文引用也参与验证与缓存失效。旧版缓存自动失效并重新分析。重复内容的独立事件仍分别计数。配置、凭据、语言或策略改变后重新分析；取消、失败或仅有部分结果均不推进成功缓存，重试仍处理未完成证据。Full scan 重新读取选定窗口并继续使用当前模型分析；报告按钮统一为“更新 AI 报告”，分析当前扫描证据并复用未变化结果，不提供独立重新分析菜单。报告元信息显示本次分析与复用的事件数。

分析继续使用 AI service 已有的 Codex/Pi 内核、结构化输出、批处理、并发与回退。安全扫描在保留相关证据共同分析的前提下，按实际并发预算平衡独立证据组，避免不足 64 条就只能单 worker，或固定拆成 64＋6。默认两个并发槽下，彼此独立的 28 条可拆成 14＋14、70 条可拆成 35＋35；相关组优先保持完整，不保证每次都等分。小输入避免额外进程，服务或任务关闭子代理时保持原批次；每批仍受条数和编码字节上限约束，完整的重复事件组不拆开。宿主管理的 worker 保留证据编号、统一截止时间、取消、独立校验和合并语义；Codex 原生委派工具继续关闭，避免绕过宿主并发与审计边界。此设计参考 [Codex 官方子代理指南](https://developers.openai.com/codex/multi-agent) 的独立任务并行及协调者汇总方式。

分组保留同日志/提供者的证据、相隔不超过 5 分钟的事件（包含压缩组内每次发生的时间），以及历史发现引用和摘要明确提及受影响对象所连接的来源。关系只作为内存中的分批约束，不改变缓存存储格式。未知时间或来源不增加分割点；部分成功后的重试保守保留原批处理规则。关联组超过原来的 64 条或 96,000 字节硬上限时仍须分批，平衡过程不会额外拆开原先可共同分析的关联组。

默认安全审计策略 v6 要求 worker 只分析分配到的证据，不再次委派或等待其他 worker；按具体问题和受影响组件合并同类重复证据，分别说明事实、原因假设、验证步骤、确认后的修复建议和恢复判据。运行时策略来自 `TaskPolicyDefaults.DefaultSecurityAuditInstructions`，部署到 `%LOCALAPPDATA%\Kit\AIHub\chains\security-audit\AGENTS.md`。仅精确匹配的旧内置默认策略（含 v5）自动迁移，自定义 AGENTS.md 保留原文。建议仍由用户决定是否执行。

排查慢扫描时，先对照 `AIHub/Logs/diagnostics.json` 的 `role`、`batchIndex`、`inputItemCount`、`queueMilliseconds`、`elapsedMilliseconds` 和 native completion 时间，以及 Settings 日志的计划批次和实际 active/queued 数。区分只有一个批次、批次失衡、排队、模型生成与清理耗时；模型和 effort 保持用户配置，真实速度需在相同模型及证据下验证。

共享 AI 服务对同一配置下并发的就绪检测复用一次底层请求；取消单个调用方的等待不影响其他等待方，停止引擎会取消底层检测。配置变更后，旧结果不能写回新的就绪状态。

针对企业和高级开发者的合规审计需求，提供高效的事件日志提取与诊断能力：

1. **多日志源实时采集**：
   通过 `EventLogService` 检索 `System`、`Application`、`Setup`、`ForwardedEvents` 四通道（拓展模式，标准权限）；**完整模式**（需提权）额外读取 `Security` 通道与 Windows 防火墙事件，覆盖登录失败（Event 4625）、提权操作（Event 4672）、服务异常挂起（Event 7031）等高危事件。Security 通道仅检索审计白名单事件 ID（4624/4625/4672/4688/4697/1102/4719 等），避免全量扫描。
2. **0-100 安全健康评分 (`HealthScoreCalculator`)**：
   - 基准分 100 分。
   - 按严重等级加权扣分：高危事件 (High) 每项 15 分（封顶 60），中危事件 (Medium) 每项 6 分（封顶 25），低危警告 (Low) 每项 1.5 分向上取整即 2 分（封顶 15）。总扣分封顶后结果钳制在 0~100。
   - 动态更新健康度评级（Good: 80~100，Warning: 60~79，Critical: <60）。
3. **审计问题清单与详情侧栏 (`FindingDetailsPane`)**：
   - 结构化呈现事件发生时间、来源通道、事件 ID、风险等级及一句话摘要。
   - 点击问题后，详情侧栏展示原始事件详情、规则生成的建议操作（`PriorityActionText`）与事件证据，支持一键复制诊断信息。
- **AI 深度分析**：审计页签的“AI 深度分析”按钮将事件提交给 security-audit 策略链，返回的 issues 显示在独立 AI 报告面板；优化批量执行会列出失败文件与原因。
4. **审计历史归档 (`AuditHistoryStorage`)**：
   - AI Hub 的“周报 / Weekly report”入口点击后自动生成最近七天 Full 周报，不沿用审计历史日期。`WeeklyReportService` 与审计 Full Scan 独立，分别维护进度、取消和缓存，不改变审计所选周期或结论。
   - **Fast（旧接口兼容，界面不再提供）**：读取 `State/weekly-scans/weekly-scan-YYYY-MM-DD.json` 中的七天扫描快照，直接复用原始证据和已有发现，不采集、不调用 AI。旧审计历史只有发现而无原始事件时，图表计数显示未知；没有七天 Scan 时明确提示，不能偷偷升级为 Full。
   - **Full**：独立采集本期七天 System/Application/Setup 的 1–4 级事件，不读 Security，通过共享 AI Service 和 `windows-stability-report` 策略分析。最近七天内结束的最新完整审计是可选参考，原扫描可为 2 天、7 天或 30 天；保留其真实时段，不混入新采集计数。历史记录没有 Full/Quick 命令来源标识，按已记录的完整性和截止时间判断，不推断来源。继承当前模型、effort、上下文与安全策略，不增加第二条模型执行路径；输入按证据分组限量，并公开截断情况。上期比较只读取时间窗匹配的完整已存 Full 周报，缺失或被 Top-N 裁掉的分组不能当成零。
   - Fast/Full 存储保持兼容。界面每次点击周报均重新采集和分析，执行中重复点击只激活现有窗口。顶栏不含模式、刷新、Open PNG 等选项，取消和失败重试位于正文进度区。环境信息完整换行，标题区域及图片高度随内容增长。失败、取消、降级、部分结果或运行中配置变化不覆盖旧完整报告。先保存中英文 Markdown，再渲染对应语言与主题 PNG，在 Mica 窗口展示。
   - 快照限制每份 12,000 条、8 MiB，删除 RawXml，仅保存稳定性通道；每模式报告与扫描快照最多保留 30 天。审计历史最多 200 条且不超过 30 天，旧摘要/月报仅保留兼容。空增量扫描不抹除原证据，同一扫描的 AI 修订替换原贡献，不重复增加扫描计数。

---

## 4. 关键踩坑教训与解决方案

### 4.1 Windows SDK `makepri.exe` 资源键大小写碰撞 (PRI277 故障)
- **痛点**：
  在 `Resources.resw` 中，旧资源可能存在 `AiHub_` 前缀，而新标准使用 `AIHub_`。尽管在 .NET 编译器中通过，但 Windows App SDK 的资源打包工具 `makepri.exe` 是**大小写不敏感 (Case-insensitive)** 的。两组同名不同大小写的键名共存会触发致命编译报错：
  `PRI277: 0xdef00052 - Conflicting values for resource ...`
- **经验与规范**：
  所有新模块的资源键名统一遵循全大写缩写规范（如 `AIHub_EnableSettingsCard`），严格删除所有旧的混淆大小写键（`AiHub_`），并在修改后运行 `msbuild /t:GeneratePri` 验证无重复。

### 4.2 WinUI 3 XAML 属性与子内容冲突 (WMC0035 错误)
- **痛点**：
  在 XAML 中定义按钮时，若同时编写了属性 `Content="Fast scan"` 且在标签内包含了 `<StackPanel>` 子元素，WinUI 3 XAML 编译器将报错 `WMC0035: The property 'Content' is set more than once`。
- **经验**：
  富文本/图标按钮必须移除属性级 `Content`，仅使用内嵌子元素定义其内容结构。

### 4.3 XAML `x:Bind` 作用域与静态方法约束 (CS0176 错误)
- **痛点**：
  在页面代码后置（Code-behind）中，若将 Tab 状态转换方法（如 `IsAuditTab(int index)`）声明为 `static`，而在 XAML 中使用 `{x:Bind IsAuditTab(ViewModel.SelectedTabIndex)}` 时，生成的 C# 绑定代码会尝试通过页面实例引用该静态方法，导致报出 `CS0176: Member cannot be accessed with an instance reference`。
- **经验**：
  页面专用的 `x:Bind` 转换辅助方法应统一声明为普通的**实例方法**（Instance methods），使编译器生成安全无歧义的实例绑定调用。

### 4.4 C++/WinRT 与 .NET 10 代码生成器冲突 (CsWinRT1028 与 SA 规则)
- **痛点**：
  当类实现了 `INotifyPropertyChanged` 并跨 WinRT ABI 时，CsWinRT 要求类型及其父类必须标记为 `partial`，否则抛出警告 `CsWinRT1028`；同时 StyleCop (`SA1316`, `SA1509`) 对元组命名和代码排版有极其严苛的格式检查。
- **经验**：
  所有数据模型（如 `TempFileInfo`）显式标记为 `public sealed partial class`；返回元组元素一律使用 PascalCase（如 `(int Succeeded, int Failed)`）；JSON 序列化器使用静态缓存实例避免热路径反复分配。

---

## 5. 项目目录结构

```
src/modules/AIHub/
├── AIHubLib/                                   # .NET 10 托管业务库
│   ├── Kit.AIHubLib.csproj                     # 目标 net10.0-windows10.0.26100.0
│   ├── Models/
│   │   ├── AuditIssueEnhanced.cs               # 增强安全审计事件模型
│   │   ├── AuditResult.cs                      # 完整审计报告快照
│   │   └── TempFileInfo.cs                     # 待优化临时文件与下载文件实体
│   ├── Services/
│   │   ├── CacheCleanupService.cs              # 临时缓存白名单扫描与受控清理
│   │   ├── DownloadOrganizerService.cs         # 下载目录单层扩展名智能分类
│   │   ├── EventLogService.cs                  # Windows 4大事件通道日志聚合检索
│   │   ├── HealthScoreCalculator.cs            # 0-100 健康评分扣分加权算法
│   │   └── RecycleBinHelper.cs                 # COM IFileOperation 回收站封装（未接线）
│   └── Storage/
│       └── AuditHistoryStorage.cs              # 历史审计持久化与轮转存储
│
├── AIHubModuleInterface/                       # C++ 原生模块接口 DLL
│   ├── Kit.AIHubModuleInterface.vcxproj        # C++/WinRT 原生工程
│   ├── dllmain.cpp                             # DLL 入口点
│   ├── AIHubConstants.h                        # 模块 GUID 与静态常量定义
│   └── trace.h / trace.cpp                     # ETW 事件跟踪支持
│
└── README.md                                   # 本开发文档
```

---

## 6. 测试与验证清单

每次针对 AI Hub 进行修改或功能迭代后，必须执行以下三层全量验证：

1. **AiHub 专用测试套件**：
   ```powershell
   dotnet test src\common\AiHub.UnitTests\Kit.AiHub.UnitTests.csproj -c Debug /p:Platform=x64 --nologo
   ```
   - 验证项：全部通过（含严格策略隔离、Agent 任务降级、CLI 运行器与审计核心计算，以及新增的 HealthScoreCalculator/DownloadOrganizer/AuditHistoryStatistics/AuditHistoryStorage/EventLogService/AuditSchedule/OptimizationOutcome 测试）。截至 fix 分支为 151 通过 / 1 跳过。

2. **Settings UI 单元测试**：
   ```powershell
   dotnet test Debug\x64\tests\SettingsTests\net10.0-windows10.0.26100.0\Settings.UI.UnitTests.dll --no-build --nologo
   ```
   - 验证项：全部通过（验证模块目录注册、设置 JSON 序列化、仪表板激活状态及版本对齐）。截至 fix 分支为 199 项。

3. **全工程构建验证**：
   ```powershell
   & 'C:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe' 'Kit.slnx' /t:Build /p:Configuration=Debug /p:Platform=x64 /m /nr:false /nologo
   ```
   - 验证项：全解决方案 0 Errors 成功编译，输出产物就绪于 `x64\Debug\`。
