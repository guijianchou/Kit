# Changelog

**Language / 语言:** English | [中文](#更新日志)

## English

### 3.8.4 (2026-12-03)

- **Audit risk correction (December 4 Debug revision):** separate Windows event level from audit risk, qualify rules by provider/log/event ID, and keep application/service failures separate. Stop regrading ordinary crashes and Search errors as High after AI review or history load, and stop interpreting Hyper-V event 15 as disk corruption. Preserve confirmed serious-impact evidence and unreviewed local failures. Mark reports from the old risk policy for re-audit and exclude them from current complete-review claims.

- **NetMap MTR:** run up to eight ICMP probes concurrently and publish completed hops immediately in TTL order, so silent earlier hops no longer delay downstream route and map updates. Retain the 24-hop limit, 1,500 ms probe timeout, cumulative statistics and one active sampling round. Cancel and drain probes beyond the nearest reached destination, and keep unfinished rows out of packet-loss counts.
- **AI scan scheduling:** balance independent evidence groups across the configured host-managed workers while preserving same-source events, nearby occurrence times and known cross-source findings. Keep packed records and evidence IDs intact, retain task deadlines, cancellation and provenance checks, and report planned worker limits and actual queue/activity counts. The selected model and effort remain unchanged; Codex native delegation remains disabled.
- **Policies and maintenance:** update the runtime security-audit `AGENTS.md` template to v5 with bounded worker responsibilities and concise supported findings. Migrate only exact shipped defaults and preserve customized policies. Document scan diagnostics, related-evidence boundaries and NetMap cancellation/statistics checks in contributor guidance.
- **Performance limits:** densely related evidence can still require one worker. AI scan speed depends on the available independent groups and model latency; parallel scheduling does not guarantee a speedup for every scan.

### 3.8.3 (2026-12-01)

- **Loading follow-up:** defer the AI Hub history calendar and directory summaries until opened, batch restored findings, and warm the unused analysis tab only after input is idle. Present retained UDPtest rows before applying hidden measurements and redrawing charts.
- **WinGet status:** keep service readiness separate from package-operation progress. Checking, downloading and installing retain the Ready badge while the operation area shows progress and cancellation.
- **AI completion:** grant a single bounded cleanup allowance after successful native completion near the route deadline; retain caller cancellation, task deadlines, result validation and process cleanup. Record native completion, exit, pipe drain, validation and cleanup timings.
- **Diagnostics:** read active product logs with shared handles, continue after individual read failures, and summarize first/repeat navigation and loading stages. Export bounded exception counts in the background with sampled business frames; keep request content and credentials out of the diagnostics archive.
- General settings now creates AI editors after their configuration loads and reveals them once their layout settles. A single background read supplies the backup filename, source, date and comparison status.
- AI Hub reads audit history on the first visit to the audit tab and reuses parsed history across date selections while the file is unchanged. A failed read preserves the report, findings and statistics and offers a retry for the requested date. Saving a scan calculates statistics directly from the records retained by that save.
- WinGet polls every five seconds while connected and idle and every second during active operations or recovery. Returning to the page or receiving a command acknowledgement triggers an immediate status read.
- Settings logs now separate shell XAML initialization, Home construction and binding, and LightSwitch configuration and XAML loading during the first visit.

### 3.8.2 (2026-11-30)

- **Settings and Home reuse:** retain Settings and its visited pages when closed to the tray, while preserving real shutdown and settings flush. Open Settings immediately on a single tray click when Quick Access is disabled, and use the existing IPC path for Quick Access navigation. Home shares recent direct/proxy observations and in-flight requests, and retains decoded Quick Access icon pixels across navigation instead of clearing and reloading each image.
- **AI Hub loading:** remove synchronous browser-profile discovery from page construction, defer expensive tab content and retain it after creation, and parse policy Markdown only when its preview is needed. Keep running analysis, drafts and scroll state across navigation; hidden presentation updates are coalesced before returning.
- **WinGet readiness:** distinguish a completed availability check with an unknown version from a check still in progress. Refresh status immediately after rapid navigation, reuse successful availability checks for a bounded interval, and retain recovery when a check fails or expires.
- **Loading stability:** load and project NetMap data asynchronously, construct map geometry in bounded UI batches, and preserve hidden measurement sessions. Batch Localserver log catch-up, gate edits until its initial catalog has loaded, and retain hidden UDP history. Avoid redundant localization and appearance work while preserving dynamic content, live language/font changes and theme updates.

### 3.8.1 (2026-11-29)

- **Interface refinements:** place Recent Codex calls above Session activity in AI Usage. Remove WinGet's repeating operation pulse and indeterminate installation animation; keep real percentage progress, show static phase and byte information when the percentage is unknown, and use translucent Mica surfaces with distinct selection and status colors. Simplify the weekly image header to basic system information and display a finding-based stability score using the existing audit deductions; incomplete coverage or missing complete review remains unscored.
- **Tray theme refresh recovery:** only cache an applied tray theme after Explorer accepts the icon. Recover rejected updates by re-adding the icon and retrying briefly; keep the taskbar system theme as the color source and retain the original black/white icon assets.
- **Simplified AI reports:** use a consistent Update AI report action for current audit evidence. Weekly report now automatically collects and reviews the latest seven days in Full mode, optionally referencing the latest complete audit ending within the last seven days, preserving its original 2-day, 7-day or 30-day window. Remove the report toolbar options; keep progress, cancellation and retry in the body. The basic environment summary wraps, expanding the header and PNG instead of overflowing; full environment details remain in the Markdown report.

### 3.8.0 (2026-11-28)

Consolidates all changes since 3.6.8, including the work previously listed under the unreleased 3.6.9 entry.

- **Critical/Error risk floor:** Windows Critical (level 1) and Error (level 2) evidence always produces at least High risk in local rules and the final AI assessment. AI may explain or group these events but cannot downgrade or silently discard them; omitted high-risk evidence remains visible. Validate primary and related evidence references before applying AI findings. Prioritize Critical evidence over repeated Error events in summaries, while still allowing AI to correct warning/information findings. Restore the floor for saved findings with an observed level or an exactly matching seven-day raw snapshot, without another model call; do not guess from mismatched historical evidence. Summary wording now describes the scan's actual risk coverage.
- **Independent seven-day reports:** separate weekly reports from audit Full Scan, with their own service, progress, cancellation and mode caches. Fast reuses a saved exact-seven-day scan without collection or AI calls. Full independently collects the current seven days of System/Application/Setup levels 1–4, excludes Security, and uses the configured AI Service model, effort and context; the saved scan is reference material. Compare only with matching saved baselines. Failed, partial, degraded, fallback-model or configuration-changed reviews cannot replace a complete report. Remove the monthly action while retaining legacy document compatibility.
- **Evidence-led stability assessment:** report kernel/power failures, hardware/display/storage errors, sleep/resume, service/update changes and warning noise with counts and coverage limits. Group 41/6008 shutdown evidence and application crashes by process/module/exception/offset. Distinguish healthy NTFS notices from faults. Present the weekly verdict, trends, newly observed problems, prioritized remedies and blind spots; missing coverage and omitted baseline groups remain unknown rather than healthy zeros. Maintain the dedicated bilingual `AGENTS.md` template in the weekly policy editor while preserving custom policy content.
- **Markdown and Mica presentation:** save matching Chinese and English Markdown first, then render the corresponding PNG dashboard with daily charts, shutdown/sleep timelines, crash comparisons and warning heatmaps. Reports follow the interface/system language and share one evidence version. Unify the title bar, controls, image header and footer in light and dark themes; transparent image gutters expose the Mica surface. Reuse unchanged recent reports and their images; explicit Full updates recollect and analyze.
- **Visible report generation:** replace the blank report body during generation with animated progress, the current collection/analysis/rendering stage and elapsed time. Keep cancellation, failure and retry states visible, and preserve the previous preview while updating. Restore the Full scan button's accent/disabled state correctly after navigation or background completion.
- **Thirty-day retention and AI Usage:** physically remove expired audit reports, analysis histories, scan snapshots and AI Usage records from their stores. AI Usage opens on the current local day with correct daylight-saving boundaries. Strengthen the selected range, Active indicator and running-session card borders, and fill beneath their rounded strokes to remove the pale/blurred corner fringe in both themes.
- **Safer temporary cleanup:** expand user-level cleanup to recognized temporary compiler artifacts, Windows Internet cache leaves and dedicated ccache/sccache caches, alongside thumbnails and DirectX shader caches. Generic Temp cleanup preserves source files, unknown content and project trees. Recheck scope before execution and retain age, file-lock, credential/configuration and confirmation protections. Administrator-managed Windows Update, Defender and Delivery Optimization stores remain excluded.
- **WinGet confirmation and progress:** give package confirmation a continuous theme-aware Acrylic surface. Capture native console progress, show download quantities and reported percentages, and distinguish downloading, installing and verification. Keep indeterminate feedback when an installer supplies no percentage; progress parsing does not determine success. Preserve native installer/UAC and cancellation behavior.
- **NetMap alignment:** align the MTR route surface with the map in wide and stacked layouts. The hop list fills the space below its header and scrolls internally, including empty, short and long routes.
- **Regression tooling:** add coverage for weekly evidence, localization, retention, cleanup boundaries, WinGet progress and audit risk floors. Isolate deliberately generated UI smoke exceptions from production crash logs and restore the original log bytes after each fixture.

### 3.6.8 (2026-11-27)

Consolidates the changes developed in 3.6.4–3.6.8 since the 3.6.3 release.

- **Audit periods and report actions:** selecting 2D, 7D or 30D automatically loads evidence, reuses covered intervals and collects only missing ranges. Use one report action to generate, view, update or retry; remove the separate regenerate and scan-selected-period entries. Split audit state, range handling, findings and report presentation into dedicated components.
- **Complete Full scan workflow:** reread the entire selected period and then invoke the current AI model through the shared service. Keep one timer and cancellation path through collection and analysis; only mark the workflow complete after a complete AI result. Explicitly report unavailable AI or empty evidence, and log collection windows, read/reused counts and the final AI outcome separately.
- **Reliable report replacement:** complete AI reviews replace earlier judgments for the evidence they cover, including reduced severity and dismissed findings. Model/configuration changes invalidate analysis reuse; record the successful models/routes and keep fallback or mixed results out of the primary-model completion cache. Replace the same scan's pending history contribution, preserve unreviewed evidence and other dates, and retain the previous complete report after partial, failed or cancelled replacement.
- **Audit batching and deadlines:** group exact duplicate events while preserving every occurrence timestamp and original evidence reference; process up to 64 groups per batch within the input-size limit and avoid duplicating remediation text. Allow 900 seconds per audit route within the 1,800-second task deadline. A local route deadline no longer silently switches a slow primary audit to a fallback model; eligible endpoint failures can still use the configured fallback. Preserve the selected model, reasoning effort, context configuration and service concurrency.
- **Actionable findings and period reports:** new and saved findings include component-specific checks, conditional remedies, impact/recovery notes and outcome verification. Weekly/monthly reports lead with an overview, coverage gaps, recurring issues and priority actions, with complete findings loaded on demand. Preserve archived coverage and withhold comparisons between scores based on different evidence.
- **Broader system diagnosis and file protection:** add advisory analysis of bounded storage summaries, CPU/memory samples, startup counts and existing audit evidence. File operations remain separately reviewed and confirmed; enforce document, credential and configuration protection during scanning, AI output validation and execution.
- **Native analysis tool restrictions:** disable advisory-worker tool capabilities in both feature settings and the native model catalog, preventing model-level code mode from reintroducing execution, input or goal tools. Preserve inference settings and host output validation.
- **NetMap and AI Usage:** add more detailed offline geography, country/city labels, a distance scale and direct map navigation. Give AI Usage metrics distinct theme-aware colors, clearer hierarchy and layouts that adapt to narrow windows.
- **Validation:** x64 Debug builds with zero warnings/errors; 729 AI Hub core tests, 460 Settings tests and English/Chinese WinUI checks pass. A real 7D audit analyzed all 292 events through Astra/Main without fallback and produced 27 findings with remediation plans. It took 12 minutes 24 seconds at `max` effort, so large audits still have a substantial waiting cost. Real Windows event collection verified interval reuse across 2D/7D/30D; actual period-button automation remained blocked by a window-binding error.

### 3.6.3 (2026-11-26)

- Aligned the Home top-right `Kit Update` control with the subtitle baseline (`Monitor your system...`) and redesigned its icon badge with theme-adaptive translucent accent/semantic surfaces and crisp Fluent strokes unified across Light, Dark, and High Contrast themes.
- Fixed the theme-adaptive monochrome system tray icon (`PowerToysWhite.ico` / `PowerToysDark.ico`) failing to follow Windows system theme switches by eliminating the startup race with `LightSwitchService`, handling `WM_SETTINGCHANGE`/`WM_THEMECHANGED`/`WM_DPICHANGED` on the tray UI thread, loading DPI-matched icons without `LR_SHARED`, and fixing `ThemeListener` event-handle leaks.
- Upgraded AI Hub System Optimization (`AGENTS.md` v5): unmatched loose Downloads files (≥10 min unchanged) now fall back to AI classification or `Downloads\Others` instead of remaining orphaned; `%TEMP%` residuals and expanded modern Windows caches (`pnpm-cache`, `go-build`, `Yarn\Cache`, `Cargo` registry cache, `LocalLow\NVIDIA\PerDriverVersion\DXCache`, `CrashDumps`, `WER`, `uv\cache`, `Gradle`, multi-profile Chromium/Firefox/VS Code caches, ≥7 days unchanged) are grouped into compact semantic buckets (`BatchSize = 32`) so AI approves disposable scratch/cache buckets in ~1 batch while isolating personal documents/credentials; local pre-scan & storage inventory now run in parallel with single-pass root/NuGet traversal, zero redundant per-file reparse/sidecar syscalls, and Win32 `CreateFileW(DELETE, 0)` exclusive lock probing (avoiding synchronous AV content scans); locked/in-use temp and cache files are automatically skipped during both scan and execution without failing the run.

### 3.6.2 (2026-11-26)

- Restored a unified, divider-free full-width quick-jump bar below the Settings heading with low-saturation section icons and a left-to-right fading translucent Mica accent wash that adapts to Light, Dark, and High Contrast themes.
- Redesigned the Home top-right `Kit Update` entry in native borderless Windows 11 style aligned with the Home header, showing live check status (`Last checked: ...`, `Checking for updates…`, `Update available`, `Restart to update`, or error states) with click feedback and direct navigation to Settings → Version & updates.
- Fixed Quick Access icons becoming blank when returning to the cached Home page from Settings or another plugin by rebinding fresh `BitmapImage` instances on visual-tree re-entry and theme changes.

### 3.6.1 (2026-11-26)

- Persisted Codex AI Usage history in SQLite (`winsqlite3.dll`, zero NuGet SQLite dependencies) with detailed v2 telemetry (model provenance `codex`/`config`/`legacy`, configured vs reported model, thread ID, API mode, reasoning effort, context window, batch/item counts, prompt/output sizes, queue/execution duration, retries, exit codes) and separated pre-SQLite legacy unattributed rows from real model shares.
- Upgraded the AI Usage flyout with uniform fixed dimensions across Overview, Models, and Activity, left-aligned placement directly above the AI usage footer item (`TopEdgeAlignedLeft`), a higher-clarity translucent thin-acrylic backdrop with glass cards and richer semantic colors, and removed the redundant `Runtime statistics` expander from General → AI services.
- Fixed startup theme synchronization ordering in Settings and Quick Access windows.

### 3.6.0 (2026-11-26)

- Reuse plugin pages and view models during navigation, pause hidden-page work, and load AI Service independently from basic settings. Preserve cached rows and theme updates in UDPtest and Localserver.
- Use section headings and individual setting cards in General, align the font-size selector with the other appearance controls, and preserve live font changes in Settings and Quick Access.
- Add an AI session-usage flyout above Settings and show the installed version and available update status in the Home header without starting automatic update checks.
- Keep the global AI policy editor independent from AI Hub task-policy selection, preserving each draft and its discard action across navigation.
- Add incremental AI Hub log analysis with evidence-aware invalidation, issue grouping, and saved weekly/monthly reports. Keep incomplete coverage visible and preserve report evidence across raw-log retention.
- Restore distinct sea, land and coastlines in NetMap, adapt route framing and headers to the viewport, and show location, ASN and measurements in selected-node details. Apply translucent acrylic surfaces to egress Details and map-node cards with accessible fallbacks.
- Strengthen Windows CI test-count checks and Release dependency, shared-library, version and package-content verification.

### 3.5.11 (2026-11-24)

- Refined Windows 11 Mica and WinUI 3 surface layering across AI Hub, NetMap, WinGet, Dashboard, General, UDPtest, Localserver, and QuickAccess: replaced opaque risk/callout hex fills with translucent Mica-compatible semantic tints, toned down hero washes, enabled native rounded flyout chrome (`DWMWCP_ROUND`), and normalized micro-label typography without artificial letter-spacing or all-caps headers.
- Removed AI-generated meta-explanatory UI copy, workflow slogans, and redundant boundary footers across AI Hub (including the audit/optimization boundary footers, step banners, and the side-column policy scope lecture card), NetMap, Dashboard, General, and WinGet, while keeping English and Chinese resources in sync.

### 3.5.10 (2026-11-23)

- Fixed AI Hub's `AI deep analysis` button remaining unresponsive or disabled after scans and history restores by preserving the latest scanned raw event log snapshot on `AuditResult` and re-enabling on-demand deep analysis whenever scan events are available.
- Merged AI Hub's Audit activity telemetry into the System overview panel and refined AI Hub's severity cards, action layout, and Mica visual hierarchy across light and dark themes.
- Upgraded NetMap and WinGet with unified Fluent 2 / Mica surfaces, three-theme semantic palettes (Light, Dark, and High Contrast), GPU-composited micro-animations (`KitMotionHelper`), dual-channel Direct/Proxy map styling with graticule and live route flow, and polished WinGet workspace cards, detail panes, and dialogs.

### 3.5.9 (2026-11-23)

- Apply the latest saved WinGet notification preference when an update query finishes, including changes made while the query is running. Record whether notifications were submitted, disabled, unchanged, or failed so missing notifications can be diagnosed.

### 3.5.8 (2026-11-23)

- Split AI Hub's running task details into batch totals, the latest batch activity, and meaningful queue time. Keep elapsed time in the header and hide sub-second queue durations and repeated local-ready text.
- Explain the completed audit with local-rule, AI-finding and merged-result counts, preserving complete failure diagnostics while removing repeated success text.

### 3.5.7 (2026-11-23)

- Fixed AI Hub announcing a completed audit while AI analysis was still pending. Local results remain available with an in-progress notice; completion, partial results, failures and cancellation now replace that notice and stop the task clock at the terminal state.
- Show audit and optimization task details directly in the running-task card, with wrapping and selectable text. Record interrupted AI analysis as cancelled instead of a model failure.

### 3.5.6 (2026-11-23)

- Show AI Hub's local scan findings before AI analysis finishes, then update the report as validated workers complete. Keep local findings and explicit incomplete status when AI is cancelled or times out.
- Added bounded, host-managed analysis workers for both Codex and Pi, with configurable service and per-task concurrency, fair sharing of available slots, and correlated run/worker/attempt diagnostics. NetMap AI Check keeps a single worker. Native autonomous delegation is not enabled.
- Apply reduced concurrency budgets to subsequent worker admissions without cancelling active attempts; stop publishing worker payloads after cancellation and preserve terminal worker metadata for incomplete runs.
- Fixed successful native responses being reclassified as route timeouts solely because request-directory cleanup crossed the deadline. Cleanup failures still prevent fallback, and caller cancellation takes precedence.

### 3.5.5 (2026-11-21)

- Unified the Windows 11 Mica and WinUI 3 Fluent Design language across the Settings shell, Quick Access flyout, Dashboard, General settings, Search Results, and all seven plugins (Awake, Light Switch, Localserver, UDPtest, NetMap, AI Hub, and WinGet).
- Placed every plugin's enable switch inside a consistent top `SettingsCard` with its module icon and GPO indicator, and aligned Dashboard's `System overview` card with the Windows 11 `Device specifications` layout (tabular numerals, single-line Windows build/UBR, and rounded CPU base clock).
- Upgraded WinGet and AI Hub workspaces with non-modal `SplitView` detail panes, declarative XAML dialogs, `SettingsExpander` configuration, and responsive spacing across desktop and compact viewports.

### 3.5.4 (2026-11-20)

- Improved AI Hub on narrow windows with a compact readiness header, a pinned running-task status, and full task details on demand. Refined the findings workspace and responsive detail pane.
- Kept Portable update transaction files out of settings backups, including when restoring legacy archives. Made log cleanup retain the current and previous version plus recent logs, while preserving unknown folders and non-log data.
- Added regression coverage for update-cache backup isolation, log retention, and AI Hub layouts and task status.

### 3.5.3 (2026-11-19)

- Added in-app Portable updates: check GitHub Releases, download with progress and cancellation, verify SHA-256 and package contents, then restart Kit to install. A standalone updater backs up replaced files, rolls back failures, and preserves settings and user-added files. Release packages now include a managed-file manifest.
- Separated AI Hub Overview and Findings into focused views, with category/risk navigation, complete filtered results, responsive details, and restored focus when returning to Overview. Fixed AI Hub scan and NetMap AI waiting timers.
- Added AI Hub weekly audit summaries, system issue aggregation, inventory change summaries, and more reliable audit history and AI task scheduling.
- Improved WinGet history filtering and details, queue state, installer diagnostics, and safe service operation handling.
- Added Portable updater regression coverage and expanded existing AI Hub, WinGet, and Settings checks in Windows CI.

### 3.5.2 (2026-11-17)

- Disabled synthetic solution-dependency project references (`AddSyntheticProjectReferencesForSolutionDependencies=false`) in [Directory.Build.props](Directory.Build.props) and made `IncrementalClean` a no-op for shared runtime output builds in [Kit.vcxproj](src/runner/Kit.vcxproj) and [src/modules/Directory.Build.targets](src/modules/Directory.Build.targets), matching [src/settings-ui/Directory.Build.targets](src/settings-ui/Directory.Build.targets). This prevents Visual Studio IDE builds from deleting `.NET` worker executables, runtime configurations and assets (`Kit.WingetService.exe`, `Kit.AIHubWorker.exe`, `Kit.NetMapService.exe`, `Kit.Awake.exe`, etc.) previously recorded in `Kit.vcxproj.FileListAbsolute.txt` by CLI `MSBuild Kit.slnx` builds, and stops CLI builds from copying duplicate WinUI binaries into the output root.
- Fixed GitHub Actions Windows CI checkout compatibility and expanded workflow validation in [.github/workflows/windows-ci.yml](.github/workflows/windows-ci.yml) and [BuildCompatibility.cs](src/settings-ui/Settings.UI.UnitTests/ViewModelTests/BuildCompatibility.cs): added fallback checks when gitignored reference sources are absent, upgraded workflow actions to Node 24 (`checkout@v7`, `setup-msbuild@v3`, `setup-dotnet@v6`, `cache@v6`, `upload-artifact@v7`), enforced runtime artifact/icon checks, and added module unit test gates (`Winget`, `NetMap`, `UDPtest`, `Awake`, `LightSwitch`, `Localserver`, `AiHub`).
- Fixed NetMap replacing a corrupted MMDB database on Windows: lookup and update validation now use memory-backed readers so an invalid database can be replaced immediately, covered by [DataUpdateTests.cs](src/modules/NetMap/NetMap.UnitTests/DataUpdateTests.cs) and the Windows CI NetMap minimum (117).
- Added an automated GitHub Release pipeline ([.github/workflows/release.yml](.github/workflows/release.yml)): pushing a version tag with or without the `v` prefix builds x64 Release only after Windows CI passed for the same commit, stages the runtime with [Stage-Release.ps1](tools/build/Stage-Release.ps1), packages `kit_<version>_Portable.zip` and its SHA-256 checksum with [New-ReleasePackage.ps1](tools/build/New-ReleasePackage.ps1), and publishes the GitHub Release using the matching changelog section as release notes. `workflow_dispatch` retries publishing or marks a pre-release.
- Aligned source and sparse-package identity versions at `3.5.2` / `3.5.2.0`.

### 3.5.1 local follow-up (2026-11-17)

- Preserve UDP Test TCP/UDP row containers, selection, editor drafts and scroll position on cached navigation; remove repeated entry transitions and unchanged activation notifications.
- Reserve capacity for other AI tasks when a bulk analysis runs, and requeue fallback attempts after native process cleanup. Use effort-based audit batches (15 records for max/xhigh), with visible queued/active/failed counts, native retry progress and elapsed time in AI Hub and NetMap.
- This follow-up is a Debug working-tree build. The earlier Release delivery below predates these fixes; remote provider timeouts/disconnects still require live retesting. See review-manual-feedback-351.md for evidence and validation.

### 3.5.1 (2026-11-16)

- Preserve Localserver rows, selection, expanded editors and scroll position when returning to the cached page. Present General settings after the initial AI service configuration is ready, with a retry action for read failures.
- Enable and settle General settings controls while hidden, then reveal them after matching render layouts to prevent a remaining first-presentation size change in Release.
- Keep NetMap AI analysis beside the Proxy IP without adding a row; full IP, route label, summary and details remain accessible in Details. Add a WinGet history action to clear entries completed more than seven days ago while retaining current queue state.

- Followed the local PowerToys stable v0.102.3101 source from the previous v0.102.3001.0 baseline: framework dependencies, configurable Light Switch hotkey and CLI interop/tests, while retaining Kit's seven modules, identity, check-only updates and disabled telemetry.
- Hardened Runner IPC, partial settings updates, module startup/shutdown and crash recovery; fixed Awake tray thread ownership and Quick Access state/lifecycle handling.
- Fixed AI settings routing, backup preservation and cross-account restore, storage races, UDP line creation, empty search, Localserver process ownership and NetMap asynchronous disposal.
- Fixed the AI Hub blank-page path caused by an invalid saved tab or a transient unselected control: the valid tab now drives selection and content together. WinGet filters default to collapsed and can be expanded while preserving filters and responsive layout.
- Reviewed the external audit against actual callers; see plan.md and review-*.md for confirmed defects, corrected claims and remaining architectural limits. Initial stable-sync validation included 1,937 passing unit tests (one environment skip), native IPC/lifecycle/ABI, shared AiHub Native AOT, LightSwitch worker and WinUI module/NetMap checks. The UI follow-up passed 311 Settings tests, ten independent cold-start scenarios, the full module-page check and bilingual WinGet layout checks. Final versioned build evidence and limits are in review-validation.md; these are Debug checks, separate from historical 3.5.0 Release results.

- Release delivery: x64 build passed with 30 warnings and no errors; 1,942 unit tests passed with one environment-dependent directory-link test skipped. Final Settings tests and ten staged UI scenarios passed; the 1,060-file runtime passed version, dependency, resource and SHA-256 verification. See review-validation.md for intermediate failures and remaining limits.

### 3.5.0

- Refined AI Hub with a Fluent overview, semantic status colors, clearer task progress and readable finding details in light and dark themes. Unified plugin headers and restored the Awake and Light Switch logos.
- Updated the shell navigation with Windows Settings-style rows and colored module icons. The navigation pane now remembers the user's expanded or collapsed preference across Settings and Kit restarts while retaining responsive behavior in narrow windows.
- Fixed the Runner exit triggered by clicking a WinGet notification while Settings was already open: existing-window activation now releases its IPC and lifecycle locks before calling Win32 window APIs.
- Improved native AI fallback for endpoint authentication and missing-model failures. Main/Fallback profiles now use Windows per-user encryption, and bounded diagnostic retention preserves failure-to-fallback correlation without storing prompts, keys or endpoints.
- Hardened worker startup, module commands and settings backup/restore; aligned shared framework dependencies with the checked-in build setup and documented the PowerToys reference-source differences.
- Aligned source and sparse-package identity at 3.5.0.
- Validation: x64 Release build, 1,109 passing unit tests with one environment-dependent directory-link test skipped, bilingual UI regressions, module-page smoke and three-process navigation preference restoration passed. The staged runtime passed version, dependency, resource and SHA-256 checks.

### 3.4.6

- Fixed AI service API mode and reasoning effort appearing blank after restart or first expanding Main/Fallback. Editable values now synchronize with the native ComboBox's visible presenter after template creation, including custom identifiers outside the suggestions, without replacing the saved value with intermediate empty text.
- Added real WinUI checks for initial unfocused display, custom identifiers, suggestion selection, save/reload, discard and cached navigation. Source and sparse-package versions are aligned at 3.4.6.
- Fixed Task policies on first visit: the lazy panel becomes visible after creation, multiline text is synchronized after the editor initializes, and local policy loading completes even while another AI service operation is busy. Concurrent callers share the same load without overwriting unsaved drafts.
- Removed the self-test policy editor from AI Hub. Task policies now contains Security audit and Optimization; native connection diagnostics remain available.
- Validation: x64 Release build, 275 Settings unit tests, bilingual AI Hub UI regressions and the module-page smoke passed. Test configuration, credentials and policy files were restored and verified.

### 3.4.5

- Kept model execution on native Codex/Pi CLI while removing Kit's hardcoded API-mode and reasoning-effort capability lists. Main and Fallback now expose independent context-window settings, each defaulting to 256,000 tokens; native kernels and endpoints still decide which values they support.
- Added current-process AI task/route statistics, reported token usage with unknown-usage coverage, and bounded safe diagnostic history that respects the logging level. Retry, HTTP status, timeout, cancellation and partial results are visible without recording prompts, model output, keys or endpoint URLs; native retries finish before eligible fallback handling.
- Added a read-only Optimization space inventory with sizes, file ages, largest-file details, filtering and coverage notes. Browser, shader, package-manager, application and crash-report locations are observed separately from cleanup candidates; protected core paths and the cleanup allowlist remain enforced.
- Refined WinGet's Mica surfaces, semantic status colors and icons, version emphasis, responsive workspace summaries, details cards and bounded operation output.
- Fixed Full Scan's oversized blank workflow card when long AI errors consumed the status column. Errors now wrap in a bounded, selectable scroll region; authentication failures identify the failed route when known and provide configuration checks while retaining local findings.
- Fixed a configuration-cache race that could retain an old model and credentials under newer file stamps. Slow reads, stamp capture and cache publication now share the storage lock; the specific cause of a provider authentication rejection remains a separate diagnosis.
- Validation: x64 Release build and bilingual WinUI regressions passed, including light/dark, wide/narrow and long-error layouts. AI core tests passed 474 cases with one directory-link test skipped by the environment; subsequent manual testing reported no major issues.
- Centered WinGet in the shared 1000-DIP plugin layout with balanced side margins; Check daily and Windows notifications now stay vertically stacked.
- NetMap AI checks now explain cancellations caused by route changes, reject late results from an old route, and distinguish timeout, endpoint and output-validation failures with sanitized diagnostics.
- Increased NetMap's per-route analysis budget to 300 seconds and total budget to 600 seconds while preserving immediate caller cancellation.

### 3.4.4

- Fixed slow first-time Discover searches by returning lightweight catalog matches before resolving package versions and installer metadata. Unresolved versions and installed state are explicit; details and batch preparation resolve and validate the selected identities before confirmation.
- Improved discovery and package details feedback, retaining results and selection while work is in progress. Added bounded search waiting and operation diagnostics without changing native WinGet installation and UAC behavior.
- Reworked the expanded WinGet preferences with aligned setting cards, responsive spacing and bounded scrolling; replaced the Details question mark with a document icon. Restored left-to-right growth of UDP Test status history while retaining its cached renderer.
- Set the AI service context window explicitly to 256,000 tokens for both Codex and Pi kernels.

### 3.4.3

- Fixed WinGet result-list flicker by publishing only changed UI values, retaining package/queue rows and applying list templates only when the view changes.
- Ordered workspaces as Updates, Installed and Discover. Each workspace remembers its own filters, sources, sorting and view; repeated searches retain the previous results until a replacement succeeds.
- Kept operation summaries and results visible after completion, exposed history directly, and added bounded native installer output with terminal control-sequence filtering and throttled updates.

### 3.4.2

- Rebuilt WinGet as Software Updates, Discover Packages and Installed Packages workspaces with source filters, checkbox selection, sorting, detailed/compact/grid views, command bars and dialogs.
- Fixed the actual-window content offset and right clipping by constraining the workspace to its viewport; full-shell regression tests cover narrow and wide windows, long metadata, enabled and busy states.
- Added explicit confirmed batch install/update/uninstall with a bounded serial service queue, native WinGet options/UAC, persistent operation history, cancellation of pending items and restart recovery without replay.
- Added persistent ignored updates, CSV export and standard WinGet selected-package bundle export. Unknown installed versions require opt-in and are excluded from default notifications.

### 3.4.1

- Reworked WinGet around Updates and Install software, with explicit catalog search, local filtering, version columns and a responsive details panel in the WinUI 3 + Mica shell.
- Run explicit installs and upgrades through native WinGet with normal installer/UAC prompts, exact package identity/version and package-agreement confirmation. Preserve running-installer state through cancellation and recheck interrupted installations before retrying.
- Regenerated the complete Winget Assets set from the supplied artwork, including multi-resolution icons embedded in the service executable and native module.
- Moved AI Hub's module switch above its tabs, aligned page content with other plugins, and stretched optimization groups and headers to the available width.

### 3.4.0

- Refined AI Hub with fixed task navigation, independent scroll positions, searchable and selectable optimization candidates, and one confirmation preview for every execution entry point.
- Added cancellable optimization execution and bounded local action history (20 runs, up to 500 item details each), plus report copying. Selection changes preserve expanded groups; development-cache Git checks are batched.
- Updated the global and three task policies with exact-default migration, corrected the self-test output contract, and added independent policy drafts that can be saved while AI is disabled. Fixed audit snapshot/report races and incremental scan watermarks.
- Added the WinGet module, disabled by default, with a cached WinUI 3 + Mica settings page and matching module/service artwork.
- Added local WinGet detection, manual and daily update checks, version comparison, publisher release notes and Windows update notifications. This version supports the official winget community source.
- Added explicit verified downloads under `%TEMP%\Kit\Winget` and conservative user-scope installation. Updates that require elevation or lack reliable installer metadata provide a manual command. Package agreements require explicit confirmation; no updates install automatically.
- Added an independent Runner-owned service, persisted scheduling and results, cancellable operations, notification deduplication and bounded owned-cache cleanup.
- Fixed the shared service-pipe UTF-8 preamble handshake deadlock discovered by real WinGet service testing. Staged executables now retain normal-user integrity instead of inheriting a Low directory label.

### 3.3.5

- **Stability Hardening, Awake Tray Resilience, FirstChance Exception Reductions & AIHub Batch Concurrency**:
  - **Awake Tray Icon Structure & Unicode Alignment**: In `src/modules/awake/Awake/Core/Models/NOTIFYICONDATA.cs`, fully expanded the truncated `NotifyIconData` struct with standard Win32 notify icon fields (`dwState`, `szInfo`, `szInfoTitle`, `guidItem`, etc.) and decorated with `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]`. Corrected struct size from non-standard 168 bytes to Windows 11 Explorer standard 976 bytes, resolving `0x80004005` (`E_FAIL`) errors on `Shell_NotifyIcon`.
  - **Awake Win32 P/Invoke Unicode Specifier**: In `src/modules/awake/Awake/Core/Native/Bridge.cs`, added `CharSet = CharSet.Unicode` to `Shell_NotifyIcon` to match Unicode HWND window creation and Explorer expectations.
  - **Pre-emptive Zombie Icon Cleanup & Startup Unblock**: In `src/modules/awake/Awake/Core/TrayHelper.cs`, issued `Shell_NotifyIcon(NIM_DELETE)` prior to `NIM_ADD` to clean up stale tray handles left by forcefully terminated instances; lowered max retries to 5 and base delay to 150ms, eliminating the 15.5-second UI thread startup freeze.
  - **Named Exit Event Signal Clearing**: In `src/modules/awake/Awake/Program.cs` and `src/modules/awake/AwakeModuleInterface/dllmain.cpp`, added explicit `ResetEvent` / `_exitEventHandle.Reset()` prior to attaching exit wait callbacks, preventing stale signals from earlier disable runs from killing new Awake instances on boot and bouncing the toggle switch.
  - **Logging Flush Guarantee**: In `src/common/ManagedCommon/Logger.cs`, set `AutoFlush = true` on `StreamWriter`, ensuring diagnostic logs are flushed to disk immediately across all exit paths.
  - **AIHub Batch Optimization**: Lowered `AnalysisBatchSize` from 100 to 50 in `AiHubAuditAnalysisService.cs`, enabling balanced multi-batch concurrency across native worker processes and reducing large audit scan waiting times by ~40-50%.
  - **EventLog Missing Channel Check**: In `EventLogService.cs`, pre-validated channel availability via `EventLogSession.GlobalSession.GetLogNames()` before attempting queries, eliminating `EventLogNotFoundException` first-chance exceptions on non-existent Windows event log channels (such as missing `ForwardedEvents`).
  - **Process Existence Guard**: Guarded `Process.GetProcessById` lookups in `PortInspector.cs` and `ProcessResourceInspector.cs` with lightweight Win32 `OpenProcess` alive checks, preventing `ArgumentException` when child processes terminate during inspection walks.
  - **ObjectDisposedException Mitigations**: Cleaned up lifecycle token cancellations and disposals across `UDPtestViewModel.cs`, `NetMapViewModel.cs`, and `DashboardViewModel.Overview.cs` with proper try-catch guards.
  - **Localserver Health Probe Resilience**: Added `IOException` coverage in `HealthProbe.cs` to gracefully absorb low-level socket resets during server startup and polling.
  - **Version Bump**: Bumped version to 3.3.5 across `src/Version.props`, `src/PackageIdentity/AppxManifest.xml`, READMEs, and changelog.

### 3.3.4

- **Codex 0.166.0 Upgrade & Core Stability**:
  - **Codex Native Kernel Support**: Integrated Codex 0.166.0 runtime kernel and archive verification.
  - **Runner & Settings Lifecycle Synchronization**: Ensured explicit termination of Settings processes on window close and tray exit.

### 3.3.3

- **System Tray, Codex Model Schema, and NetMap Diagnostic Resilience**:
  - **System Tray Icon Lifecycle & Portable Directory Fallback**: Implemented `add_tray_icon_with_retry` in `src/runner/tray_icon.cpp` that executes pre-emptive `Shell_NotifyIcon(NIM_DELETE)` prior to `NIM_ADD`, automatically clearing zombie tray icon handles left behind by forcefully terminated processes; added exponential backoff retries and Win32 error diagnostics. In `src/common/ManagedCommon/PowerToysPathResolver.cs`, added portable executable directory fallback (`GetPathFromCurrentProcess(kitOnly: true)`) in Release mode when registry installation keys are missing in uninstalled/compact distributions.
  - **Codex CLI Model Schema Cloning**: In `src/common/AiHub/Engine/RouteDispatcher.cs` (`ConfigureCodexCatalogAsync`), replaced bare synthetic model objects with deep clones of bundled Codex models as schema templates. Preserves strict required schema fields (`support_verbosity`, `default_verbosity`, `truncation_policy`) demanded by Codex CLI v0.164.0, preventing configuration rejection and eliminating the generic `"The kernel could not complete this request."` test connection failure.
  - **NetMap ICMP Status Code Coverage & Latency Fallback**: In `src/modules/NetMap/NetMapLib/RouteProbe.cs`, expanded valid ICMP transit reply codes to include `IPStatus.TimeExceeded` (11041) and `IPStatus.TtlReassemblyTimeExceeded` (11014), capturing intermediate routers that return non-standard TTL expiry. In `src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs`, updated target health and latency fallback so that if target or transit hops filter ICMP on WAN routes while the proxy connection is active, health status remains `ProbeHealth.Good` (or `Warning` when 24 hops expire) and displays informative proxy reachability rather than flipping to `Target ICMP RTT · N/A`.
  - **Version Bump**: Bumped version to 3.3.3 across `src/Version.props`, `src/PackageIdentity/AppxManifest.xml`, READMEs, and changelog.

### 3.3.2

- **Quick Access & Dashboard Cold-Boot Concurrency Hardening**:
  - **Cold-Start State Transition Protection (Dual-Line Scheme B+A)**: Fixed a visual state bouncing issue in `QuickAccess.UI` where rapidly toggling modules (such as UDPtest) during cold boot temporarily flipped the switch to gray before turning bright.
  - **In-Memory Optimistic State Commit**: In `AllAppsViewModel.cs`, aligned with `DashboardViewModel` by immediately committing module state updates to `_generalSettings` in memory, eliminating configuration state divergence while background workers initialize.
  - **Cold-Boot Transition Guard**: Added a 2.0-second transient transition guard (`_pendingTransitions`) across both `AllAppsViewModel` and `DashboardViewModel`. Prevents asynchronous `FileSystemWatcher` / `SettingsChanged` notifications from prematurely overwriting user-intended toggle states during initial DLL lazy loading and CLR worker process creation. Early release occurs once disk settings match the target state.
  - **Version Bump**: Bumped version to 3.3.2 across `src/Version.props`, `src/PackageIdentity/AppxManifest.xml`, READMEs, and changelog.

### 3.3.1

- **Bug Fixes & Diagnostic Hardening**:
  - **System Tray & Window Restore**: Fixed notification icon visibility in `src/runner/tray_icon.cpp` by replacing unsupported `NIF_STATE` / `NIS_HIDDEN` flags with standard `NIM_ADD` and `NIM_DELETE` life-cycle management, resolving missing tray icon when minimized. Repaired `bring_settings_to_front` in `src/runner/settings_window.cpp` to match windows by PID and `WS_CAPTION` style across all language titles, ensuring reliable window restore from tray and duplicate launches.
  - **AI Hub Codex Diagnostics & Key Resolution**: Added synthesis of custom model definitions into Codex `models.json` in `RouteDispatcher.ConfigureCodexCatalogAsync`, preventing unknown-model rejection. Expanded `ConfigurationFailures` classification to capture HTTP 401, `API_KEY_REQUIRED`, `unauthorized`, and `forbidden` errors, eliminating the generic `"The kernel could not complete this request."` fallback. In `AiHubViewModel.TestTarget`, ensured the persisted API key from `_settingsStore` is attached when testing connection if not entered directly in UI.
  - **NetMap MTR Route Probing Stability**: Hardened ICMP probing in `src/modules/NetMap/NetMapLib/RouteProbe.cs` by using individual `Ping` instances per probe, eliminating `dontFragment` packet drops on VPN/TUN adapters, and increasing probe timeout from 400ms to 1500ms for WAN and high-latency hops. Corrected `NetMapHopRow` so previously discovered router IPs are retained on intermittent packet drops rather than displaying `N/A`.
  - **Version Bump**: Bumped version to 3.3.1 across `src/Version.props`, `src/PackageIdentity/AppxManifest.xml`, READMEs, and changelog.

### 3.3.0

- **WinUI 3 Settings UX Modernization**:
  - **Shared Fluent Surface System**: Added reusable card, hero-surface and hero-panel styles plus named surface tokens in `Styles/Surface.xaml` (`KitCardSurfaceStyle`, `KitHeroSurfaceStyle`, `KitHeroPanelStyle`, `KitIconBadgeStyle`, `KitMetricTileValueStyle`, `KitFilterPillToggleStyle`) and converged Home, General and all six module pages onto them, so every card renders from one style source; NetMap was the last page still holding an inline hero surface.
  - **Layered Typography and Semantic Tokens**: Introduced the layered type scale and monospace telemetry styling, replaced ad-hoc inline colours with semantic brushes, and completed the light / dark / high-contrast brush dictionaries so all three themes resolve from the same named tokens.
  - **Responsive Layouts**: Gave the AIHub and NetMap pages window-width visual states (`ui:ControlSizeTrigger` at 640 / 760 / 960) so heroes, command bars and metric grids reflow at narrow widths instead of clipping.
  - **Accessibility**: Every interactive control across the shell and the module pages now carries a stable `AutomationId`, screen-reader names, live regions for streaming status and keyboard-reachable card headers.
  - **Localization Completion**: Removed the remaining hard-coded UI strings from Awake, LightSwitch, Localserver, UDPtest, AIHub and NetMap plus the quick-access flyout; `en-US` / `zh-CN` resource parity is now a unit-test invariant.
  - **Typed Status Colouring**: Replaced the string-key style converters with typed mappings shared by NetMap and Dashboard (`NetMapHealthStylesStore`, `KitEgressStatusStyles`).
  - **Version Identity**: Source version and sparse-package identity bumped to 3.3.0 (`src/Version.props` synced with `src/PackageIdentity/AppxManifest.xml`).

### 3.2.0

- **PowerToys Upstream Alignment & Architecture Hardening**:
  - **CRT Teardown Deadlock Elimination**: Added RAII-based `wil::scope_exit shutdown_modules` guard in `src/runner/main.cpp` before entering CRT exit locks. Cancels pending settings window startups, stops keyboard hooks, cleans up all module shortcuts via `ClearModuleHotkeys` and `UnregisterHotkeysForModule`, and flushes active modules safely before CRT static locks can deadlock worker threads.
  - **Centralized Hotkey Unregistration Hardening**: Modernized `UnregisterHotkeysForModule` in `src/runner/centralized_hotkeys.cpp` to use `std::erase_if` across action maps, eliminating leaked duplicate shortcuts. Guarded `UnregisterHotKey` calls with `IsWindow(runnerWindow)` to prevent invalid window handle Win32 exceptions during desktop shutdown or process exit.
  - **Named Pipe IPC & Handle RAII Modernization**: Upgraded `TwoWayPipeMessageIPC` in `src/common/interop/two_way_pipe_message_ipc.h` and `.cpp` to manage `impl` via `std::unique_ptr` and wrapped `write_complete_event` inside `wil::unique_handle`, eliminating manual `CloseHandle` tracking and handle leaks during concurrent pipe disconnection.
  - **UI Thread Dispatch Memory Leak Protection**: Upgraded cross-thread messaging in `src/runner/tray_icon.cpp` (`dispatch_run_on_main_ui_thread` and window proc) to manage payload objects with `std::make_unique` and `std::unique_ptr`, guaranteeing that messages are freed even if `PostMessage` fails or the tray window is torn down.
  - **Process, Thread, and Security Descriptor RAII**: Hardened thread handle lifetimes in `src/runner/quick_access_host.cpp` via `const wil::unique_handle quick_access_thread`, and upgraded token handles and SID strings in `src/runner/auto_start_helper.cpp` to `wil::unique_handle` and `wil::unique_hlocal_string`.
  - **Slimmed Release Packaging & Binary Validation**: Packaged the 3.2.0 Release build into a 568.8 MB slimmed distribution via `Stage-Release.ps1` (1,030 files, 0 PDBs, achieving a ~410 MB / 41.9% size reduction compared to Debug). Verified SHA-256 integrity, runtime dependency maps (Awake, Settings, QuickAccess), and sparse package identity manifests.

### 3.1.3

- **Localserver CPU Trend & Real Wave Sparkline Visualization**:
  - **Restored Historical CPU Trend Sparkline**: Fixed an issue where the Localserver Environment card only rendered an instantaneous progress bar for CPU usage without the historical wave curve. Re-integrated the 60-sample historical Bezier curve and smooth gradient fill (`StatusCurveGeometry` and `StatusCurveFillGeometry`) in `LocalserverPage.xaml`, directly binding `SizeChanged` to the sparkline canvas so the 60-second telemetry trend animates accurately in real time.
  - **Process Tree Telemetry & Child Payload Identity**: Upgraded `ProcessResourceInspector` to capture `ProcessTreeMember` records (process name, processor time, and working set). Enhanced `LineRowViewModel.PidText` and `PidTooltip` to identify payload executables spawned by script launchers (e.g. Hongguo launching `cmd.exe` ➔ `%TEMP%\juku.exe`). Displays `launcherPid ➔ childPid` with detailed per-process memory tooltips, providing full transparency that child processes are monitored.
- **PowerToys Alignment & System Process Port Inspection Hardening**:
  - **Aligned with Upstream PowerToys Process Inspection**: In accordance with PowerToys upstream architecture (`WindowProcess.cs` and `FileLocksmithLib`), prevented `PortInspector` from triggering system-level access violations when querying kernel/system listeners.
  - **Decoupled Raw Listener Enumeration from Process Description**: Refactored `PortInspector` to extract lightweight `(Port, ProcessId)` tuples in memory, resolving process identity only for the specific target port being inspected rather than eagerly describing 50~100+ machine-wide listeners.
  - **Zero-Exception Guard for System PIDs**: Guarded PIDs `<= 4` to immediately return `System` or `(idle)` without invoking .NET `Process.GetProcessById`, completely eliminating over 4,500 recurring first-chance `Win32Exception (0x80004005 Access Denied)` observations in `crash.log`.
- **Package Size Optimization & Upstream Runtime Deduplication**:
  - **Shared CoreCLR/BCL Runtime Layout**: Aligned the 4 custom worker/service projects (`Kit.LocalserverWorker`, `Kit.AIHubWorker`, `Kit.NetMapService`, and `Kit.UDPtestService`) with upstream PowerToys patterns (`Awake.csproj` and `LightSwitch.Cli.csproj`). Redirected their build output to the root output folder `$(RepoRoot)$(Platform)\$(Configuration)\` and imported `Common.SelfContained.props`, allowing them to share the root .NET runtime files rather than generating 4 redundant runtime directories. This deduplicated over 500 MB of duplicate .NET 10 CoreCLR/BCL assemblies.
  - **Bidirectional Launcher & Packaging Resilience**: Updated `KitWorkerProcessManager.h`, `AIHubModuleInterface`, and `LocalserverModuleInterface` to resolve flat executables directly in the root directory while retaining fallback to legacy subfolders. Updated `Stage-Release.ps1` and `Stage-Debug.ps1` to package and validate all worker binaries seamlessly.

### 3.1.2

- **Core Framework Alignment & Cold-Boot Lazy Loading**:
  - **Cold-Boot Module Deferral**: Added startup check in `runner/main.cpp` against `startupGeneralSettings`; disabled modules (e.g. Awake, Localserver, UDPtest) skip `LoadLibraryExW` during boot, eliminating cold disk I/O and shaving startup latency. Modules are dynamically loaded on-demand when enabled via `apply_module_status_update()` or `apply_general_settings()`.
  - **Hotkey Registration Deferral**: Moved hotkey hook attachment from `KitModule` construction to `enable()`, unhooking keyboard listeners upon `disable()`. This guarantees inactive modules do not occupy low-level keyboard hooks or virtual tables.
  - **GPO Policy Stub Cleanup**: Fully removed residual GPO checks from Runner's `apply_module_status_update()`. Modernized `ModuleGpoHelper.cs` to return `GpoRuleConfigured.NotConfigured` directly, eliminating redundant cross-language COM/WinRT interop calls on UI boot.
  - **ActionRunner Unified Rebranding**: Renamed `PowerToys.ActionRunner` to `Kit.ActionRunner.exe` in `actionRunner.vcxproj`, updating `elevation.h` failsafe execution with legacy fallback and streamlining packaging pipelines.
  - **Brand Asset Harmonization**: Updated `GeneralSettings` Fluent icon mapping in `ModuleHelper.cs` to Kit's native icon (`Assets/Settings/Icons/Kit.png`), cleaning upstream PowerToys icon artifacts.
- **Third-Party Plugins Standardization & Performance Hardening**:
  - **AIHub Non-Blocking Launch & Signal-Driven Updates**:
    - Dispatched `start_worker_if_needed()` asynchronously inside `AIHubModule::enable()`, removing the 2-second main message loop block during startup.
    - Replaced the 5-second polling disk loop in `Kit.AIHubWorker` with event-driven `WaitHandle.WaitAny` on named events `AIHUB_EXIT_EVENT` and `AIHUB_REFRESH_SETTINGS_EVENT`, eliminating redundant disk reads while idling and achieving instant configuration updates.
  - **Localserver Instant Shutdown Signaling**:
    - Introduced active listening for `LOCALSERVER_EXIT_EVENT` in `Kit.LocalserverWorker` (`Program.cs`), enabling sub-millisecond response to module disable requests and eliminating 5~8 second shutdown freezes.
  - **LightSwitch.Cli & Shared Process Management Consolidation**:
    - Removed duplicate `PipeServerIdentity.cs` from `LightSwitch.Cli`, standardizing on `ManagedCommon.PipeServerIdentity`.
    - Introduced `KitWorkerProcessManager.h` native process supervisor abstraction, eliminating ~160 lines of repetitive worker lifecycle management in `UDPtestModuleInterface` and `NetMapModuleInterface`.
- **Engineering Watchdog & Release Automation**:
  - Added build dependency for `LightSwitch.Cli` to `Kit.slnx`.
  - Expanded `BuildCompatibility.cs` watchdogs across all 6 active modules (`Awake`, `LightSwitch`, `Localserver`, `UDPtest`, `NetMap`, `AIHub`) and updated asset assertions for `Kit.png`.
  - Enhanced `Stage-Release.ps1` with strict validation for all core binaries and worker executables.

### 3.1.1

- **Settings Backup & Restore Hardening & Resilient N=2 Retention**:
  - **Fixed `Invalid backup location` Resolution Bug**: Corrected directory path evaluation in `SettingsUtils.BackupSettings()` and `RestoreSettings()` by replacing `Path.GetDirectoryName(_settingsPath.GetSettingsPath(string.Empty, string.Empty))` with `Path.GetDirectoryName(GetSettingsFilePath())`, ensuring `appBasePath` resolves correctly to `%LOCALAPPDATA%\Kit` and eliminating false-positive path validation rejections.
  - **Human-Readable Backup Naming Rule**: Upgraded backup file naming convention from Windows 64-bit UTC FileTime integers (`settings_<filetime>.ptb`) to human-readable timestamp format `Kit_settings_yyyyMMdd_HHmmss.ptb`, while preserving dual regex compatibility for legacy snapshots.
  - **Resilient Fallback on Damaged Backups (N=2)**: Introduced automated fallback logic in `GetLatestSettingsFolder` that validates zip extraction and manifest integrity; if the newest backup is corrupted or truncated, it gracefully falls back to the secondary latest backup snapshot.
  - **Rolling Pruning (N=2)**: Replaced stale age-only cleanup with strict rolling retention of the newest 2 backups, automatically pruning older files to conserve disk space while guaranteeing instant fallback recovery.
  - **Settings Parity**: Added `kit_version` to `backup_restore_settings.json` ignore list to avoid version regression upon restore, and synchronized Sparse Package manifest version to 3.1.1.0.
- **Module Architecture Standardization & Headless Background Services**:
  - **Decoupled Module Lifecycle via `KitModuleServiceBase` & `KitServicePipe`**: Introduced managed hosting infrastructure in `ManagedCommon` to standardize headless background services with automatic parent process monitoring (`--pid`), safe named-pipe IPC commands, and graceful termination events.
  - **Dedicated Headless Services for UDPtest & NetMap**:
    - Created `Kit.UDPtestService.exe` (`UDPtestService.csproj`) and migrated socket thread pools, latency/jitter probes, and WFP driver integration out of the UI process, ensuring network diagnostics persist seamlessly after closing the Settings window.
    - Created `Kit.NetMapService.exe` (`NetMapService.csproj`) and migrated subnet ARP/ICMP scanning and topology polling into an independent background host.
    - Updated `UDPtestViewModel` and `NetMapViewModel` to inherit from `PageViewModelBase` and communicate with backend services via non-blocking IPC commands.
  - **Unified Native Module Interface Lifecycles**:
    - Standardized `dllmain.cpp` across `Localserver`, `UDPtest`, `NetMap`, `AIHub`, `Awake`, and `LightSwitch` with dedicated logging channels (`Kit.<Module>.log`), dual export symbols (`kit_create` with legacy `powertoy_create` fallback), and graceful event signaling (`ExitEvent` / `StopEvent`) to eliminate orphan process trees upon module disable or Runner shutdown.
  - **PowerToys Rebranding Cleanup**: Cleared legacy PowerToys branding strings and assembly identities across Awake and LightSwitch resources.
- **Win32 Standard DIB ICO Generation for Services**:
  - Replaced PNG-compressed ICO assets for `Kit.LocalserverWorker`, `Kit.UDPtestService`, `Kit.NetMapService`, and `Kit.AIHubWorker` with standard Win32 uncompressed 32bpp DIB ICO formats (matching `Awake.ico` with 128x128, 64x64, 48x48, 32x32, 24x24, 20x20, 16x16 frames, 40-byte `BITMAPINFOHEADER` and 1-bit monochrome AND mask), ensuring Windows Task Manager and Shell icon cache display native service icons reliably without falling back to generic placeholders.
- **Localserver Environment CPU Telemetry & Dynamic Trend Curve**:
  - Captured startup CPU delta in `LineRowViewModel.RefreshResourceSampleAsync` using process start timestamp so service initialization spikes are captured instead of discarded on the initial tick.
  - Added sub-tenth precision text display (`<0.1%`) and dynamic peak scaling (`Math.Max(5d, peak * 1.15d)`) in `UpdateChartGeometry` to ensure CPU curves and peak readings reflect active loads dynamically rather than remaining flat at 0%.
  - Isolated process processor time and working set queries with dedicated try-catch blocks in `ProcessResourceInspector` to protect telemetry against individual handle access errors.

### 3.1.0

- **WinUI 3 + Mica Alt Design System & Dashboard UI/UX Overhaul**:
  - **Mica Alt Window & Surface Hierarchy**: Upgraded `MainWindow` to `MicaKind.BaseAlt` backdrop with translucent layer tokens, unified `KitHeroSurfaceStyle`, `KitCardSurfaceStyle`, `KitIconBadgeStyle`, `KitStatusPillStyle`, and tabular monospace typography (`KitMonoFontFamily`) across `ShellPage`, `DashboardPage`, `GeneralPage`, `Card`, `ModuleList`, `SettingsGroup`, and `SettingsPageControl`.
  - **Quick Access 3-Column Equal-Width Grid**: Introduced `QuickAccessGridPanel` (`Columns="3" ColumnSpacing="12" RowSpacing="12"`) and `SyncVisibleItems()` in `QuickAccessViewModel` so `Items` only binds visible modules without hidden `0x0` `ContentPresenter` placeholders, aligning Row 1 and Row 2 tiles pixel-for-pixel with symmetric `16px` horizontal padding.
  - **System Overview Compact Density & GPU Thermal Dynamic Bar**: Tightened `DashboardDetailTemplate` vertical row spacing (`Margin="0,1" MinHeight="21"`) and section padding so hardware telemetry fits cleanly without vertical overflow; added `UsageProgressBar` support to GPU `Temperature` with thresholded thermal indicator colors (warm amber `<65°C`, orange `65–79°C`, critical red `>=80°C`).
- **Localserver Architecture Slimming & Environment Card Redesign**:
  - **Eliminated Duplicate Host Telemetry**: Removed the redundant `System` status card from `LocalserverPage.xaml` and deleted duplicate `GpuInspector.cs` and `SystemResourceInspector.cs` from `LocalserverLib`, centralizing host hardware telemetry on the Home Dashboard.
  - **Full-Width Environment Card & Unified Telemetry Bars**: Expanded the `Environment` card horizontally across the full page width using `KitCardSurfaceStyle`, `KitIconBadgeStyle`, `KitStatusPillStyle`, 4 metadata tag tiles (`PORT`, `PID`, `STATE`, `RUNTIMES`), monospace `COMMAND & ARGS` and `WORKING DIR` pills, and semantic icon+text `CHECKS` badges (`EnvironmentCheckChipModel`).
  - **Unified CPU & Memory Dynamic Bars**: Replaced the jittery `Path` CPU sparkline curve with unified `UsageProgressBar` smooth progress bars for per-service `CPU` and `Memory` alongside peak CPU and uptime readings.
- **Core Framework & Official Module Alignment**:
  - Synchronized `Runner` startup ordering (`start_enabled_kit_modules` before `run_message_loop`), `apply_general_settings` / `apply_module_status_update` live state snapshots, `FileWatcher` debounce/re-arming, `elevation.h`, `IdRecoveryHelper`, and `LightSwitch` service/module lifecycle with upstream PowerToys.
  - Updated `AiHub.UnitTests` and `Settings.UI.UnitTests` to cover all new UI/UX, layout, and architecture invariants.

### 3.0.1

- **Awake System.CommandLine 2.0.1 Alignment**:
  - Migrated `Kit.Awake` (`Program.cs`) command-line parameter parsing to the official `System.CommandLine 2.0.1` API.
  - Aligned option constructors, `Option.Validators.Add`, `parseResult.GetValue(...)` action bindings, and `parseResult.Invoke[Async]()` execution model with upstream PowerToys v0.102.
  - Unified `System.CommandLine` package dependency across the entire solution, eliminating assembly version fragmentation and compilation errors in VS Code and Visual Studio.
  - Retained Kit custom `--use-kit-config` alias and zero-telemetry policy.

### 3.0.0

- **Upstream PowerToys v0.102.2933.0 Core Framework Synchronization**:
  - **Interop Security Hardening**: Integrated `pipe_caller_auth` verifying process executable path and package identity of pipe clients; added `ClientOpenFlags` and safe pipe thread reaper in `two_way_pipe_message_ipc`.
  - **Runner Security & Session Resilience**: Added SDDL access control defense for the auto-start scheduled task; integrated stateless session termination handling (`handle_stateless_session_end_message`) in window and tray icon subsystems; upgraded centralized hotkeys with `MOD_NOREPEAT` and iterator-safe map lookups; added `SettingsWindowStartup` startup queueing with retry-enabled settings loader (`load_from_file_checked`).
  - **Preserved Kit Core Architecture**: Retained `%LOCALAPPDATA%\Kit` data storage, `KitKnownModules` whitelist, dual ABI `kit_create` fallback, and 1500ms force termination timeout.
- **Awake Module Upgrade**:
  - Synchronized `AwakeStateCalculator` state logic with upstream v0.102.
  - Zero-hotkey policy strictly enforced (keyboard shortcut registration and parsing removed).
  - Maintained 1500ms force termination timeout and zero telemetry footprint.
  - Updated `AwakeProperties` with thread-safe tray times accessors.
- **LightSwitch Module Upgrade & CLI Introduction**:
  - Modernized `ThemeHelper` with safe registry boundaries (25B–64KB NightLight buffer protection) and `LSTATUS` return codes.
  - Introduced `Kit.LightSwitch.Cli` utility with full command-line control (`status`, `light`, `dark`, `toggle`, `schedule enable/disable`) and structured JSON envelopes over secure named pipes (`Kit_LightSwitch_Cli_{sessionId}`).
  - Decoupled completely from deprecated `PowerDisplay.Models`.
  - Zero-hotkey policy strictly enforced.
  - Synchronized `LightSwitchService` with `KIT_LIGHTSWITCH_SERVICE_STOP` and `KIT_LIGHTSWITCH_MANUAL_OVERRIDE` IPC synchronization.
- **SettingsAPI & Architecture Optimization**:
  - Removed obsolete OOBE/SCOOBE and last_version_run disk read helpers to eliminate redundant disk I/O during startup.

### 2.6.1

- **NetMap proxy resilience and MTR route preservation**:
  - Fixed proxy state machine to tolerate transient egress probe failures (`failures < 3`): candidate egress IP, active MTR trace, and AI Check route classification results are now fully preserved during temporary network fluctuations.
  - Aligned node disconnection with NetMap's 3-consecutive-failure standard: only 3 consecutive probe failures (~15s) clear candidate IP, cancel MTR diagnostic, and increment snapshot generation.
  - Smooth recovery on the same proxy IP without restarting MTR or wiping AI Check badges; switching to a new proxy node immediately triggers new stabilization and fresh traceroute diagnostics.
  - Added `NetMapAiService.DeleteLatestMtrSnapshot()` to automatically purge stale MTR trace snapshots when generation genuinely increments (node change or 3-failure disconnection).
  - Added unit tests in `NetMap.UnitTests` (`TransientProxyFailurePreservesGenerationAndCandidateUntilThreeFailures`) and `Settings.UI.UnitTests` (`DeleteLatestMtrSnapshot_DeletesExistingSnapshotFile`), with 98/98 NetMap and 222/222 Settings.UI tests passing.
- **NetMap service check connection reuse**:
  - Claude and ChatGPT reuse one HTTP handler per egress generation instead of building a new one per request, so their latency is the real response-header time instead of a fresh TLS handshake; the handler is rebuilt when the egress changes or a connection-level failure occurs.
  - Gemini and Google keep a fresh handler per request so a redirect chain never carries cookies into the next round.
  - An unexpected fault now stays on its own row: previously an exception escaping `Task.WhenAll` ended the whole service loop until the egress changed and froze all four rows.
  - The response body buffer is rented from `ArrayPool` instead of allocated per request, and the service loop receives the egress generation so a pooled connection cannot survive a node change.
  - Added `ServiceClientReuseTests` covering reuse, generation invalidation, rebuild after a failed connection and generation forwarding; NetMap.UnitTests 102/102 and Settings.UI.UnitTests 222/222 pass.

### 2.6.0

- **NetMap AI route check on the shared AI Hub engine**:
  - NetMap now classifies the latest MTR result into a cross-border line type (such as CMI, CN2 or 163, covering China Mobile, Unicom and Telecom lines) and shows the line type with a one-line summary on the Proxy card, with route evidence in its details.
  - The check runs on the AI Hub unified entry as the lightweight `route-analysis` task: a single inline instruction replaces the deployed `Chains/route-analysis/AGENTS.md` policy file, while host and plugin security policies, input sanitization, output auditing, failover and cancellation are unchanged.
  - Added `AiTaskOptions.InlineInstructions` to the AI Hub contract: single-line tasks no longer need a deployed task policy file; an inline instruction takes precedence over a deployed file and shares the 64 KiB policy cap.
  - A disabled hub, missing endpoint, missing kernel or missing MTR data now report specific, actionable messages instead of a generic failure.
- **Documentation & localization**:
  - `PLUGIN_DEVELOPMENT.md` 14.3 documents the lightweight inline-instruction chain with the NetMap call as the example; the README NetMap diagram now shows the AI route check chain.
  - Fixed NetMap AI check output to dynamically follow UI language, added dual-language extractor and lineType/summary sanitizers to prevent Proxy card badge overflow, and verified 221/221 Settings.UI unit tests.
  - Corrected NetMap and LightSwitch Chinese strings.

### 2.3.13

- **Dashboard UI/UX & Dynamic Fluent Visuals (Mica + WinUI 3)**:
  - Enhanced `UsageProgressBar` with category-specific Fluent accent colors (Cyan for CPU, Purple for Memory, Emerald for Storage, Amber for GPU), smoothly adapting across Light and Dark themes while preserving pixel stability.
  - Upgraded `DashboardDetailTemplate` progress bars with 6px height, rounded corners (`CornerRadius="3"`), and translucent track backgrounds blending seamlessly into Mica backdrops.
  - Redesigned `SystemOverviewCard` section headers with rounded squircle badge containers (`32x32 CornerRadius="8"`) and semantic icon badges for Storage (Emerald) and GPU (Amber).
- **Startup Instrumentation & Telemetry Deduplication (Batch 8)**:
  - Added sub-stage startup timing instrumentation across `MainWindow` (`titlebar extended`, `placement deserialized`, `placement set`), `ShellPage` (`InitializeComponent completed`, `navigation items bound`, `ViewModel initialized`), and `App` constructor milestones (`App ctor enter`, `InitializeComponent completed`).
  - Removed duplicate `UpdateUptimeTick()` in `RefreshFastTelemetryAsync`, eliminating double-tick per second while preserving the existing timer contracts.
  - Optimized `CrashLog.RecordFirstChance` to inspect limits before allocating native `StackTrace`.
  - Added graceful fallback and fixed empty string formatting in `SettingsBackupAndRestoreUtils` dry-run inspection under dev environments.
  - Removed unused `Helper.AllowRunnerToForeground` dead code.

### 2.3.12

- **Settings Shell Launch & First-Frame Experience**:
  - Accelerated initial frame presentation by navigating to the startup section before activating the main window, eliminating the brief empty shell delay upon opening Settings.
  - Added sub-stage startup timing instrumentation across `MainWindow` constructor milestones (theme application, window placement, callbacks, and component initialization).
- **GeneralPage & AI Service Initialization Optimization**:
  - Deferred heavy AI service initialization in `GeneralViewModel` so kernel scans and policy loads occur lazily on demand rather than blocking GeneralPage navigation.
  - Eliminated redundant disk writes in `SyncLogSettingsFile` by skipping writes when configuration content is unchanged.
- **Telemetry Throttling & Process Churn Elimination**:
  - Added short-term failure caching (15s) and success caching (3s) to `GpuInspector.SampleAsync`, eliminating repeated `nvidia-smi` process spawn storms and reducing `Win32Exception` first-chance occurrences.
  - Optimized `CrashLog.RecordFirstChance` to deduplicate repeating exceptions before allocating native stack traces, dramatically reducing CPU overhead during high-frequency exception reporting.
- **Shell UI/UX & Transitions**:
  - Added high-contrast fallback support to `TitleBar.WASDK.cs` caption buttons, ensuring native contrast when High Contrast mode is active.
  - Added shared `DynamicListTransitions` (`AddDeleteThemeTransition` + `RepositionThemeTransition`) for dynamic list items across Localserver, UDPtest, and NetMap.
  - Added smooth card reposition transitions (`SettingsCardsAnimations`) across AI Hub's non-virtualized preview lists.

### 2.3.11

- **NetMap UI/UX & Card Presentation Enhancements**:
  - Added prominent Fluent icon badges (36x36) and subtitles to `Proxy service connectivity` (`ServicesCard`) and `MTR route and map` (`MapCard`).
  - Polished service connectivity items with brand icons, monospace latency pill badges, and health indicator lights.
  - Simplified settings expander to "Map settings" (`地图设置`).
- **NetMap Settings Simplification & Backend Decoupling**:
  - Completely removed proxy mode and custom proxy address inputs from the UI, retaining clean Map and GeoIP database configuration (GeoLite2 ASN/City paths, file pickers, online MMDB fallback toggle, and ASN updater).
  - Streamlined backend probe client initialization to use system web proxy defaults without maintaining dead proxy configuration fields or interfaces.
- **MTR Route & Map Latency Acceleration**:
  - Reduced identity stabilization delay from 5.0s to 400ms for near-instantaneous route and map initialization.
  - Reduced ICMP ping probe timeout per hop from 800ms to 400ms.
  - Decreased MTR continuous sampling loop interval from 2.0s to 1.0s.
  - Accelerated online IP/ASN enrichment throttle from 1000ms to 200ms per hop.
- **Settings Page Instant Load & Transition Optimization**:
  - Eliminated the blank white content flash and stagger lag when opening Settings (`GeneralPage`) by removing redundant `EntranceThemeTransition` staggered cascades.
  - Retained fluid `RepositionThemeTransition` for card adjustments during expander collapse/expand while allowing WinUI 3 `NavigationThemeTransition` and Mica to render the page immediately without transparent blank frames.

### 2.3.10

- **AI Kernel Installation Transient Lock Resilience**:
  - Resolved an issue where downloading or updating the Pi kernel failed with `Access is denied` (`0x80070005`) during the atomic staging directory move.
  - Expanded `MoveDirectoryAsync` transient retry classification to include Windows access-denied error codes (caused by brief background file handle teardown and antivirus file inspection after running `--version` self-tests), allowing clean retry without impacting Codex CLI or other kernel workflows.

### 2.3.9

- **WinUI 3 Fluent Design UI/UX Overhaul**:
  - Full design system alignment across all Settings surfaces using native WinUI 3 semantic tokens (`SubtleFillColorSecondaryBrush`, `CardStrokeColorDefaultBrush`, `ControlCornerRadius`).
  - Standardized monospace typography using Cascadia Code (`KitMonoFontFamily`) across technical readings, IP addresses, route hops, RTT timings, diagnostic charts, log viewers, and policy code editors.
  - Complete bilingual localization with 100% string coverage in English (`en-us`) and Simplified Chinese (`zh-CN`), removing all hardcoded UI strings.
  - Refactored AI Hub with filter pill toggles (`KitFilterPillToggleStyle`), severity badges, metric tiles, downloadable optimization review, policy code editor, and localized dialogs.
  - Refactored NetMap with responsive dual-egress cards, compact two-row MTR hop routes, Pacific-centered Natural Earth offline map, and live proxy service health lights.
  - Refactored UDPtest, Localserver, Awake, LightSwitch, and Dashboard with elevated cards, responsive stacking, and cohesive telemetry layouts.
  - Cleaned up obsolete About box tray menu code in Runner.
- **Verification**: x64 Debug build succeeded with 0 errors. Passed 100% of Settings UI module smoke tests (`Invoke-ModulePageSmoke.ps1`), bilingual Dashboard lifecycle smoke tests (`Invoke-DashboardPageSmoke.ps1`), and NetMap network diagnostic smoke tests (`Invoke-NetMapPageSmoke.ps1`).

### 2.3.8

- **System Overview Integrated GPU (iGPU) Detection**:
  - Fixed an issue where integrated GPUs (iGPU) or adapters lacking dedicated VRAM or driver information displayed unreadable or missing rows in the Home system overview.
  - Added clean fallback handling for shared-memory graphics adapters, hardware driver version reporting, and consistent layout alignment on single-GPU and dual-GPU (iGPU + dGPU) systems.

### 2.3.7

- **Home system overview**: added device/Windows details, CPU load, memory, uptime, storage usage and available GPU driver/VRAM/usage/temperature readings. System, storage and GPU labels, values and progress bars now align consistently, with less empty space and layouts that adapt to narrow windows.
- **Network egress**: Home now compares Direct and Proxy public IPs, locations and connection routes from the saved NetMap settings. Failed lookups show their error and N/A instead of stale success. Removed manual Refresh buttons from both overview cards, along with collection timestamps, success-status chatter and refresh-frequency footers.
- **Automatic refresh**: uptime and dynamic CPU/memory/GPU telemetry update every second, storage every 5 minutes, and network egress every 10 seconds while Home is visible. Leaving Home or hiding/minimizing Settings pauses polling and cancels page requests; returning resumes it. Pending probes are shared instead of overlapped, and late results cannot overwrite a replaced page request.
- **Mica and Settings**: coordinated shell/content/card colors with native WinUI translucent surfaces and high-contrast fallbacks. Kept Quick access and Utilities controls, removed the promotional page image, placed appearance settings first, and added six compact colored icon buttons for direct section navigation with responsive wrapping and native keyboard/hover/pressed feedback.
- **AI scheduling and progress**: bounded the queued batches contributed by each request so later short requests can run before an earlier large audit drains. Input order and the per-engine FIFO concurrency limit are preserved. Added queue/native activity phases, deduplicated repeated activity diagnostics and isolated synchronous progress-callback exceptions without logging model text.
- **AI retry, timeout and cancellation**: Pi accepts a valid final response after a recoverable native transport retry while retaining authentication/configuration/policy failures. Windows Job cleanup now waits for every child process to exit before permitting fallback; cleanup failures still block fallback. Production route/deadline budgets and cancellation boundaries are unchanged.
- **Sparse-package build**: `BuildSparsePackage.ps1` explicitly loads the Security module bundled with its current PowerShell host. This prevents Windows PowerShell launched by MSBuild from a PowerShell 7 session from loading the incompatible PowerShell 7 module and losing the `Cert:` provider; the global environment and PowerShell version are unchanged.
- **Release metadata and localization**: added VERSIONINFO to the native AI Hub module. `Stage-Release.ps1` no longer requires the `zh-CN` satellite directory excluded by the build configuration; translations remain in PRI resources and Chinese runtime checks passed.
- **Release validation**: the full x64 Release rebuild completed with 0 errors and 63 warnings. Final AI regression: 312 cases, 311 passed, one skipped because directory-link creation was unavailable. One short-timeout Pi case failed initially, then the unchanged binaries passed both targeted cases and the full rerun. English/Chinese Dashboard and Settings checks passed light/dark and narrow layouts, refresh and cancellation; ModulePage smoke passed. No real AI endpoints were called. UI captures used a neutral synthetic background rather than the desktop Mica backdrop.
- **Staging and startup**: staged 1,409 files totaling 817,610,935 bytes and verified dependency hashes. All 48 Kit-owned EXE/DLL files and KitSparse report version 2.3.7.0. The staged `Kit.exe` started and loaded six modules successfully; its 116 ms initialization was a single observation, not a benchmark.

### 2.3.6

- **NetMap map space and Pacific routes**: compacted MTR columns and row spacing, giving the map more width. The viewport now centers on the occupied longitude arc and repeats the basemap across the date line, keeping China-US-Singapore routes connected inside the map. Debug builds and bilingual WinUI checks pass, including Pacific/date-line geometry, light/dark layouts and stable scrolling during sampling.
- **NetMap status and cadence**: added Google as the fourth Proxy service and check all four every 10 seconds without overlapping rounds. Service/ICMP indicators are green at ≤75 ms, yellow above 75 ms or for verification/sign-in issues, and red on errors. Successful egress IPs are green; three consecutive failures show N/A for unavailable live values, with automatic recovery on success. MTR cumulative statistics and scroll position are preserved, and colors follow light/dark themes. All 103 core tests, the x64 Debug build and bilingual WinUI checks pass, including failure recovery and the exact 75 ms boundary. Real requests reached all four services; Gemini remains a website check without an API key or model call.
- **NetMap Proxy checkpoints and regions**: service checks now use only Proxy. Claude and ChatGPT validate their `/cdn-cgi/trace` endpoints and show each domain’s egress; Gemini checks `gemini.google.com`. Added the MTR Loc column, preserved province/city fields, localized GeoIP names, and prevented conflicting country data from placing an observed mainland egress abroad. Core tests pass 90 cases; x64 Debug and bilingual WinUI checks pass, including delayed location updates without scroll jumps. Real checks returned valid Claude/ChatGPT traces and a Gemini page response.
- **NetMap latency and refresh**: MTR now updates existing rows to preserve scroll and selection, exposes last/average RTT and loss, and shows target timing without hover. The map zooms to known hops and distinguishes observed links from dashed gaps/egress illustrations. Website checks retain HTTP response evidence when body reads fail, measure header response time, handle compressed pages and redirect cookies, and publish each result independently. Map labels follow the page theme; returning quickly to the cached page restores its controls without restarting detection. Core tests pass 77 cases; the final x64 Debug build and English/Chinese WinUI checks pass, including 12 refreshes preserving the scroll position at hop 19.
- **NetMap ASN updates**: added a manual GitHub Release downloader for GeoLite2-ASN from P3TERX/GeoLite.mmdb. Release SHA-256, size and MMDB type must match before replacing the managed copy; failures and cancellation preserve the old database, and custom paths remain preferred. The Natural Earth map stays bundled with no updater. Core tests now pass 68 cases; a real download, hash check, local ASN lookup and repeat-update skip passed.
- **NetMap plugin**: added a default-off module that follows the current Direct and Proxy egress as users switch nodes in an external client. Direct reads Bilibili zone; Proxy reads Cloudflare trace through Windows system proxy, explicit HTTP/HTTPS/SOCKS5, or system routing/TUN. Registered the native interface, Settings page, module state, navigation/deep links and Dashboard/QuickAccess assets.
- **NetMap feedback**: replaced Detection with adjacent Start/Stop buttons and a status indicator; localized controls and dynamic labels to Kit’s English/Chinese setting. Local MMDB now takes priority with optional, default-on ipwho.is lookup for missing ASN/locations; private addresses stay local, queries are cached and rate-limited. MTR continuously samples per-hop loss/RTT and draws only adjacent located hops. Website checks now target claude.ai, chatgpt.com and gemini.google.com, distinguishing browser challenges and login pages instead of relying on unauthenticated model-list APIs. Updated checks pass 53 core tests, 3 settings tests and English/Chinese WinUI smoke runs.
- **NetMap map and diagnostics**: bundled the Natural Earth v5.1.2 offline map and optional local GeoLite2-ASN/City support through MaxMind.GeoIP2. Two matching Proxy observations start unauthenticated service-response comparisons and IPv4 ICMP route observations. No AI/model calls or history storage; country points and system ICMP routes do not reveal exact device locations or the proxy tunnel.
- **NetMap layout and lifetime**: compacted detection into one row, moved secondary egress details into a flyout, stacked cards at narrow widths and kept the full map visible in the 1200×900 synthetic layout check. Fixed narrow-card alignment, map-caption encoding and dark-theme markers. Stop, navigation away, hiding/minimizing and external module disable stop sampling; cached-page return does not restart it, and late results cannot overwrite a replaced session.
- **NetMap verification and docs**: targeted x64 Debug builds passed, along with 28 core tests, 3 NetMap settings tests and real WinUI lifecycle/layout checks using synthetic probes. The broader settings/registration run passed 88 of 92 cases; four existing failures are recorded in the module plan. Real proxy/PAC/TUN, valid MMDB data and Release validation remain pending. Added the module README and synchronized both root READMEs with the six-module inventory.
- **Build correction**: moved the UI dispatch overload's cancellation token to the last parameter and updated all callers (CA1068); removed the blank line before the optimization execution block's closing brace (SA1508). Release rebuild remains pending.
- **Concurrent AI Hub workflows**: Security Audit and Optimization now own separate cancellation, progress and status state. Either workflow can start while the other is active; switching tabs retains each result message, and optimization progress no longer overwrites the audit card or sidebar.
- **Independent cancellation**: each tab has a Cancel task button. Deep analysis follows the audit cancellation lifetime; disabling the module or disposing its page cancels both workflows. Cancelled scans cannot publish stale results, and cancelled optimization execution retains unprocessed candidates.
- **Concurrency coverage**: added synthetic Codex/Pi cases for two independent AI tasks, cancellation isolation, one task falling back while another continues, and the shared native-process limit. WinUI smoke assertions cover task controls, progress and status isolation. Optimization itself remains a local file workflow.
- **Source handoff**: app and sparse-package versions remain 2.3.6. README documents the manual verification sequence and the per-engine concurrency boundary. The new AI Hub concurrency tests and real AI requests have not been run; Release and real-machine feedback remain pending. The NetMap Debug checks above do not validate the AI Hub concurrent workflows.

### 2.3.5

- **AI service responsiveness**: stopped General settings and backup-status refreshes from echoing settings commands to the Runner. This removes the IPC feedback loop and repeated backup jobs that delayed AI service initialization after toggling it back on.
- **Audit throughput and fallback**: audit batches now allow up to 100 records within the existing 96 KB input budget and enter execution in FIFO order. Each native route has a 5-minute budget within the 30-minute audit deadline; a timed-out main route is cleaned up before using an enabled, configured fallback. Validated partial results remain available, and the UI shows batch and fallback status.
- **Fallback boundaries**: process or request-directory cleanup failures retain their failure classification instead of becoming route timeouts. Cancellation, the overall deadline and invalid model output do not send the batch to Fallback. Main effort and persisted endpoint settings are unchanged.
- **Current verification status**: regression cases were added for batching, byte limits, FIFO dispatch, Codex/Pi timeout fallback, process cleanup and cancellation. These latest cases have not been run; compilation, regression and real-endpoint feedback are left to the maintainer for this handoff. Earlier validation below predates the batching/fallback changes.
- **Native AI routes**: kept Pi/Codex responsible for Responses transport and removed Kit's Codex `max` to `xhigh` conversion. Model names remain unrestricted; the UI offers `low/high/max` with `high` as the default. Legacy effort values are normalized on load without rewriting settings or credentials until a normal save. Audit route diagnostics record model and native effort input without endpoints or keys.
- **Backups and diagnostics**: default backups now use `%LOCALAPPDATA%\Kit\Backup` and exclude that subtree from collection. Backup logs distinguish previews and missing prior entries; AI audit logs include batch progress, elapsed time and outcomes. Exception sampling is bounded and omits exception messages while retaining types, HRESULTs and crash stacks.
- **Optimization**: loose Downloads use Documents, Compressed, Programs, Music and Video; images and unknown types stay in place. Downloads require 10 minutes without changes; known temporary/cache files require 7 days. Execution rechecks scope and metadata, skips links and files in use, and recycles individual cache files only. Built-in Task policies migrate to these rules without replacing custom policies.
- **Regression coverage**: General-page smoke checks now simulate Runner replies and verify that status refreshes send no settings commands while a user edit sends exactly one.
- **Validation**: the VS 2026 Debug x64 solution build passed. AI Hub tests passed 252 cases; one directory-link test was skipped because link creation is unavailable. WinUI checks passed backup creation/comparison under the data directory, recursive-backup exclusion, two AI service off/on cycles, control recovery, endpoint saving and plugin settings writeback. The earlier IPC regression reproduced 86 unintended commands on 2.3.4 and passed on 2.3.5. No real AI endpoints or user-file cleanup operations were invoked.

### 2.3.4

- **AI service settings**: fixed controls remaining disabled after an asynchronous operation completed outside the UI synchronization context; self-test commands now refresh with busy/enabled state.
- **Configuration preservation**: separated shared service settings (`AiHub/service-settings.json`) from plugin settings (`AIHub/settings.json`), migrated valid legacy service files, and retained encrypted credentials. Recovery supports both transaction versions. Short custom audit policies are no longer overwritten as outdated defaults; service saves preserve existing audit preferences.
- **AI Hub UI**: added direct navigation to AI service settings, prevented duplicate readiness checks, separated audit actions from the heading, collapsed activity statistics, simplified optimization cards, and fixed task-policy selection and save feedback.
- **VS build dependencies**: added the AI Hub native module and Worker to the Runner's solution dependencies so building the startup project includes both runtime components.
- **Source handoff**: synchronized app/package versions at 2.3.4; documented fresh-profile testing, the low-integrity output-folder cause of access-denied/save failures, and remaining internal-service limitations. Archived root build logs and obsolete test outputs under `TestResults`, removed temporary root scripts/cache files, and retained useful source and build inputs.
- **Validation**: the preceding Debug run passed 226 AI Hub tests (one directory-link test skipped). On 2026-09-30, the local Release Runner loaded all five modules without load errors or logger fallback, and Release WinUI checks passed toggles, endpoint saving, async control recovery, plugin writeback and layouts after output integrity was restored. The UI harness now uses the Runner launch arguments, requires an explicit PASS, and no longer overrides its executable's integrity label. No real AI endpoints or cleanup actions were invoked. Full rebuild, real-machine validation and release packaging remain pending.

### 2.3.3

- **Utilities State Sync Regression Coverage**:
  - Added regression coverage for the complete PowerToys `module_status` round trip: Runner reports each loaded module's actual `is_enabled()` state and Settings merges it without overwriting states for modules absent from the response.
  - Extended the merge test across Awake, Light Switch, Localserver, UDPtest, AI Hub, and an unmodeled official-module key; added static checks for Runner response dispatch and Dashboard refresh wiring.
  - Removed PowerToys' Experimentation toggle from General settings, its persisted JSON field, and its Settings-only GPO policy surface.
  - Bumped the application and sparse package identity to `2.3.3` so this test build is distinguishable from the stale `2.3.0` Settings components found in the previous runtime logs.

### 2.3.2

- **Utilities Module State Synchronization**:
  - Runner now returns the live module states after general settings and module status updates; Settings merges those states into its shared repository, so Utilities reflects the native module `is_enabled()` result.
  - Module status updates, full general settings updates, and startup now consistently apply each module's native GPO policy through the standard interface.
  - Enabled-module JSON preserves unmodeled official module keys, keeping settings intact as additional PowerToys modules are integrated.

### 2.3.1

- **Module Status Synchronization Fixed**:
  - The Dashboard is no longer navigation-cached after its view model is disposed, so returning from a module settings page creates a live settings subscription and refreshes Utilities state.
  - AI Hub enabled state is now written with the native module key `AIHub`, while older `AiHub` settings remain readable.

### 2.3.0

- **No Orphaned Processes on Any Exit Path**:
  - The worker now stops every supervised service whenever it exits - whether the module was disabled, the parent (Kit runner) exited, or shutdown was requested - not only on module disable. Previously a runner that died without running module destructors made the worker exit via parent-death while preserving the recoverable process trees, so service chains survived as orphans.
  - Closing the last Settings window with "minimize to tray" disabled now ends the runner itself. Before, only the tray menu could exit Kit.exe, so closing Settings without a tray icon left a headless runner alive with its modules, worker and services still running.
- **Log Rotation Cleanup Fixed**:
  - Worker boot no longer logs an IOException when cleaning old version log folders: the version path carried doubled path separators, so the current version folder was never excluded and the cleanup tried to delete the very log file it was writing to.
### 2.2.6

- **LocalServer Lifecycle Fixed - a Disabled Module No Longer Leaves Services Running**:
  - Enabling the LocalServer module no longer auto-starts every enabled service in the catalog. The worker used to call `StartAutoStartServicesAsync` at boot, which launched every `isEnabled: true` service (for example Deepseek and Hongguo) the moment the module was switched on. Enabling the module now only makes the catalog available; each service is started individually from the Settings page, and the worker adopts (never re-launches) process trees that are already running.
  - Disabling the module now stops all supervised services. Previously the module hard-killed the worker with `TerminateProcess`, and because the recoverable job objects deliberately omit kill-on-close, the service process trees (cmd -> conhost -> node) were orphaned and kept running after the plugin was switched off.
  - The module now writes a `module-disabled.flag`, gives the worker up to 8 seconds to stop its services and exit gracefully, and only then falls back to terminating it; the flag is cleared when the module is re-enabled.
  - The worker re-adopts services the Settings page started after it booted on every 5s poll, so chains started in the page stay supervised and are stopped when the module is disabled.
  - Added `RecoverRunningServicesAsync` and `StopAllAsync` to the worker supervisor; the new teardown path is covered by unit tests.
### 2.2.5

- **AI Hub Task Policies Layout**:
  - The per-chain policy editor card now uses a vertical layout (`ContentAlignment="Vertical"`), so the Task Policies title sits directly above the Security audit / Optimization chain selector instead of leaving a large horizontal gap between them.
### 2.2.4

- **AI Hub Audit Reliability**:
  - Fixed AI analysis timing out on wide ranges. A full 1-month scan collected 1590 events and reported `ai=failed` with `Timeout`, because only the first 120 events were submitted and the 600s budget could not cover the resulting batches at a "max" effort target.
  - Events are now ranked before selection - errors and criticals first, then most recent - instead of oldest-first, so a wide range keeps a representative sample. The cap is 400 events and the budget is 1800s.
  - Findings now carry their source channel. The rule engine omitted `LogName`, and since the page filters and counts findings by channel, every rule-based finding was dropped from the list and each channel counter read `(0)` while the scan had in fact found issues.
  - The Windows event level is now a severity floor: a Critical (1) event always ranks High and an Error (2) event never falls below Medium, even when the rule table classifies that event ID lower. Rules still supply context and guidance.
  - Crash findings name the failing application and faulting module by parsing the Windows Error Reporting description, so an `Application Error 1000` reads "Application Crash: AUDIODG.EXE (faulting module NahimicAPO4.dll)" instead of naming only the provider. Driver-side modules receive driver guidance.
- **Light Switch / Awake Now Built**:
  - The Light Switch and Awake module interfaces were absent from the build output although the runner loads all five modules by name, so Light Switch never switched the theme regardless of its settings. The full module set now builds, and `Kit.LightSwitchService.exe` runs alongside the runner.
- **Scan Semantics Aligned With the Original**:
  - Quick scan covers the current day (local midnight to now); the full scan range options are 2 days / 1 week / 1 month.
  - Consecutive manual scans rescan the selected range instead of shrinking to the time since the previous run, which had produced empty audits.
  - Security and Firewall channels remain available only in Full mode.
- **Audit UI**:
  - The audit reports its stages (Collect event logs / Analyze findings / Finish) and the navigation pane shows a compact workflow block with status icon, percentage, progress bar and stage counter. The pipeline strip it replaced is removed.
  - Selecting a scan range no longer starts a scan by itself, and the page states that displayed results belong to the previous window.
  - The results list, severity breakdown and channel counters now agree with the findings actually collected.
- **AI Service Status & Settings Layout**:
  - The AI service panel (kernel, main/fallback endpoints, global security policy) now lives on General under a first-class "AI Service" group, ordered between Appearance & behavior and Diagnostics & logs - the service is shared by every module, so its configuration belongs with the base settings. The AI Hub page keeps the module enable toggle and the per-chain task policies.
  - Fixed a page crash when the global-policy editor kept a x:Uid whose replacement control has no matching property (Unable to resolve property 'Content' for Uid 'AiHub_Segment_GlobalPolicy').
  - Readiness is now a first-class verdict (Disabled / NotConfigured / Unverified / Ready / Degraded): a cached check runs up front so a scan no longer discovers a broken AI route only after collecting everything, and a live re-check is available.
  - The AI Hub page shows a page-level AI service status indicator - explicit enabled/disabled state plus readiness, colored by level (green/orange/blue/red/gray) - that refreshes on page load, on any engine state change (including toggling the service on General), and via a manual re-check button.
  - "AI Service" appears as a proper group title on General (it was missing from the resource table), with the diagnostics/logs group following it.
### 2.2.3
- **Sidebar Audit Progress (ported from the original app)**:
  - Audit progress now lives in the navigation pane footer - status icon, title, percentage, a compact 4px progress bar and a stage counter - so it stays visible on every page, mirroring the original layout.
  - The audit reported no stages at all (only the optimization scans did), which is why no progress ever appeared. It now reports Collect event logs / Analyze findings / Finish, and the shared progress model accepts caller-supplied stage titles so both workflows reuse the weighting logic.
  - The AI Hub pipeline strip (`Codex / Pi → policy → summary → action`) is removed; the sidebar occupies that region.

- **Scans No Longer Start Themselves**:
  - Selecting a scan range or switching audit mode fired a scan from the property setter, and two-way binding invoked it during page initialization. That produced bursts of unrequested scans and made results look inconsistent. Selection now only updates the label.

- **AI Hub Audit Fix - Empty Scan Results**:
  - Fixed Fast/Full scans always reporting "health score 100/100 with 0 findings" regardless of the selected 1/2/7 day range. The manual scan reused the scheduled audit incremental window, so after the first run every later scan only covered the couple of minutes since that run and therefore collected nothing.
  - Restored the original `GetScanStart` semantics through an explicit `ScanIntent`: manual full scans and reanalyzes always cover the whole selected range; only a cadence-driven run resumes from the previous scan.
  - Removed the silent catch around event reads, which made a failed read indistinguishable from an empty log and let an empty result look like a clean bill of health.
### 2.2.2

- **AI Hub Scan Progress & Workflow Stages**:
  - Added `ScanProgressModel` with a four-stage weighted workflow (Prepare, Cache scan, Downloads scan, Finish) producing a 0-100 figure, mirroring the original project optimization view model. The port previously reported only "Scanning..." followed immediately by success, so a slow scan looked instantaneous.
  - Introduced a `ScanPhase` state machine (Idle, Scanning, SelectingTargets, ExecutionPending, Failed) with a bilingual phase label, and wired stage reporting into all three scan commands.
  - Replaced the static `Codex / Pi → policy → summary → action` pipeline pill row with a live phase label, progress bar, percentage and stage counter.
- **Headless Audit Worker Hardened**:
  - The worker now exits when no audit cadence is configured instead of staying resident with nothing to do, following the plugin guidance against keeping a process alive purely for health checks.
  - The module interface signals a named stop event on disable and waits for a clean drain before falling back to termination, matching the documented worker lifecycle.
- **Navigation & Shell**:
  - Cached the General, Awake, Light Switch and Dashboard pages (`NavigationCacheMode="Required"`). They were rebuilt on every navigation, and General Page performs settings loads, a file watcher and language enumeration during construction.
  - Reverted the module enable-state gating on navigation entries: module pages are reachable regardless of enable state (matching Home), and each page dims its own content.
- **Optimization Execution Reporting**:
  - Batch optimization keeps per-item failure reasons instead of an opaque counter, reports `(n/N)` progress, and lists failing files in the result banner with warning severity.
- **Localization, Docs & Hygiene**:
  - Localized the remaining AI Hub panel strings and moved `FindingDetailsDialog` onto the `x:Uid` resource pattern.
  - Aligned the security-audit policy with the original project (restored the Analysis depth section) and added an Operation Safety Boundaries section covering unbounded deletion, wildcard removal, remote piping into a shell, dependency preference and secret leakage.
  - Added the missing UDP Test module README, corrected the AI Hub README against the implementation, and fixed stale module lists in `src/README.md`, `doc/devdoc/README.md`, `doc/devdoc/AGENTS.md`, `kit-architecture.md` and `ARCHITECTURE_OVERVIEW.md`.
### 2.2.1

- **WinUI 3 Page Crash Fixes & Navigation Stability**:
  - **General Settings Page (`GeneralPage.xaml`)**: Fixed fatal `XamlParseException` / `0xC000027B` crash on page load caused by `AiHub_MainEndpoint_ApiKeyCard.PlaceholderText` in `Resources.resw` targeting the parent `SettingsCard` rather than the child `PasswordBox`. Assigned `x:Uid="AiHub_MainEndpoint_ApiKeyBox"` to the `PasswordBox` and relocated ViewModel initialization before `InitializeComponent()`.
  - **UDP Test Page (`UDPtestPage.xaml` & `UDPtestPage.xaml.cs`)**:
    - Fixed crash from `UDPtest_ClearHistoryButton.Text` in resource files attempting to set a non-existent property on `Button`. Replaced with tooltip attached property syntax `[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip`.
    - Fixed runtime crash caused by `Application.Current.Resources["AccentButtonStyle"]` throwing `COMException: Element not found` (WinUI 3 system theme styles are not stored in `Application.Current.Resources`). Added explicit `AccentHealthButtonStyle` based on `AccentButtonStyle` in page resources and guarded runtime lookups.
    - Introduced `ThemeBrushHelper` with safe `TryGetValue` fallback brushes (`SuccessBrush`, `CautionBrush`, `CriticalBrush`, `AttentionBrush`, `SecondaryTextBrush`, `StrokeDefaultBrush`) across `UDPtestViewModel.cs`, `UDPtestLineRowViewModel.cs`, and `RecentProbeBarViewModel.cs` to eliminate brush indexing exceptions.
  - **AI Hub Page (`AIHubPage.xaml` & `AIHubPage.xaml.cs`)**:
    - Fixed `InvalidCastException` (`SolidColorBrush` to `Windows.UI.Color`) in XAML compiled bindings (`AIHubPage_obj1_Bindings.Update_ViewModel_HealthScoreGrade`) by binding the `SeverityToBrushConverter` directly to `Ellipse.Fill` rather than `<SolidColorBrush Color="..." />`.
    - Moved ViewModel instantiation prior to `InitializeComponent()` to guarantee bindings attach to a valid ViewModel instance during the initial XAML layout pass.
- **Diagnostic Logging Infrastructure**:
  - Added synchronous first-chance and unhandled exception logging in `App.xaml.cs` writing to `%LOCALAPPDATA%\Kit\crash.log` with full stack traces, timestamps, and thread IDs for immediate post-mortem analysis.
- **Documentation & Plugin Guidelines**:
  - Updated `PLUGIN_DEVELOPMENT.md` with best practices for WinUI 3 page lifecycle, strict `x:Uid` target property rules, attached property localization syntax, and safe theme resource lookups using `ThemeBrushHelper`.

### 2.2.0

- **AI Hub Security Audit UI & Architecture Overhaul**:
  - Restructured tiered security policy pipeline: global policy (`%LOCALAPPDATA%\Kit\AiHub\security.md`) and task-specific essential policy (`chains/{task}/AGENTS.md`), complete with default scaffolding in `SecurityPolicyService.cs` and dedicated Settings expander panels.
  - Formally integrated execution pipeline visualization: `Codex / Pi → Security policy + AGENTS.md → Summary → Action`.
  - Beautified and pixel-aligned the Security Audit tab in `AIHubPage.xaml` strictly matching the reference project: Health overview donut ring, health grade badges (A-F), finding severity distribution bar, audit activity metrics, and priority action banners.
  - Fixed WinUI 3 XAML binding crash when viewing security finding details by enforcing strict `SolidColorBrush` return type in `SeverityToBrushConverter.cs`.
  - Added dynamic bilingual culture formatting: detection facts, root cause analysis, and actionable recommendations (`PriorityActionText`) dynamically follow the active system language (`zh-CN` vs `en-US`).
  - Restored light theme purple icon (`#A756FF`) for AI Hub across Settings sidebar navigation and module assets.
- **100% Pure Bilingual Localization Across Kit & Plugins**:
  - Removed all mixed-language parenthetical annotations and bilingual slashes across the main shell and plugins (e.g. `(保持唤醒)` -> `保持唤醒`, `启用 Awake` -> `启用保持唤醒`, `启用 UDP Test` -> `启用网络探测`, `启用 AI Hub` -> `启用 AI 智能中心`, `Essential Policy (全局任务策略)` -> `基础任务策略`).
  - Localized Localserver interface (40+ all-caps metric labels replaced with pure Chinese), UDPtest table headers & metadata strip, Shell navigation, Dashboard, Shortcut conflict & assignment dialogs, and Quick Access flyout.
  - Fully localized `FindingDetailsDialog.xaml.cs` (event ID, affected scope, severity, timestamps, formatted report output).
- **Test Suite Verification & Quality Assurance**:
  - `Kit.Settings.csproj`: 0 Warnings, 0 Errors.
  - `Kit.AiHub.UnitTests.csproj`: 108 Passed, 0 Failed, 1 Skipped.
  - `Settings.UI.UnitTests.dll`: 196 Passed, 0 Failed.

### 2.1.1

- Refined status bar sparkline dimensions and density in Localserver and UDPtest plugins to match original projects:
  - Adjusted vertical bar width from 3px to 5px and corner radius to 2px, eliminating overly thin and needle-like dense bars.
  - Set comfortable 2px inter-bar spacing with 7px pitch, achieving a solid, high-legibility pill-shaped telemetry strip.
  - Adjusted tick heights to 16px (16px/11px/6px in UDPtest), fully matching `LocalServerHub.App` and `NetworkMonitor.App`.
  - Expanded historical sample buffer capacity to 240 items and automatically pre-fill telemetry on loading active services.

### 2.1.0

- Added new UDPtest native plugin module and UI page:
  - High-performance probe engine supporting TCP HTTPS latency, UDP echo, STUN binding, and NAT type discovery.
  - Interactive status dashboard, node verification, and historical probe strip with doubled 60-bar capacity.
- Unified plugin master switch lifecycle across modules with official Awake/LightSwitch standards:
  - Fixed GPO configuration check to prevent false "managed by your organization" warning lock.
  - Synchronized cascade stop: toggling off the master switch immediately terminates all child services and probe workers (Localserver `StopAllLinesAsync()`, UDPtest `StopAsync()`) and pauses background identity polling.
  - Applied WinUI 3 standard 0.38 disabled opacity and control gray-out, and neutralized indicator lights to inactive gray.
- Status bar display optimizations:
  - Localserver: aligned telemetry tick cadence to 1s/sample and increased vertical bar height by 20% (to 20px).
  - UDPtest: doubled recent probe bar capacity to 60 items and increased bar height to 20px.
- Updated `PLUGIN_DEVELOPMENT.md` with master switch cascade stopping and status bar guidelines.

### 2.0.23

- Redesigned Settings AI Service UI/UX using standard PowerToys SettingsExpander and SettingsCard controls, aligning hierarchy and layout with native settings.
- Streamlined endpoint headers to display only `Model · Effort` (e.g. `gpt-5.6-luna · medium`), removing unnecessary subtitle badges and verbose notes.
- Decoupled Localserver module from AI Hub: completely removed AI analysis card, prompt chains, service dependencies, and view models.
- Added centralized Diagnostics & Logging management to Kit General Settings: master logging toggle, log level selector (trace, debug, info, warn, error, critical, off), and one-click log folder explorer, synchronized with ManagedCommon.Logger and `%LOCALAPPDATA%\Kit\log_settings.json`.
- Updated test suites and verified zero-defect execution.

### 2.0.22

- Refactored AI Hub into an in-place compact layout directly within General Settings, eliminating nested subpage navigation and breadcrumb buttons.
- Added master toggle collapse/expand behavior: configuration is hidden when AI Hub is disabled and revealed in-place when enabled.
- Added explicit [Apply] confirmation button for switching AI kernels (Codex CLI / Pi CLI).
- Replicated Locals compact endpoints and security policy (security.md) expander panels with full bilingual localization (en-US / zh-CN).

### 2.0.21

- Moved AI Hub under Settings, removed its standalone sidebar entry and Home module card, and kept the global enable switch inside AI Hub settings.
- Added a localized Settings entry and return link. AI Hub keeps Settings selected in the sidebar when opened directly or from Localserver.

### 2.0.20

- Fixed incomplete Kit namespace migration in SettingsAPI, Awake WinRT projection, Settings/Quick Access executable paths, and PRI resource loading.
- Restored the upstream native interface slot order, retained the legacy factory fallback, and hardened DLL loading and configuration buffer handling.
- Deferred the search index until the first query, skipped empty keyboard hooks, and serialized module settings once for both IPC compatibility keys.
- Fixed Localserver graceful stop deadlines and cancellation cleanup during readiness. Pending edits are flushed before closing; active services keep their Settings host and output pipes alive while the window is hidden.
- Routed Localserver log previews through bounded periodic refresh, corrected the Kit log directory action, refreshed shared enable state, and localized hardware status labels.
- Made LightSwitch configuration and runtime state reads return locked snapshots. Updated the native module template, plugin guide, and reproducible Debug staging checks.
- Validation: managed/native regression tests and AI Hub Native AOT smoke. Full WinUI visual interaction remains pending because Windows automation cannot bind the Kit window.

### 2.0.19

- Version: Bumped Kit to `2.0.19`.
- Localserver Card Typography & UX Optimization:
  - Fixed HOST label line wrapping into "HOS\nT" by switching to `Auto,*` column sizing and stacking `SystemEditionText` and `SystemBuildText`.
  - Upgraded hardware info display to match original `LocalServerHub` standards: refined CPU from raw identifier to friendly name (`Ryzen 5 5600H · 12 logical cores`), GPU to compact name (`RTX 3050 Ti`), and OS edition/build (`Windows 11 LTSC`, `Build 26100.9168`).
  - Improved environment verdict contrast: `EnvSummaryText` now renders in crisp theme-aware `SystemFillColorSuccessBrush` (green) with semi-bold typography.
  - De-cluttered Health Ring: centered clean health state text without crowded icons and static labels.
  - Added `NoWrap` single-line truncation with tooltips to command and working directory fields.
  - Standardized metrics typography: introduced `MetricPrimaryStyle` and `MetricCompactStyle` for headline values (PORT, PID, REGISTERED, RUNNING, FAULTED).
- LightSwitch Theme Switching & Night Auto-Switch Fixes:
  - Fixed bug in `DetectAndHandleExternalThemeChange` where scheduled night transition was falsely diagnosed as external Windows change, locking the service into manual override and preventing dark mode from applying.
  - Fixed manual override toggle logic to properly respect user intent without premature schedule snapback.
  - Fixed `SunsetToSunrise` schedule evaluation when coordinates are unset/invalid to reliably fall back to scheduled times, eliminating the 0,0 boundary degradation.
  - Synchronized target theme in `LightSwitchInterface::ToggleTheme()` to ensure system and app themes toggle synchronously.

### 2.0.18

- Version: Bumped Kit to `2.0.18`.
- Shortcuts Feature Removal: Completely removed the Shortcuts card and hotkey system from Dashboard (`DashboardPage.xaml`, `DashboardViewModel.cs`), resolving the flickering icon issue caused by continuous item template recreation.
- Module Hotkey Cleanup: Removed hotkey configuration cards and controls from `LightSwitchPage.xaml` and `LightSwitchViewModel.cs`. Removed `ToggleThemeHotkey` from `LightSwitchProperties.cs` and `LightSwitchSettings.cs`.
- Native C++ Interface: Removed hotkey definitions, settings deserialization, registration (`get_hotkeys`), and handling (`on_hotkey`) from `LightSwitchModuleInterface/dllmain.cpp`, releasing global keyboard hook registrations.
- Quick Access Tooltip: Cleaned up tooltip lookup in `QuickAccessViewModel.cs` to eliminate removed hotkey dependencies.

### 2.0.17

- Version: Bumped Kit to `2.0.17`.
- Toolbar Cleanup & Auto-Save: Removed redundant `Save` and `Reload` buttons from the Services toolbar. Line configuration now automatically persists to `services.json` upon collapsing/folding the drawer, auto-saves with debouncing during parameter edits, and saves when navigating away from the page.
- Add Line Experience: Clicking `Add Line` now automatically unfolds the configuration drawer so parameters can be edited immediately.
- Table Column Layout & Alignment: Restructured the service table to share a unified 8-column proportional grid (`NAME` 1.8*, `PORT` 0.7*, `STATE` 1.1*, `UPTIME` 0.9*, `CPU` 0.6*, `MEM` 0.8*, `PID` 0.7*, Actions 110px). Eliminated the excessive empty space between `NAME` and `PORT`.
- Status Bar Pixel-Alignment: Status text (`Status: ● [State]`) is positioned in Column 0 under `NAME`, while the real-time recent status bars (`RecentBars`) start directly under Column 1 (`PORT`) left-aligned and span across to `PID`, perfectly matching the original reference design.
- Stop Responsiveness: Fixed `LineRowViewModel.IsOn` to evaluate to `false` during `Stopping` so the toggle switch turns off immediately without fighting the user. Fast-pathed process termination in `ServiceRunner.StopCoreAsync()` when no GUI window exists, reducing shutdown latency from 5-10 seconds down to < 1 second.

### 2.0.16

- Version: Bumped Kit to `2.0.16`.
- Shell UI: Adjusted unhidden navigation pane width (`OpenPaneLength="176"`, widened by 1/3 from 132) to prevent text clipping while maintaining a compact layout.
- Language Unification: Strict localization isolation between English (`en-us`) and Simplified Chinese (`zh-CN`). Eliminated all mixed-language bilingual slashes, ensuring 100% key parity and native phrasing.
- Service Line UI/UX Overhaul: Aligned service line rows strictly with high-density design, featuring real-time recent status bars (`RecentBars`), running lock indicator (`🔒`) with configuration freeze (`IsEnabled="{x:Bind IsEditable}"`), and Targets-style expandable configuration drawer.
- Configuration Management: Relocated `Delete Line` button to the bottom of the expanded configuration drawer with safety confirmation flyout; eliminated service line reordering and auto-start on boot toggles.
- Diagnostics & Output: Retained top overview cards (Environment with Health Ring & CPU trend canvas, System hardware metrics, and Session counters) alongside a collapsible bottom console output drawer with live tail follow, log folder shortcut, and buffer clear.
- Stability: Fixed `XamlParseException` on navigating to Localserver caused by `.Content` Uid resolution on `TextBlock` elements.

### 2.0.15

- Localserver UI: Restored Health and System as persistent cards above the service list. They share a row when the content area is at least 720 DIP wide and stack on narrower windows. Removed the introductory image to reduce unused space.
- Logging: Removed the Localserver log panel and its UI refresh loop. Already-redacted service output now flows through a bounded background queue into Kit's existing Settings logger, preserving service IDs, streams, timestamps, and sequence numbers. Overload and write failures are counted; disposal does not block the UI, and process-exit draining is bounded.
- Language: Connected page labels, service states, environment checks, and operation feedback to Kit's existing English and Chinese resources. Runtime state and action availability no longer depend on translated text.
- Reliability: Preserved configuration origins and concurrent-save checks, fixed consecutive saves after cross-file reordering, reused encrypted secret migration, and kept intentionally empty service catalogs empty. Added confirmation and process-identity checks for destructive service actions; service URLs use the live port and existing variable expansion.
- Lifecycle and documentation: Paused hardware sampling while the page is inactive, prevented overlapping refreshes, and retained cached management state until Settings actually closes. Updated the plugin guide and both READMEs with the three active modules, logging path, layout rules, and the current Settings-hosted management boundary.

### 2.0.14

- Version: Bumped Kit to `2.0.14`.
- Plugin Integration: Fully integrated `Localserver` as a first-party native built-in plugin into Kit per the plugin development specification (`PLUGIN_DEVELOPMENT.md`).
- WinUI 3 + Mica Architecture: Embedded natively in Kit's main window (`LocalserverPage.xaml`), adopting Mica Alt backdrop tokens and complete UI/UX modernization without standalone application overhead.
- Diagnostics & Telemetry: Added Zone 1 dual-panel diagnostics featuring Environment dependency checks (with interactive command copying and port releasing flyouts) and System hardware monitoring (GPU core/memory/temperature metrics, host CPU/RAM gauges, and 60-second historical CPU curve canvas).
- Service Line Operations: Modernized target service lines into `Line` with unified header controls (status indicator, runtime duration, resource consumption, PID, quick browser launch, and toggle switch). Implemented strict runtime configuration freezing (`IsEnabled="{x:Bind IsEditable}"`) when running to prevent runtime mutation. Relocated `Delete Line` with safety confirmation flyout to the bottom of the expanded details panel.
- Strict Cleanup: Enforced removal of legacy "Last Error" labels, "链路隐藏 (Show on main window)" toggle, and per-line auto-start on boot. User data strictly isolated under `%LOCALAPPDATA%\Kit\Localserver\`.

### 2.0.13

- Version: Bumped Kit to `2.0.13`.
- Lifecycle & PowerToys Parity: Restored PowerToys' native lifecycle model. Closing the main window (`Window_Closed`) now closes the Settings UI and leaves the runner in the system tray, allowing background modules (Awake, LightSwitch, and global hotkeys) to stay active without interruption. Complete exit is cleanly handled via the tray icon context menu.
- Cold-Start Launch Fix: Fixed the issue where clicking `Kit.exe` on a cold start would only launch `kit.runner` in the background without opening the UI. Interactive execution of `Kit.exe` without `--autorun` now automatically opens the main Settings window on the very first click, whether the runner was already in the tray or started from scratch.
- Auto-Start Parameterization: Updated Task Scheduler registration in `auto_start_helper.cpp` to pass `--autorun`, ensuring Windows login auto-start continues to boot silently to the system tray.

### 2.0.12

- Version: Bumped Kit to `2.0.12`.
- Startup & Task Scheduler: Fixed `is_auto_start_task_active_for_this_user()` to treat missing `\Kit` Task Scheduler folder as `S_FALSE` (inactive) instead of logging spurious `[error] ITaskFolder doesn't exist: -7ff8fffe` errors on every Settings launch.
- Settings & Runner IPC: Switched `killrunner` IPC handler from synchronous `SendMessageW` to non-blocking `PostMessageW(..., WM_CLOSE, ...)`. Added robust dual-channel runner teardown in Settings `Window_Closed` (both IPC `killrunner` and tray window message fallback), ensuring clean exit and preventing orphaned runner processes regardless of HWND resolution.
- Staging & Tooling: Fixed `Stage-Debug.ps1` byte calculation and object formatting for manifest generation. Updated staging targets and manifests for `2.0.12`.
- Validation: 100% test pass rate across all suites (680/680 unit and integration tests passing). Runner initialization verified at 18ms with 0 lingering background processes on clean exit.

### 2.0.11

- Version: Bumped Kit to `2.0.11`.
- Settings: Serialized launch, exit, restart, and IPC cleanup. Normal close uses asynchronous runner notification; restart hands over after the old Settings process exits, and launch failures no longer close the runner.
- LightSwitch: Made worker lifecycle event-driven. Off keeps manual actions without a worker; repeated enable avoids duplicate workers, and the first action after a worker crash restores scheduling. Early stop signals, parent validation, and cancellable settings debounce improve shutdown handling.
- Awake: Isolated the single-instance mutex as `Local\Kit.Awake` and scoped worker lookup to the Kit path and session for coexistence with official PowerToys.
- Quick Access: Deferred process startup until first use, moved launch work off the keyboard hook, merged duplicate requests, and cancelled queued work when disabled.
- Startup and privacy: Removed background release checks, retries, update toasts, and obsolete startup cleanup; manual release checks remain. GPO compatibility consistently returns `not_configured`. Startup-task operations target only Kit-owned entries and avoid re-registering unchanged tasks.
- Dependencies: Removed the unused Monitor-era `Microsoft.Data.Sqlite` reference, central version pin, and corresponding notices.
- Plugin development: Expanded the root specification with compatibility limits, registration, logo sizes and paths, data isolation, lifecycle, and WinUI 3 + Mica Alt requirements. Synchronized template sources, ZIP metadata, dependencies, and compile coverage; corrected README build-output documentation.
- Validation baseline before the version bump: `Settings.UI.UnitTests` passed 200/200; the full x64 Debug build completed with 0 warnings and 0 errors; isolated LightSwitch smoke checks passed, including real-worker early stop and invalid-parent handling, with theme values unchanged and original settings restored. Final `2.0.11` rerun results are pending; WinUI interaction checks and startup timing measurements remain open.

### 2.0.10

- Version: Bumped Kit to `2.0.10`.
- UI/UX: Removed redundant "Close Kit" footer navigation item and dialog from the sidebar; closing is now handled cleanly and standardly via the top-right window close button ('X').
- Runtime & Lifecycle: Fixed background `kit.runner` (`Kit.exe`) continuing to run after closing the main window. Closing the main window now coordinates a full, graceful termination of both the UI and background runner (via `killrunner` IPC, tray window message fallback, and runner process-watchdog auto-close).
- UI/UX & Localization: Fixed application crash on language switch in Settings. Pruned language options to strictly supported locales (English default, Chinese Simplified). Added bounds checking, standalone `%LOCALAPPDATA%\Kit\language.json` persistence, and automatic application relaunch.
- Localization: Added native WinUI 3 MRT Core Chinese Simplified resources (`Strings/zh-CN/Resources.resw`) aligned 1:1 with English keys, eliminating all PRI263 build warnings, and removed obsolete language strings.
- UI/UX: Aligned selection controls and time pickers in LightSwitch and Settings to the standard upstream PowerToys width (`SettingActionControlMinWidth` = 240px) for consistent, balanced layouts.
- UI/UX: Further refined card brush styling on Mica Alt backdrop inspired by `Locals` (`#80FFFFFF` 50% fill in Light mode, `#0AFFFFFF` in Dark mode with subtle borders), ensuring seamless, natural contrast.
- Build & Tests: 100% test pass rate (186/186 in `Settings.UI.UnitTests`). Complete debug outputs staged in `bin/debug/2.0.10/`.

### 2.0.9

- Version: Bumped Kit to `2.0.9`.
- UI/UX: Overhauled sidebar navigation with standard WinUI 3 `LeftCompact` mode; sidebar smoothly collapses to a 48px compact icon bar and expands on demand.
- UI/UX: Restored default expanded sidebar state aligned with upstream PowerToys behavior, and removed the duplicate collapse icon from the footer.
- UI/UX: Fixed the General Settings button in the footer menu by migrating `GeneralNavigationItem` to `<NavigationView.FooterMenuItems>` and wiring `ShellViewModel` item resolution.
- UI/UX: Modernized visual styling with WinUI 3 + Mica Alt backdrop (referenced from `Locals` design system).
- UI/UX: Refined card and surface brushes on Mica Alt to use soft translucent fills (`#90FFFFFF` in Light mode, `#0DFFFFFF` in Dark mode) and subtle borders (`#1F000000`), eliminating harsh, stark white cards.
- UI/UX: Fixed double-rendering of background and border in `Card.xaml` primitive with `OverlayCornerRadius`.
- Telemetry: Conducted full zero-telemetry audit across Awake and LightSwitch; replaced upstream ETW telemetry providers (`TraceLoggingWrite`) with no-op stubs (`trace.h/cpp`), ensuring zero background telemetry leaks.
- Runtime: Restored worker graceful shutdown with named exit events and PID watchdog to prevent orphan background processes.
- Runtime: Optimized LightSwitch scheduler to cleanly terminate service process when schedule mode is set to Off, and decoupled from upstream PowerDisplay.
- Docs: Published comprehensive, production-grade `PLUGIN_DEVELOPMENT.md` guide at repository root referencing upstream PowerToys and Kit architectures.
- Tests: Maintained 100% test pass rate (186/186 tests passing in `Settings.UI.UnitTests`).
- Build: Staged complete verified debug outputs in `bin/debug/2.0.9/`.

### 2.0.8

- Version: Bumped Kit to `2.0.8`.
- Slimming: Fully removed `Monitor` module from active modules, keeping `Awake` and `LightSwitch` as the focused active module set.
- Runtime: Stabilized LightSwitch service and Awake module interfaces with Kit-isolated storage under `%LOCALAPPDATA%\Kit\`.
- Build: Established version-based build output organization under `bin/debug/2.0.8/`.

### 2.0.7

- Version: Bumped Kit to `2.0.7`.
- Monitor: Kept one-shot manual scans alive during long directory enumeration by emitting hashing progress heartbeats before the final file count is known.
- Monitor: Streamed file and directory enumeration through the scanner, organizer, and installer cleaner so large Downloads folders no longer require full per-directory materialization before work continues.
- Monitor: Range-bounded scan status summaries at the SQLite query layer and shared progress freshness detection between the worker and Settings.
- Monitor: No-progress timeout tracking now resets only after the progress reporter returns, avoiding false worker heartbeats when progress output fails.
- Monitor: Wakes the no-progress timeout watcher during disposal instead of waiting for the next polling sleep.
- Monitor: Hardened manual scan launch arguments by validating Settings-provided scan ids and using Windows command-line quoting rules.
- Monitor: Invalid manual scan ids now write a failed progress snapshot for the requested scan id and return without launching an untracked one-shot worker.
- Monitor: Enabled SQLite WAL journaling with a busy timeout on the scan-status database so the background worker writer and the Settings reader no longer contend, removing the rare status-unavailable flicker during a background scan.
- Monitor: Added a configurable installer-cleanup confidence threshold (50-95%, default 70) in Settings; the worker clamps it into a safe 0.5-0.95 range before matching installers.
- Monitor: Added a non-destructive Preview cleanup action that reports how many installers would be removed and the space they would free without deleting anything, and real cleanup now reports a removed/freed summary.
- Monitor: Extracted the shared file-enumeration helper used by the scanner, organizer, and installer cleaner and centralized the no-progress timeout, removing duplicated logic with no behavior change.
- Monitor: Fixed the Settings status legend clipping the `Warning` and `No data` labels by laying the legend out with a horizontal stack panel so each item keeps its natural width instead of a uniform-cell grid sized to the first item.
- Cleanup: Removed an orphaned PowerDisplay-era Monitor selection view model that no active Settings surface referenced.
- Docs: Updated README, README_zh, changelog, development log, sparse package version, and GPO support marker `SUPPORTED_KIT_2_0_7`.
- Tests: Added regression coverage for Monitor directory-enumeration heartbeats, streaming enumeration, range-bounded status queries, shared progress freshness, progress-timeout ordering, scan-id validation, and version metadata for `2.0.7`.
- Tests: Added coverage for installer-cleanup confidence clamping, dry-run installer preview reporting, and the new Settings confidence/preview card registration.

### 2.0.6

- Version: Bumped Kit to `2.0.6`.
- Monitor: `OrganizeDownloads` now defaults to off, so background and one-shot scans only index the Downloads folder until the user opts in; the explicit Organize action is unchanged.
- Monitor: The background worker now restarts only when a setting it actually consumes changes, so unrelated or duplicate config saves no longer interrupt an in-progress background scan.
- Monitor: Hardened the worker lifetime watcher so a teardown race can no longer raise an unobserved `ObjectDisposedException`.
- Branding: Replaced leftover `aka.ms/PowerToys*` links on Kit's own surfaces (tray documentation menu, Quick Access docs, General elevated-help link, Awake learn-more and CLI help, Light Switch overview/learn-more, and elevated notification help) with the Kit project page.
- Cleanup: Removed stale build output and a leftover native build scratch folder; no tracked files affected.
- Docs: Updated README, README_zh, changelog, development log, sparse package version, and GPO support marker `SUPPORTED_KIT_2_0_6`.
- Tests: Updated version metadata, Monitor default, and GPO support-marker coverage for `2.0.6`.

### 2.0.5

- Version: Bumped Kit to `2.0.5`.
- UI: Aligned General settings with the newer PowerToys-main layout by grouping Run at startup and administrator state under `Startup & permissions`.
- UI: Kept Appearance & behavior focused on language, theme, system tray, and Quick Access settings, including the upstream system-tray expander icon.
- Docs: Updated README, README_zh, changelog, development log, sparse package version, and GPO support marker `SUPPORTED_KIT_2_0_5`.
- Tests: Updated static General page and version metadata coverage for the new layout and version.

### 2.0.4

- Version: Bumped Kit to `2.0.4`.
- UI: Aligned Settings startup, refresh, empty-search fallback, and Dashboard deep-link routing with the PowerToys-main Dashboard-first framework behavior.
- UI: Kept the `Overview` deep link mapped to General settings so existing Quick Access update routing continues to open the update section.
- Slimming: Removed disabled updater install/download resource strings that no longer have visible Kit UI or active installer behavior.
- Docs: Updated README, README_zh, changelog, development log, sparse package version, and GPO support marker `SUPPORTED_KIT_2_0_4`.
- Tests: Added static regression coverage for Dashboard-as-default Settings home and disabled updater install/download resource cleanup.

### 2.0.3

- Version: Bumped Kit to `2.0.3`.
- Review: Rechecked Kit's runner, Settings, common build/package, sparse package identity, and policy surfaces against the local PowerToys-main framework baseline.
- Runtime: Monitor manual scan progress now completes when the worker completion event is signaled even if the progress JSON cannot be read.
- Runtime: Monitor background scans no longer signal the manual scan completion event, preventing Settings from treating background completion as a manual scan result.
- Runtime: Monitor installer cleanup now keeps the highest-confidence installed-software match for each installer instead of reserving files by enumeration order.
- UI: Monitor VCP capability cache comparison now includes value metadata so color preset changes refresh Settings correctly.
- Docs: Updated README, README_zh, changelog, sparse package version, and GPO support marker `SUPPORTED_KIT_2_0_3`.

### 2.0.2

- Version: Bumped Kit to `2.0.2`.
- Runtime: Removed PowerDisplay from the active plugin/module surface, including runner loading, solution entries, Settings navigation, Quick Access routing, GPO projection, Settings serialization, resources, assets, and module source.
- Runtime: The active module set is now `Awake`, `Light Switch`, and `Monitor`.
- Runtime: Synced Awake and LightSwitch with the local PowerToys-main module shape while preserving Kit-only storage, IPC names, telemetry-disabled trace hooks, and updater boundaries.
- Runtime: LightSwitch now uses Kit-named toggle, manual-override, and service-stop events, stops the scheduler service when schedule mode switches to `Off`, and keeps the toggle hotkey from relaunching the scheduler process.
- Slimming: Removed the LightSwitch-to-PowerDisplay profile bridge and disabled Force Light/Force Dark custom-action plumbing after removing PowerDisplay.
- Policy: Updated Kit ADMX/ADML support markers to `SUPPORTED_KIT_2_0_2`.
- Tests: Updated static registration and compatibility coverage for the three active modules and the removed PowerDisplay boundary.

### 2.0.1

- Version: Bumped Kit to `2.0.1`.
- Runtime: Light Switch now reports the module as enabled only after its service process is created, so a failed `SearchPathW`/`CreateProcessW` launch no longer leaves the module marked enabled with tracing on.
- Runtime: Light Switch now stops its scheduler service when the schedule mode changes to `Off` instead of restarting it, signalling the service-stop event for a graceful exit before the bounded terminate fallback, and restored the `stop_worker_only`/`stop_service_if_running` lifecycle from disabled comments.
- Runtime: The Light Switch toggle hotkey now toggles the theme directly instead of relaunching a stopped scheduler service, and the now-unused `is_process_running` helper and a dead schedule-mode local were removed.
- Runtime: Quick Access now builds its launcher, coordinator, and Settings dashboard wiring without the unused runner-elevation state; the direct Light Switch and PowerDisplay toggle actions never used it, so the dead field, coordinator property, interface member, and `App.IsElevated` argument were removed.
- Refactor: Reworded the Light Switch hotkey parse error to name the active toggle-theme shortcut instead of the removed force-dark action.
- Tests: Added regression coverage for the Quick Access elevation-state removal, the Light Switch enable-after-launch ordering, the schedule-`Off` service stop, and the toggle-hotkey direct-toggle behavior.
- Refactor: Trimmed Quick Access and Settings serialization to the active four-module surface: `Awake`, `Light Switch`, `Monitor`, and `PowerDisplay`.
- Privacy: Removed managed telemetry sends, telemetry event sources, and `ManagedTelemetry` project references from the managed Settings and Quick Access layer.
- Privacy: Deleted the inactive `ManagedTelemetry` source tree and managed telemetry base file after removing all active project references.
- Privacy: Converted Awake and PowerDisplay native module trace providers into no-op compatibility hooks, matching Light Switch.
- Privacy: Converted LightSwitchService, MonitorModuleInterface, and ModuleTemplate trace sources to no-op runtime hooks and removed their telemetry include paths or `EtwTrace` references.
- Privacy: Removed the remaining `TraceBase` inheritance and telemetry include paths from active native module-interface trace headers and projects.
- Privacy: Removed the remaining no-op managed telemetry calls and event source classes from Awake and PowerDisplay.
- Privacy: Removed PowerDisplay's settings telemetry IPC event and module-interface signaling path after deleting the runner settings telemetry worker.
- Build: Active outputs now remove stale `PowerToys.ManagedTelemetry` and TraceEvent support binaries left by old build graphs.
- Slimming: Pruned `Kit.Interop` WinRT and shared IPC constants to Kit's active runtime surface, removing inactive PowerToys Run, FancyZones, Advanced Paste, CmdPal, Keyboard Manager, Mouse utilities, preview, Hosts, Workspaces, and telemetry event names.
- Runtime: Renamed the active Settings termination WinRT projection from `PowerToysRunnerTerminateSettingsEvent` to `KitRunnerTerminateSettingsEvent` while keeping the underlying Kit named event unchanged.
- Slimming: Deleted the inactive AdvancedPaste-only `LanguageModelProvider` source tree and removed its AI provider package pins, provider UI metadata/helpers, non-serialized AI enum helpers, stale Foundry Local UI string, and stale `OpenAI` third-party notice entry while preserving historical settings serialization models.
- UI: Removed Shortcut Conflict window special cases for inactive AdvancedPaste, Mouse Without Borders, Peek, and PowerToys Run settings while keeping the generic active-module conflict workflow.
- UI: Narrowed `SettingsFactory` to explicit Quick Access, LightSwitch, and PowerDisplay hotkey settings, deleting broad `IHotkeyConfig` reflection discovery and unused factory APIs from the shortcut-conflict path.
- UI: Removed the inactive MouseUtils conflict special branch from `PageViewModelBase`, so active Settings pages use the same module-name conflict path.
- Build: Replaced stale Settings package-reference comments that cited inactive CmdPal, Mouse Without Borders, and Advanced Paste with current dependency-alignment notes for the active Settings runtime closure.
- Slimming: Removed the unused Registry Preview-only `SkiaSharp.Views.WinUI` central package pin and stale third-party notice entry after confirming no Kit project references it.
- Slimming: Removed the unused Command Palette extension central package pin after confirming no Kit project references `Microsoft.CommandPalette.Extensions`.
- Slimming: Removed the unused Command Palette Adaptive Cards central package pins and stale AdaptiveCards third-party notice entries after confirming no Kit project references `AdaptiveCards.ObjectModel.WinUI3`, `AdaptiveCards.Rendering.WinUI3`, `AdaptiveCards.Templating`, or `Microsoft.Bot.AdaptiveExpressions.Core`.
- Slimming: Removed the unused Command Palette WinGet interop central package pin after confirming no Kit project references `Microsoft.WindowsPackageManager.ComInterop`.
- Slimming: Removed the unused AdvancedPaste Markdown conversion central package pins and stale ReverseMarkdown third-party notice entry after confirming no Kit project references `HtmlAgilityPack` or `ReverseMarkdown`.
- Slimming: Removed the unused PowerToys Run central package pins and stale PowerToys Run Mages third-party notice section after confirming no Kit project references `hyjiacan.pinyin4net`, `Mages`, or `UnitsNet`.
- Slimming: Removed stale PowerToys Run Wox/Window Walker and Registry Preview HexBox utility notice sections after confirming the local PowerToys-main reference uses them only for deleted Launcher/CmdPal and Registry Preview paths.
- Slimming: Removed the unused PreviewPane STL and PowerAccent central package pins after confirming no Kit project references `HelixToolkit`, `HelixToolkit.Core.Wpf`, or `UnicodeInformation`.
- Slimming: Removed the unused Command Palette toolkit and host central package pins and stale ToolGood.Words.Pinyin third-party notice section after confirming no Kit project references `Shmuelie.WinRTServer` or `ToolGood.Words.Pinyin`.
- Slimming: Removed the deleted-module-only central package pins for DSC, Workspaces/FancyZones, Peek, and PowerToys Run OneNote after confirming no Kit project references `ModernWpfUI`, `NJsonSchema`, `ScipBe.Common.Office.OneNote`, or `SharpCompress`.
- Slimming: Removed the deleted-utility central package pins for Hosts, Registry Preview, PowerToys Run, PowerAccent, and RTF conversion paths after confirming no Kit project references `CommunityToolkit.WinUI.Collections`, `CommunityToolkit.WinUI.UI.Controls.DataGrid`, `ControlzEx`, `Interop.Microsoft.Office.Interop.OneNote`, `LazyCache`, `Microsoft.Toolkit.Uwp.Notifications`, `RtfPipe`, or `WPF-UI`.
- Slimming: Removed the deleted Launcher, AI, and CmdPal central package pins after confirming no Kit project references `Microsoft.Graphics.Win2D`, `Microsoft.WindowsAppSDK.AI`, `NLog`, `NLog.Extensions.Logging`, `NLog.Schema`, `System.ClientModel`, `System.Numerics.Tensors`, or `WyHash`; `Microsoft.Data.Sqlite` remains for Monitor scan status storage, and the stale CmdPal WyHash third-party notice section was removed.
- Slimming: Deleted inactive CmdPal Calculator and File Explorer/Peek shared assets after confirming `PowerToys-main` only uses `CalculatorEngineCommon`, `FilePreviewCommon`, Monaco assets, `modulesRegistry.h`, and shell-extension registration helpers from deleted CmdPal, PreviewPane, Peek, installer, or Registry Preview paths; the unused `UTF.Unknown` package pin, stale NOTICE sections, File Explorer logger constants, and stale Awake launcher logger name were removed with them.
- Slimming: Deleted the legacy sibling Settings asset tree and inactive Settings models, source files, unit tests, assets, icons, controls, converters, and OOBE view models instead of hiding them behind project exclusions.
- Policy: Trimmed GPOWrapper and Settings GPO helper policy surface to active modules plus retained startup, update, and diagnostics policy readers.
- Policy: Trimmed ADMX/ADML policy assets to the same Kit 2.0.1 active policy surface.
- Runtime: Removed the upstream BugReportTool source and runner, tray, General, and Quick Access launch paths so Kit no longer collects inactive PowerToys module state.
- Build: Deleted the inactive standalone module_loader utility and orphaned CmdPal version props until Command Palette becomes an active Kit module.
- UI: Quick Access now uses the current WinUI SystemBackdrop API, clearing deprecated WinUIEx backdrop build warnings.
- UI: Renamed the Quick Access window title from the upstream `PowerToys Quick Access (Preview)` label to `Kit Quick Access`.
- Refactor: Reworded shared module-interface and settings-dispatch comments so runtime code no longer documents inactive AdvancedPaste or PowerToys Run special cases as current behavior.
- Refactor: Removed stale Color Picker, ImageResizer, and PowerRename third-party notice sections after confirming those deleted utility sources are not shipped by Kit.
- Refactor: Reworded PowerDisplay, Light Switch, and runner comments/logs so active runtime code no longer describes inactive CmdPal, PowerToys Runner, or telemetry behavior as current Kit behavior.
- Build: Trimmed the active sparse package manifest to the retained Settings identity entry and removed deleted PowerOCR, ImageResizer, and Command Palette app identities.
- Build: Aligned the checked-in sparse package manifest version with Kit `2.0.1`, removed stale CmdPal signing-helper defaults, kept local signing examples on Kit paths, and made signing helpers fail when no package is signed.
- Build: Local sparse package re-registration now uses the publisher-adjusted `.user/PowerToysSparse.AppxManifest.xml` generated by the package helper instead of asking developers to register the checked-in manifest directly.
- Build: Hardened signing helpers with Windows SDK `signtool` discovery, current-user certificate trust by default, opt-in machine root trust, and sparse-package-only signing unless explicit targets or all packages are requested.
- Build: Updated the fast build essentials helper so it builds Quick Access along with the runner and Settings, matching the UI executables that `Kit.exe` launches at runtime.
- Build: Hardened local build helpers so MSBuild arguments stay array-based, Visual Studio environment imports cache the resolved MSBuild path and normalize `PATH`, and local builds skip CopyOnWrite/RunVSTest SDK resolver imports by default.
- Refactor: Pruned inactive FancyZones, Hosts, Workspaces, PowerRename, Command Palette, and Screen Ruler launch targets from `UITestAutomation`; the harness now targets Kit install roots, `Kit.exe`, Kit Settings, and the four active module executables.
- Runtime: PowerDisplay runner IPC launches now bypass standalone AppInstance redirection while normal user launches keep single-instance behavior, and Settings deep links launch `Kit.exe`.
- Runtime: PowerDisplay toggles now always use the runner-owned `kit_power_display_` named pipe instead of spawning a no-argument standalone instance, buffer early pipe messages until the WinUI window exists, and retry once after restarting the owned IPC pipe when writes fail.
- Runtime: Common and PowerDisplay Settings deep links now launch only `Kit.exe`; Kit no longer falls back to an installed upstream `PowerToys.exe` from Settings or module settings links.
- Refactor: Narrowed `ModuleHelper` enabled-state, icon, label, and IPC/settings module-key behavior to the active Kit modules plus General settings while preserving historical module-key mappings only in compatibility DTOs.
- Tests: Kit UI automation cleanup is path-scoped to the current Kit output or install root, so active-module executable names such as `PowerToys.Settings.exe` no longer cause global process kills against an installed official PowerToys build.
- Build: `.slnf` local builds now honor `-RestoreOnly`, build-script default-property detection respects `/property:` overrides, direct package-signing entry points can opt into `-RequireMachineRoot`, and the shared native `version.vcxproj` uses `/FS` to avoid `Version.pdb` write races.
- Runtime: PowerDisplay pipe startup now treats `ERROR_PIPE_CONNECTED` as an already-connected client, module teardown waits for the runner-owned child process stop path to run, and standalone activation redirects use a bounded COM wait instead of an infinite wait.
- Slimming: Removed remaining inactive Keyboard Manager, File Explorer add-ons, Mouse utilities, Screen Ruler, Peek, Workspaces, and Hosts Settings resource strings that were no longer referenced by active Kit pages.
- Runtime: Settings deep links now use a Kit-only install resolver; the upstream-compatible `PowerToys.exe` resolver remains separated for copied-module compatibility helpers but is not used by Kit Settings links.
- Runtime: Runner now honors the `enable_quick_access` general setting instead of forcing Quick Access off, and periodic update toasts now respect the Settings notification toggle.
- Runtime: Quick Access rolls a module toggle back when the runner IPC update fails, keeping the UI state aligned with the actual module state.
- Runtime: Awake module destruction now signals the child process, waits for shutdown, uses a bounded terminate fallback when the signal path fails, and closes process/thread handles before the module interface is deleted.
- Slimming: Removed the inactive CmdPal package-state probe from Settings compatibility models and deleted the remaining inactive Settings resource strings plus unused VariantAssignment package pins.
- Slimming: Removed remaining inactive File Explorer Preview, Shortcut Guide activation, Screen Ruler, and ZoomIt picker resource strings from the active Settings resource file.
- Build: XAML search index generation now excludes `SearchResultsPage` and `ShortcutConflictWindow`, so generated Settings search data only points at navigable Settings pages.
- Runtime: Settings launch failures now clear the launch-in-progress guard before returning, so a missing or failed Settings process does not block later open attempts.
- Runtime: Settings launch now atomically claims the launch-in-progress guard before creating the launcher thread, keeps it held until runner/settings IPC has started and the Settings process ID is registered, and terminates a created Settings child if token or IPC setup cannot continue.
- Runtime: LightSwitch now signals a named service-stop event before its bounded terminate fallback and closes all module-owned event handles during module destruction.
- Slimming: Removed disabled LightSwitch Force Light/Force Dark UI comments, custom-action plumbing, and unused force-mode event handles so the module exposes only the active toggle path.
- Slimming: Settings command-line `set`/`get` resolution now allowlists only General plus the active `Awake`, `LightSwitch`, `Monitor`, and `PowerDisplay` settings modules, and inactive enabled-state keys such as Mouse Without Borders are rejected.
- Runtime: Light Switch and PowerDisplay are now explicit default-enabled active modules in `EnabledModules`, while Monitor remains default-off until the user enables it.
- Tests: Added regression coverage for the PowerDisplay pipe early-connect path, synchronous process-manager stop, bounded redirect wait, Kit-only deep-link resolver, richer UI automation cleanup result reporting, and the expanded inactive resource cleanup.
- Tests: Added regression coverage for Quick Access settings/IPC rollback, update-toast notification gating, Awake shutdown cleanup, CmdPal package-probe removal, sparse package helper output, signing helper defaults, inactive resource cleanup, search-index page exclusions, Settings launch guard cleanup and IPC setup failure cleanup, Settings command-line active-module allowlisting, LightSwitch service-stop lifecycle, disabled force-mode removal, and unused package pin removal.
- Docs: Updated the first-plugin development note to name all four active modules, including `PowerDisplay`.
- Build: XAML search index builder no longer carries inactive upstream module icon and panel fallbacks; active page icons are derived from Settings XAML.
- Runtime: Removed inactive Shortcut Guide Win-key tracking from the runner keyboard hook and module interface.
- Runtime: Removed the no-op keyboard hook window registration after deleting pressed-key timers.
- Privacy: Deleted the inactive settings telemetry worker source and runner project filters.
- Tests: Deleted the inactive Settings UI test project that still targeted removed OOBE and PowerToys surfaces.
- Build: Deleted the inactive DSC source tree and manifest generation script after removing DSC projects from `Kit.slnx`.
- Build: Deleted the DSC-only Settings `setAdditional` command-line entry point after removing DSC generation.
- Slimming: Deleted inactive Settings UI resource strings for removed module pages and OOBE surfaces.
- Runtime: Removed disabled OOBE/SCOOBE launch flag plumbing from the runner and Settings entry point.
- Slimming: Removed unused OOBE/SCOOBE SettingsAPI state helpers, backup rules, residual resources, and XAML styles.
- Slimming: Pruned backup/restore defaults to the active Kit settings surface by deleting inactive Keyboard Manager, FancyZones, Workspaces, PowerToys Run restore rules, and the PowerToys Run plugin fix-up code path.
- Build: Settings and Quick Access now remove stale inactive Settings assets from the shared WinUI output, and Quick Access copies only active Settings icons.
- Tests: Added regression coverage for the deleted legacy Settings asset copy and ADMX/ADML policy assets.
- Tests: Added regression coverage for active-module Quick Access boundaries, deleted inactive settings surfaces, GPO policy trimming, BugReportTool removal, stale output cleanup, telemetry-free managed app projects, active managed modules without telemetry sends, deleted managed telemetry source, active native module no-op trace providers, telemetry-free build targets and headers, ModuleTemplate no-op trace defaults, Awake README telemetry-free documentation, PowerDisplay's removed settings telemetry IPC, the trimmed `Kit.Interop` IPC constant surface, the Kit-named Settings termination projection, deleted AdvancedPaste AI provider source/package/UI/enum helper remnants, removed Shortcut Conflict inactive-module special cases, the explicit SettingsFactory hotkey boundary, the removed inactive MouseUtils page conflict branch, Settings package-reference comment cleanup, Registry Preview-only SkiaSharp package pin removal, Command Palette extension package pin removal, Command Palette Adaptive Cards package pin removal, Command Palette WinGet interop package pin removal, AdvancedPaste Markdown conversion package pin removal, PowerToys Run package pin removal, deleted PowerToys Run and Registry Preview utility notice sections, PreviewPane STL and PowerAccent package pin removal, Command Palette toolkit and host package pin removal, deleted-module package pin removal, deleted-utility package pin removal, deleted Launcher/AI/CmdPal package pin removal, deleted Preview/Peek/CmdPal shared assets, deleted utility NOTICE sections, current Kit runtime wording, and the sparse package active app identity boundary.
- Tests: Added regression coverage for Kit UI-test launch targets, path-scoped cleanup, active-module module keys, common and PowerDisplay `Kit.exe` settings links, PowerDisplay runner IPC single-instancing, early pipe-message buffering, pipe-write retry, and build/signing helper stability defaults.

### 1.2.0

- Version: Bumped Kit to `1.2.0`.
- Updates: Hardened the check-only Kit release scheduler so future-dated last-check values trigger a fresh check instead of causing a tight background loop.
- Docs: Kept README version metadata and changelog release notes aligned with the source version.
- Tests: Updated version metadata coverage for the README-to-changelog documentation split.

### 1.1.6

- General: Restored the PowerToys-main-style version/update section at the top of General while keeping Kit's updater boundary check-only.
- General: Moved update result messaging below the version/update expander so the in-progress "Checking for updates" row follows the upstream layout.
- General: Removed the bottom About card because the version is already shown in the update section.
- Updates: Kept Kit release links on `https://github.com/guijianchou/Kit/releases` and kept automatic download/install actions hidden.
- Tests: Updated version metadata coverage for `1.1.6` and added regression checks for the cleaned General update/About layout.

### 1.1.5

- Updates: Reworked release checking back onto the upstream `UpdateState.json` boundary: the runner checks GitHub and writes state, while Settings watches/reloads that state.
- Settings: Kept manual checks in "Checking for updates" until the watched update-state file reports a newer result or the request times out, preventing cached update state from replacing an in-flight check.
- Settings: Disabled repeated Check for updates clicks while a check is running and kept the release link visible only when a newer release is available.
- Build: Made the shared update-state storage compile cleanly in the runner without pulling in the full updater project.
- Tests: Added regression coverage for the upstream-style update-state boundary, cached-state race protection, and `1.1.5` README/version/development-log metadata.

### 1.1.4

- Updates: Forced GitHub release checks to bypass HTTP cache so offline manual checks cannot reuse stale cached responses and report "up to date".
- Settings: Prevented stale cached "up to date" state from replacing an in-flight manual check result.
- Tests: Added regression coverage for no-cache release checks and `1.1.4` README/version/development-log metadata.

### 1.1.3

- General: Added an About GitHub repository link and a manual check-for-updates entry point aligned with the version text.
- Updates: Added a check-only GitHub release check against `https://github.com/guijianchou/Kit/releases`, with a daily background check and toast only when a newer release is available.
- Updates: Kept Kit's updater boundary check-only; it does not automatically download, install, or launch an updater.
- Settings: Increased the About version and repository text size from caption text to body text.
- Tests: Added regression coverage for the Kit release-check IPC path, About feedback state, and `1.1.3` README/version metadata.

### 1.1.2

- Startup: Reduced startup and first-frame work by reusing the already-loaded general settings object for initial module enablement instead of reading settings twice.
- Startup: Removed inactive OOBE/SCOOBE version-state reads and writes from Kit runner startup.
- Tray: Stopped reading `UpdateState.json` during tray initialization while keeping the update-badge API available for any future explicit updater-state integration.
- Settings: Deferred General page diagnostic cleanup, backup dry-run refresh, and search-index construction until after the first frame.
- Home: Hid Monitor's status-only activation rows from the Home Shortcuts card so Monitor no longer appears as a shortcut-only module, while it remains available in the module list, Settings page, and Quick Access settings fallback.
- Tests: Added regression coverage for the startup/load optimization boundary, Monitor Home Shortcuts filtering, and updated version metadata checks for `1.1.2`.

### 1.1.1

- Build: Aligned the Kit Settings/Common UI build layer with the local PowerToys-main .NET 10 baseline, including shared CsWinRT target framework, Quick Access, Settings UI Controls, Common UI Controls, UITestAutomation, and central package pins.
- Build scripts and developer docs now reference the .NET 10 target framework for Settings publishing and PowerToys Run plugin checklist guidance.
- Settings: Added regression coverage so the .NET 10 build layer, README version metadata, and Kit's disabled updater/telemetry boundaries do not silently drift.
- Updater boundary: Kit keeps system tray update-badge rendering for an existing Kit update state, but automatic update checks, downloads, update launches, and telemetry remain disabled.

### 1.1.0

- Imported PowerDisplay into the active Kit module set with runner loading, solution build entries, Settings navigation, Dashboard metadata, Quick Access actions, serialization, and LightSwitch profile routing.
- Settings: Multiple UI and usability improvements across different utilities.
- General: Streamlined default module states so new installations start with a lighter initial experience.
- System tray icon: Updated the monochrome PowerToys system tray icon and retained update-badge rendering for an existing Kit update state; automatic update checks and downloads remain disabled.
- PowerDisplay now uses Kit app-data paths and Kit-prefixed runtime events so it does not share state or named events with an installed official PowerToys build.

### 1.0.4

- Monitor Scan Now now follows worker-reported progress from `%LOCALAPPDATA%\Kit\Monitor\scan-progress.json` and the named scan-completed event instead of relying on a Settings-local progress timer.
- Monitor clears stale manual-scan progress before each Scan Now request so the Settings page cannot reuse an old completed or temporary progress state.
- Monitor worker writes progress snapshots from the scan pipeline, including phase, processed/total file counts, completion time, and final record count.
- Monitor module interface now resolves the worker from the module output directory and falls back to `dotnet.exe "PowerToys.Monitor.dll"` when the Debug output has no apphost `PowerToys.Monitor.exe`.
- Added regression coverage for Monitor progress file reporting, Settings progress consumption, and the module-interface worker launch fallback.

### 1.0.3

- Release builds prune native link artifacts (`*.lib`, `*.exp`, and static-library analysis markers) from the runtime output after `Kit.exe` builds.
- Release builds remove non-English runtime satellite folders and inactive AI model-provider artifacts from the active Kit output, matching the managed satellite trim.
- Added `tools\build\clean-stale-versions.ps1` for explicit cleanup of old versioned output folders while preserving the active version, `Debug`, and `Release`.
- Added `tools\build\verify-runtime-artifacts.ps1` to check versioned or `Release` outputs for link artifacts, PDBs, Foundry assets, and non-English locale folders.
- Removed unused WPF/WinForms dependencies from `Common.UI` so Settings and Quick Access do not pull WPF runtime assemblies through that shared library.
- Deleted inactive Settings module source/XAML files instead of keeping them hidden behind `Compile Remove` and `Page Remove` rules.
- Trimmed inactive common, DSC, and unused Awake service projects from `Kit.slnx` while keeping `Common.Search` because Settings search still uses it.
- Quick Access now opens a module's Settings page when a visible tile has no direct launcher action, including Monitor.

---

## 中文

## 更新日志

### 3.8.4（2026-12-03）

- **审计风险纠正（12 月 4 日 Debug 修订）**：区分 Windows 事件等级与审计风险，联合校验提供者、日志和事件编号，分开不同应用或服务故障。AI 审核与历史加载不再把普通崩溃、Search 错误自动抬成 High，也不再把 Hyper-V 事件 15 当作磁盘损坏。保留确认的严重影响及未审核的本地故障证据；旧风险策略报告提示重新审计，不作为现行完整审核证明。

- **NetMap MTR：**最多同时运行八个 ICMP 探针，已完成的跳立即按 TTL 顺序回填，前面的静默跳不再阻塞下游路径和地图更新。保留 24 跳上限、单探针 1500 ms 超时、累计统计及单轮采样；到达较近目标后取消并等待更高 TTL 探针退出，尚未完成的行不计入丢包。
- **AI 扫描调度：**在配置允许的宿主 worker 之间平衡独立证据组，同时保留同来源事件、相近发生时间及已知跨来源问题的共同上下文。完整压缩记录和证据编号不变，保留任务期限、取消及来源校验，并记录计划并发上限与实际排队/活动数量。模型与推理档位保持用户配置，Codex 原生委派仍关闭。
- **策略与维护：**运行时安全审计 `AGENTS.md` 模板升级到 v5，明确 worker 的证据边界及精简的有效发现要求；仅迁移精确匹配的内置默认版本，保留自定义策略。开发指引补充扫描耗时诊断、关联证据分片边界及 NetMap 取消/统计检查。
- **性能限制：**关联密集的证据仍可能需要单个 worker 分析。AI 扫描速度取决于可独立处理的证据组和模型延迟，并行调度不保证每次扫描都提速。

### 3.8.3（2026-12-01）

- **加载优化跟进：**AI Hub 的历史日历、目录摘要按使用创建，批量发布恢复的问题列表，输入空闲后才预热未访问的分析标签。UDPtest 返回时先呈现保留的行，再应用隐藏期间的测量和刷新图表。
- **WinGet 状态：**服务就绪状态与软件操作进度分离；检查、下载和安装期间顶部保持“就绪”，操作区域继续显示进度和取消入口。
- **AI 完成收尾：**原生请求在路由截止前成功完成时，提供一次有上限的收尾宽限；保留用户取消、任务总期限、结果校验与进程清理。补充完成、退出、管道排空、校验和清理耗时。
- **诊断：**共享读取运行中的产品日志，单文件读取失败不再终止汇总，并统计首次/再次导航和加载阶段。异常计数改为后台有界导出，保留少量业务调用帧；诊断归档排除请求内容和凭据。
- 常规设置在 AI 配置就绪后创建编辑控件，待布局稳定再显示。备份文件名、来源、时间和设置比较结果共用一次后台读取。
- AI Hub 首次进入审计标签时读取历史。历史文件未变更时，切换日期可复用已解析的记录。读取失败时保留报告、发现项和统计，并允许重试原选日期。保存扫描后直接用本次保留的记录计算统计。
- WinGet 在已连接且空闲时每五秒读取一次状态，执行操作或恢复期间每秒读取一次。返回页面或收到命令确认后立即刷新。
- 设置日志细分了主窗口导航界面的 XAML 初始化、Home 的构造与绑定，以及首次打开 LightSwitch 时的配置读取和 XAML 加载耗时。

### 3.8.2（2026-11-30）

- **设置与首页复用：** 关闭到托盘时保留 Settings 及已访问页面，真实退出仍保存设置并释放资源。关闭 Quick Access 时托盘单击立即打开设置，Quick Access 页面跳转优先使用既有 IPC。Home 共享近期直连/代理观测与在途请求，返回时保留 Quick Access 图标的已解码像素，不再逐个清空重载。
- **AI Hub 加载：** 从页面构造中移除同步浏览器配置目录扫描，延后较重的标签内容创建并在创建后保留，仅在需要预览时解析策略 Markdown。切页保留运行中的分析、草稿和滚动位置，隐藏期间合并显示更新。
- **WinGet 就绪状态：** 区分“检测完成但版本号未知”和“仍在检测”，修复快速切页后未立即刷新状态的问题；成功的可用性检测在有限时间内复用，失败或过期后仍可恢复检测。
- **加载稳定性：** NetMap 后台加载和投影地图数据，UI 分批构建几何，隐藏时保持测量会话。Localserver 分批追赶日志、初始目录加载成功后再允许编辑，UDP 保留隐藏期间的历史。减少重复本地化与外观处理，同时保留动态内容、语言/字体即时切换和主题更新。

### 3.8.1（2026-11-29）

- **界面微调**：AI Usage 的 Recent Codex calls 移至 Session activity 上方；WinGet 移除操作卡循环脉冲与未知进度动画，保留真实百分比，未知时静态展示阶段和下载字节，通过半透明 Mica 卡片和选中／状态色呈现层次。周报图像页眉只展示基本系统信息，右侧按现有审计扣分规则显示稳定性评分；覆盖不足或缺少完整复核时不评分。
- **托盘主题刷新恢复**：Explorer 接受图标后才记录已应用主题；更新失败时重新添加图标并有界重试，避免后续同主题通知被错误跳过。继续按任务栏系统主题选色，保留原有黑白图标资源。
- **简化 AI 报告入口**：审计统一使用“更新 AI 报告”处理当前证据；点击“周报”自动采集并分析最近七天 Full 报告，可参考最近七天内结束的最新完整审计，保留原扫描的 2 天、7 天或 30 天窗口。移除周报顶栏选项，进度、取消和重试保留在正文。基本环境摘要自动换行，标题区域和 PNG 随内容增高，避免右侧越界；完整环境信息保留在 Markdown 报告中。

### 3.8.0（2026-11-28）

合并 3.6.8 之后的全部更新，包括此前暂列在未发布 3.6.9 条目中的改动。

- **Critical/Error 风险下限**：Windows Critical（1 级）和 Error（2 级）证据在本地规则及最终 AI 评估中至少为 High。AI 可以解释或合并事件，但不能降级或静默剔除，遗漏的高风险证据继续显示；主引用和关联引用均需校验。摘要优先展示 Critical，避免被大量重复 Error 挤出，同时保留 AI 对警告/信息事件的纠偏能力。历史记录有可信事件等级或精确匹配的七天原始快照时，可直接恢复风险下限而无需再次调用模型；不拿错配历史证据推断。汇总文案按本次扫描实际覆盖与风险表述。
- **独立七天周报**：周报与审计 Full Scan 拆分，拥有独立服务、进度、取消和分模式缓存。Fast 复用已保存的完整七天 Scan，不采集、不新增 AI 调用；Full 独立采集本期七天 System/Application/Setup 的 1–4 级事件，不读 Security，并按当前 AI Service 的模型、effort 和上下文配置分析，已有 Scan 仅作为参考。上期对比只用匹配的已有报告；失败、部分完成、降级、备用模型或配置已变化的结果不能覆盖完整报告。移除月报入口，保留旧文档兼容。
- **基于证据的稳定性评估**：对内核/电源故障、硬件/显示/存储错误、睡眠唤醒、服务/更新变更和警告噪音给出计数与覆盖限制。归并 41/6008 关机证据，按进程/模块/异常码/偏移聚合应用崩溃，区分 NTFS 健康通知与故障。突出本周评级、趋势、新出现的问题、优先处置和盲区；缺失覆盖或基线截断保持未知，不写成健康零值。新增可在周报策略页维护的双语 `AGENTS.md` 模板，并保留自定义策略。
- **Markdown 与 Mica 展示**：先保存同批证据的中英文 Markdown，再渲染对应 PNG 总板，包含每日图表、掉电/睡眠时间线、崩溃对比和告警热力图。报告随界面/系统语言展示并共享同一证据版本；标题栏、操作区、图像页眉和页脚统一浅色/深色配色，透明间隔呈现 Mica。近期输入未变时复用报告与图像，主动更新 Full 才重新采集并分析。
- **报告生成可见反馈**：生成过程中不再展示空白正文，改为动画进度、当前采集/分析/渲染阶段和已用时间；取消、失败与重试状态可见，更新期间保留上一份预览。切页或后台完成后，Full scan 按钮正确恢复强调色与实际禁用状态。
- **30 天保留与 AI Usage**：审计报告、分析历史、Scan 快照和 AI Usage 从存储中实际剔除过期数据。AI Usage 每次打开默认显示本机当日数据，正确处理夏令时日期边界。加强周期选中项、Active 指示和运行中会话卡片的边框，并让背景填满圆角描边下方，消除明暗主题下的发白、发虚边缘。
- **更安全的临时清理**：在缩略图和 DirectX 着色器缓存基础上，增加明确的临时编译产物、用户 Windows Internet 缓存叶目录及 ccache/sccache 专用缓存。通用 Temp 保留源码、未知内容与项目目录；执行前再次核对范围，继续保留文件年龄、占用、凭据/配置保护及操作确认。管理员管理的 Windows Update、Defender 与传递优化存储仍排除在外。
- **WinGet 确认窗与进度**：软件确认窗改用跟随主题的连续 Acrylic 半透明材质；捕获原生控制台进度，展示下载量及已报告的百分比，区分下载、安装和结果核对阶段。安装器不提供百分比时使用持续进度反馈，进度解析不决定操作成功与否；保留原生安装器、UAC 和取消行为。
- **NetMap 对齐**：宽屏及上下堆叠布局中对齐 MTR 链路与地图表面，节点列表填满标题以下空间并内部滚动，覆盖空列表、少量节点与长链路。
- **回归工具**：补充周报证据、双语、保留周期、清理边界、WinGet 进度及审计风险下限的测试。UI 冒烟测试主动生成的异常与生产 crash 日志隔离，测试后逐字节恢复原始日志。

### 3.6.8（2026-11-27）

合并自 3.6.3 发布后，在 3.6.4–3.6.8 开发期间完成的更新。

- **审计时段与报告入口：**选择 2D、7D 或 30D 自动加载证据，复用已覆盖区间，仅补采缺失范围。报告统一使用生成、查看、更新或重试入口，移除独立的重新生成与补全所选时段按钮；审计状态、时段处理、问题与报告展示拆分为独立组件。
- **完整扫描链路：**Full scan 重新读取整个选定时段，再通过共享服务调用当前 AI 模型；采集与分析共用计时和取消操作，完整 AI 结果返回后才标记流程完成。AI 不可用或没有证据时明确说明，日志分别记录采集窗口、读取/复用数量与最终 AI 结果。
- **可靠的报告替换：**完整 AI 复核替换其覆盖证据的旧判定，包括降低严重程度和排除误报。模型或相关配置变化会使分析缓存失效；报告记录成功产出结果的模型/路由，备用或混合结果不充当主模型完整分析缓存。同次扫描的待分析历史由最终结果替换，保留未覆盖证据及其他日期；部分完成、失败或取消时保留上次完整报告。
- **审计分批与时间预算：**完全相同的重复事件合组，保留每次发生时间与原始证据引用；每批最多 64 组，并受输入大小限制，减少重复整改文本。单路由预算为 900 秒，整体任务为 1,800 秒；本地路由超时不再悄悄将慢速主模型切换为备用模型，符合条件的端点故障仍可使用已配置的备用路由。保留所选模型、推理强度、上下文配置与服务并发。
- **可执行的整改建议与周期报告：**新旧问题均提供按来源组件匹配的检查、条件处理、影响与恢复说明、结果验证。周报/月报先展示全局总览、覆盖缺口、重复问题与优先行动，再按需加载完整发现；保留归档覆盖信息，不比较证据口径不同的分数。
- **扩展系统诊断与文件保护：**新增建议型系统分析，综合有界存储摘要、CPU/内存样本、启动项统计及已有审计证据。文件操作仍单独审核和确认，扫描、AI 输出校验与执行各阶段均保护文档、凭据及配置。
- **原生分析工具限制：**同时关闭功能开关与 native 模型目录中的工具能力，避免模型级 code mode 重新引入执行器、输入或目标管理工具；保留推理配置与宿主输出验证。
- **NetMap 与 AI Usage：**地图增加离线地理细节、国家/城市标注、距离标尺和直接导航；AI Usage 指标采用主题自适应区分色，改善信息层级与窄窗口布局。
- **验证：**x64 Debug 构建零警告、零错误；729 项 AI Hub 核心测试、460 项 Settings 测试及中英文 WinUI 检查通过。真实 7D 审计通过 Astra/Main 重新分析全部 292 条事件，未降级，27 项发现均有整改计划；`max` 强度下耗时 12 分 24 秒，大范围审计仍有明显等待成本。真实 Windows 日志验证了 2D/7D/30D 的区间复用；实际周期按钮自动化仍受窗口绑定错误限制。

### 3.6.3（2026-11-26）

- 将主页右上角 `Kit Update` 整体下移使 `Last checked` 与左侧简介行（`Monitor your system...`）基线齐平，并重构更新图标为跟随系统强调色与语义徽章体系的柔和半透明描边徽章，统一浅色、深色与高对比度整体配色。
- 修复系统托盘单色自适应图标（`PowerToysWhite.ico` / `PowerToysDark.ico`）未跟随 Windows 系统主题切换的问题：消除与 `LightSwitchService` 的启动竞态、在托盘主 UI 线程响应 `WM_SETTINGCHANGE`/`WM_THEMECHANGED`/`WM_DPICHANGED`、按任务栏 DPI 加载独立图标句柄并修复 `ThemeListener` 事件句柄泄漏。
- 升级 AI Hub 系统优化策略与扫描性能（`AGENTS.md` v5）：Downloads 未匹配已知扩展名的散文件（≥10 分钟未改）支持 AI 兜底归类或自动归入 `Downloads\Others`；`%TEMP%` 残留与现代 Windows 缓存目录（新增 `pnpm-cache`、`go-build`、`Yarn\Cache`、`Cargo` 包缓存、`LocalLow\NVIDIA\PerDriverVersion\DXCache`、`CrashDumps`、`WER`、`uv\cache`、`Gradle`、多配置浏览器与 VS Code 缓存等，≥7 天未改）按语义分桶合并（`BatchSize = 32`），避免扩展名碎片化导致的多批次长耗时与误跳过，同时将文档/凭据扩展名独立隔离；本地预扫与目录占用统计改为并行单遍遍历，消除海量重复符号链接/边车文件检查，并改用 Win32 `CreateFileW(DELETE, 0)` 独占探测避免触发同步杀毒内容扫描；被占用的临时/缓存文件在扫描和执行阶段均自动跳过（`Skipped`），不再导致整次清理失败。

### 3.6.2（2026-11-26）

- 恢复 Settings 标题下方的统一无隔断全宽快速跳转长条，搭配低饱和度柔和分区图标与跟随主题和 Mica 背景由左向右渐淡的透底渐变配色，兼容浅色、深色与高对比度模式。
- 参照 Windows 11 设置首页重构主页右上角无框 `Kit Update` 入口并与左侧 `Home` 标题齐平对齐，实时显示检查状态（`上次检查：...`、检查中、有可用更新、重启更新或异常状态），点击提供反馈并直达设置 → 版本与更新。
- 修复从 Settings 或其他插件返回缓存的 Home 页面时 Quick Access 启用插件图标因 DirectComposition 纹理回收而消失的问题，在重入可视化树与切换主题时重新绑定全新 `BitmapImage`。

### 3.6.1（2026-11-26）

- 基于 Windows 内置 `winsqlite3.dll`（零第三方 SQLite 依赖）持久化 Codex AI 用量历史至 SQLite（Schema v2），完整记录模型来源（Codex 上报 / 配置模型 / 旧日志）、配置模型与上报模型、Thread ID、API 模式、思考强度、上下文窗口、批次/条目数、提示词/输出体量、排队与执行耗时、重试及退出状态，并将升级前未记录模型的历史记录与真实模型统计清晰分离。
- 统一 AI 用量弹窗在概览 / 模型 / 实时活动三页的固定尺寸（消除模型页收缩），将弹出位置调整为靠左侧紧贴 `AI 用量` 标签（`TopEdgeAlignedLeft`），改用通透感更明显的 Thin 亚克力半透明材质与玻璃层次卡片并丰富三页语义配色；同时移除设置页「AI 服务」中与 AI 用量重复的「运行统计」折叠项。
- 修复设置窗口与 Quick Access 启动时的深/浅色主题初始化时序问题。

### 3.6.0（2026-11-26）

- 导航时复用插件页面与视图模型，隐藏页面暂停刷新，AI Service 独立于基础设置加载；修复 UDPtest、Localserver 缓存回访和主题更新。
- 通用设置使用分区标题和独立设置卡片，字号选项与其他外观控件对齐；设置页与 Quick Access 保持字体实时切换。
- 在 Settings 上方增加 AI 会话用量浮层，在 Home 标题栏显示当前版本与更新状态，不主动发起更新检查。
- 全局 AI 策略编辑器与 AI Hub 任务策略选择分离，跨页保留各自草稿，丢弃操作只作用于对应策略。
- AI Hub 增加日志增量分析、关联证据失效处理、问题归并和周报/月报存储；保留覆盖不足提示，原始日志清理后仍保留报告证据。
- 恢复 NetMap 清晰的海陆和海岸线，路线视口与标题自适应窗口，节点详情显示地区、ASN 和测量值；出口 Details 与地图节点卡使用半透明亚克力材质，并保留无透明效果及高对比度回退。
- 补强 Windows CI 测试数量检查，以及 Release 依赖、共享库、版本和发布包内容验证。

### 3.5.11（2026-11-24）

- 深化全程序 Windows 11 Mica 与 WinUI 3 原生视觉体验：将 AI Hub 与 NetMap 中遮挡云母材质的纯色底块重构为半透明语义微染画刷，收敛顶栏与卡片渐变遮罩，为 QuickAccess 浮出窗启用系统级圆角裁剪（`DWMWCP_ROUND`），并统一全程序标签字号、自然字距与大小写规范。
- 清理 AI Hub、NetMap、主页、通用设置与 WinGet 中的 AI 设计残留文案与说教式说明（包括安全审计/空间优化底部边界说明、流程口号条、策略页右侧生效范围说明卡及地图底部大段注释），同步精简中英文资源描述。

### 3.5.10（2026-11-23）

- 修复 AI Hub 扫描完成或恢复历史快照后点击“AI 深度分析”无响应的问题：在 `AuditResult` 中保留本次扫描的原始事件日志快照，并在具备事件证据时正确启用按需深度分析。
- 将 AI Hub 底部的审计活动统计合并至“系统问题概览”卡片，并优化 AI Hub 的风险卡片配色、操作栏层次与 Mica 质感。
- 全面升级 NetMap 与 WinGet 的 UI/UX、三套主题调色（浅色、深色、高对比度）、Mica 表面层次及共享 Fluent 2 GPU 微动效（`KitMotionHelper`）：NetMap 新增直连/代理双色区分、地图经纬网、发光流动路径及目标跳点脉冲，WinGet 优化了三工作区配色、可用版本与来源标签、网格卡片、详情侧栏及弹窗视觉一致性。

### 3.5.9（2026-11-23）

- WinGet 查询更新完成时立即读取最新通知开关，包括查询期间保存的设置；记录通知已提交、关闭、更新未变化或发送失败的原因，便于定位未收到通知的问题。

### 3.5.8（2026-11-23）

- AI Hub 运行详情拆分为批次总览、最新批次活动和有效排队时长；耗时只保留在标题下，隐藏不足一秒的排队记录和重复的本地结果提示。
- 完成卡显示本地规则、AI 发现及合并后数量，保留完整失败诊断并去除重复成功文案。

### 3.5.7（2026-11-23）

- 修复 AI Hub 在 AI 分析仍为 pending 时提前提示审计完成：本地发现先展示并明确提示 AI 仍在运行，完成、部分结果、失败和取消均更新提示并在终态停止计时。
- 审计与优化的运行任务详情直接显示在页面，支持换行和复制；中断的 AI 分析记录为取消，避免误报模型失败。

### 3.5.6（2026-11-23）

- AI Hub 扫描先显示本地规则发现，再随 AI worker 校验完成逐步更新报告；AI 取消或超时时保留本地结果并明确标记未完成。
- Codex 与 Pi 均支持宿主管理的有界分析 worker，可配置服务总并发和单任务并发，公平共享空闲容量，并通过运行、worker、attempt 标识关联诊断。NetMap AI Check 保持单 worker；未启用内核自主委派。
- 降低并发预算后，后续 worker 按新限制准入，已运行的 attempt 可正常结束；取消后停止发布 worker 结果，未完成任务保留节点终态元数据。
- 修复原生响应已在期限内成功，却因请求目录清理跨过截止时间而误报路由超时的问题；清理失败仍阻止备用接续，调用方取消仍具有优先级。

### 3.5.5（2026-11-21）

- 全面重构并统一 Settings 主框架、Quick Access 悬浮面板、Dashboard、General、搜索结果及全部 7 个插件（Awake、Light Switch、Localserver、UDPtest、NetMap、AI Hub、WinGet）的 Windows 11 Mica 与 WinUI 3 Fluent Design 视觉与交互体验。
- 将所有插件的启用开关统一收敛至内容区顶部的标准 `SettingsCard`（含模块图标与策略状态），并将主页 `System overview` 对齐 Windows 11 系统“设备规格”排版（等宽表格数字、单行 Windows 版本与处理器主频显示）。
- 升级 WinGet 与 AI Hub 工作区，引入非模态 `SplitView` 详情抽屉、声明式 XAML 对话框、`SettingsExpander` 折叠设置与多尺寸响应式布局。

### 3.5.4（2026-11-20）

- 改进 AI Hub 窄窗口布局，精简服务状态栏，将运行任务状态固定显示，并可按需查看完整任务详情；优化发现项工作区和响应式详情面板。
- 设置备份会排除 Portable 更新事务文件，恢复旧备份时也会忽略其中的更新缓存。日志清理保留当前版、上一版和近期日志，并保护未知目录及非日志数据。
- 增加更新缓存备份隔离、日志保留以及 AI Hub 布局和任务状态回归覆盖。

### 3.5.3（2026-11-19）

- 新增应用内 Portable 更新：检查 GitHub Release、显示下载进度并支持取消、校验 SHA-256 与包内容，然后重启安装。独立更新程序在替换前备份，失败时回滚，保留用户设置和额外文件；发布包新增文件清单。
- AI Hub Overview 与 Findings 分开呈现，支持分类与风险导航、完整筛选结果、响应式详情和返回时恢复焦点。修复 AI Hub 扫描和 NetMap AI 等待计时器。
- 增加 AI Hub 每周审计报告、系统问题汇总和清单变化摘要，改进审计历史与 AI 任务调度。
- 改进 WinGet 历史筛选和详情、队列状态、安装诊断及服务操作处理。
- 增加 Portable 更新器回归测试，并扩展 Windows CI 中的 AI Hub、WinGet 和设置页检查。

### 3.5.2（2026-11-17）

- 在 [Directory.Build.props](Directory.Build.props) 中关闭解决方案依赖的虚拟项目引用提升（`AddSyntheticProjectReferencesForSolutionDependencies=false`），并在 [Kit.vcxproj](src/runner/Kit.vcxproj) 与 [src/modules/Directory.Build.targets](src/modules/Directory.Build.targets) 中对齐 [src/settings-ui/Directory.Build.targets](src/settings-ui/Directory.Build.targets) 禁用 `IncrementalClean`。修复命令行 `MSBuild Kit.slnx` 将模块服务可执行文件与资源记入 `Kit.vcxproj.FileListAbsolute.txt` 后、再于 Visual Studio 中构建时将 `Kit.WingetService.exe`、`Kit.AIHubWorker.exe`、`Kit.NetMapService.exe`、`Kit.Awake.exe` 等共享运行目录产物误删的问题，同时避免 CLI 构建把 WinUI 重复产物复制到根目录。
- 修复 GitHub Actions Windows CI 干净检出兼容性并扩展流水线门禁（[.github/workflows/windows-ci.yml](.github/workflows/windows-ci.yml)、[BuildCompatibility.cs](src/settings-ui/Settings.UI.UnitTests/ViewModelTests/BuildCompatibility.cs)）：无 `Source/` 参考目录时回退校验当前仓库 `.NET 10+` 与包版本固定项，升级工作流动作至 Node 24（`checkout@v7`、`setup-msbuild@v3`、`setup-dotnet@v6`、`cache@v6`、`upload-artifact@v7`），新增运行时产物布局/WinGet 图标校验及模块单元测试（`Winget`、`NetMap`、`UDPtest`、`Awake`、`LightSwitch`、`Localserver`、`AiHub`）。
- 修复 NetMap 在 Windows 上无法替换损坏 MMDB 数据库的问题：查询与更新校验改用内存读取器，损坏文件可立即被替换；由 [DataUpdateTests.cs](src/modules/NetMap/NetMap.UnitTests/DataUpdateTests.cs) 及 Windows CI NetMap 最低用例数（117）覆盖。
- 新增自动化 GitHub Release 流水线（[.github/workflows/release.yml](.github/workflows/release.yml)）：推送带或不带 `v` 前缀的版本标签后，仅在同一提交的 Windows CI 通过后才构建 x64 Release，经 [Stage-Release.ps1](tools/build/Stage-Release.ps1) 生成交付目录，再由 [New-ReleasePackage.ps1](tools/build/New-ReleasePackage.ps1) 打包 `kit_<version>_Portable.zip` 与 SHA-256 校验文件，并以更新日志对应章节作为发布说明发布到 GitHub Release；`workflow_dispatch` 可重试发布或将版本标记为预发布。
- 源码与稀疏包版本统一升至 `3.5.2` / `3.5.2.0`。

### 3.5.1 本地跟进（2026-11-17）

- UDP Test 返回缓存页时保留 TCP/UDP 行容器、选择、编辑草稿及滚动位置，取消重复入场动画和无变化激活通知。
- 多批 AI 分析为其他任务保留容量；原生进程清理后，备用线路重新排队。审计按 effort 分批（max/xhigh 每批 15 条），AI Hub/NetMap 显示排队、进行中、失败、原生重试进度及耗时。
- 本轮交付为工作树 Debug 版本。下文历史 Release 不含这些修复；远端服务超时/断流仍需在线复测。证据和验收见 review-manual-feedback-351.md。

### 3.5.1（2026-11-16）

- Localserver 返回缓存页时保留服务行、选择、展开编辑器和滚动位置；Settings 首次等 AI service 配置就绪后一次呈现，读取失败提供重试。
- Settings 在隐藏阶段启用控件，等真实渲染布局稳定后再显示，消除 Release 首次呈现仍有的尺寸变化。
- NetMap AI 分析改到 Proxy IP 同行，不新增内容行；详情保留完整 IP、分析标签、摘要和说明。WinGet 历史增加清除完成时间超过七天记录的操作，保留当前队列。

- 从前次 v0.102.3001.0 跟随本地 PowerToys stable v0.102.3101：框架依赖、Light Switch 可配置热键及 CLI 互操作/测试，保留 Kit 七模块、身份隔离、手动检查更新和遥测关闭。
- 加固 Runner IPC、局部配置、模块启停与崩溃恢复；修复 Awake 托盘线程归属和 Quick Access 状态/生命周期。
- 修复 AI 设置路由、失败备份保留与跨账户恢复、存储竞态、UDP 添加线路、空白搜索、Localserver 进程归属和 NetMap 异步释放。
- 修复 AI Hub 在保存的标签无效或控件暂时取消选择时内容空白的路径，由有效标签统一同步选中状态与内容。WinGet 筛选栏默认收起，可展开并保留筛选值和响应式布局。
- 按实际调用链复核外部审计；确认项、误报及架构边界见 plan.md 和 review-*.md。首次 stable 同步验收包含 1,937 项单测通过、1 项环境跳过，以及原生 IPC/生命周期/ABI、共享 AIHub Native AOT、LightSwitch 实际进程及 WinUI 模块/NetMap 检查。本次 UI 跟进通过 311 项 Settings 单测、10 个独立冷启动场景、完整模块页及中英文 WinGet 布局检查。升版产物最终验证及边界见 review-validation.md；本轮为 Debug 验证，与历史 3.5.0 Release 结果分开。

- Release 交付：x64 构建通过，30 条告警、0 错误；1,942 项单测通过，1 项目录链接测试因环境跳过。最终 Settings 单测及交付目录内 10 个页面场景通过；1,060 个文件的版本、依赖、资源和 SHA-256 核验通过。中间失败与未覆盖边界见 review-validation.md。

### 3.5.0

- 深化 AI Hub 的 Fluent 概览、语义状态配色、任务进度和明暗主题详情面板；统一插件页顶部标题与简介，并修正 Awake、Light Switch 图标。
- 主侧栏采用 Windows 设置风格的中性色条目和彩色模块图标；手动展开或收缩状态现在会跨 Settings 和 Kit 重启保留，窄窗口仍保持响应式布局。
- 修复 Settings 已打开时点击 WinGet 通知导致 Runner 报错退出的问题：调用 Win32 窗口激活接口前释放 IPC 与生命周期锁。
- 改善原生 AI 在端点鉴权、模型不存在等失败后的备用路由；Main/Fallback 配置采用 Windows 当前用户加密，诊断保留有界且保留失败到备用路由的关联，不记录提示词、密钥或端点。
- 加固 Worker 启动、模块命令与设置备份恢复；对齐共享框架构建依赖，补充与 PowerToys 参考源码的差异文档。
- 源码与稀疏包版本统一为 3.5.0。
- 验证：x64 Release 构建、1109 项单元测试、中英文 UI 回归、模块页面冒烟与三进程侧栏状态恢复通过；1 项目录链接测试受环境限制跳过。发布目录已通过版本、依赖、资源与 SHA-256 校验。

### 3.4.6

- 修复 AI service 重启后或首次展开 Main/Fallback 时，API mode 与推理强度显示为空的问题。可编辑值在原生 ComboBox 模板创建后同步到实际显示区，支持建议列表之外的自定义标识，且不会用中间空文本覆盖已保存值。
- 补充真实 WinUI 回归，覆盖首次非焦点显示、自定义标识、建议选择、保存重载、放弃修改及缓存导航。源码与稀疏包版本同步为 3.4.6。
- 修复首次进入任务策略页时未显示内容或只显示首行的问题：延迟面板创建后立即显示，编辑器初始化后同步完整多行文本，其他 AI 服务操作忙碌时也能完成本地策略加载；并发调用复用同一加载任务，不覆盖未保存草稿。
- 移除 AI Hub 的 self-test 策略编辑入口，任务策略仅保留 Security audit 和 Optimization；原生连接诊断继续保留。
- 验证：x64 Release 构建、275 项 Settings 单元测试、中英文 AI Hub 界面回归及插件页面 smoke 均通过；测试涉及的配置、凭据与策略文件已恢复并校验。

### 3.4.5

- 保持模型调用走原生 Codex/Pi CLI，移除 Kit 硬编码的 API 模式和推理档位能力列表。Main 与 Fallback 新增独立上下文窗口设置，默认均为 256,000 tokens；实际支持范围仍由原生内核与端点决定。
- 新增当前进程的 AI 任务/路由统计、带未知覆盖范围的 token 用量，以及遵循日志级别的有界安全诊断历史。展示重试、HTTP 状态、超时、取消和部分结果，不记录提示词、模型输出、密钥或端点 URL；原生重试结束后才处理符合条件的备用路由。
- Optimization 新增只读空间盘点，展示大小、文件年龄、最大文件详情、筛选及覆盖说明。浏览器、着色器、包管理器、应用缓存和崩溃报告等观测与清理候选分离，继续执行核心路径保护和原有清理白名单。
- 优化 WinGet 的 Mica 表面层次、语义状态配色和图标、版本强调、响应式工作区摘要、详情卡片及有界操作输出。
- 修复 Full Scan 长 AI 错误挤压状态列、产生巨大空白进度卡的问题。错误改为有界滚动区内换行并可选中复制；鉴权失败时标明已知失败路由和配置检查方向，保留本地发现。
- 修复配置缓存竞态，避免旧模型和凭据绑定到新文件标记后长期残留。慢路径读取、标记捕获及缓存发布统一持有存储锁；服务端鉴权拒绝的具体原因仍需单独诊断。
- 验证：x64 Release 构建及中英文 WinUI 回归通过，覆盖亮暗主题、宽窄窗口和长错误布局；AI 核心 474 项通过，1 项目录链接测试受环境限制跳过。后续人工实测未报告重大问题。
- WinGet 统一为最大 1000 DIP 的居中插件布局，左右对称留白；每日检查与 Windows 通知固定上下排列。
- NetMap AI 检查在线路变化导致取消时显示原因，拦截旧线路的迟到结果，并区分超时、端点及输出校验错误，补充脱敏诊断日志。
- NetMap 单路分析时限增至 300 秒、总预算增至 600 秒，保留即时主动取消。

### 3.4.4

- 修复 Discover 首次搜索缓慢：先返回轻量软件目录结果，再按需查询版本和安装元数据。界面明确标注未解析的版本与安装状态，详情和批量准备阶段在确认前解析并校验选中身份。
- 完善搜索及软件详情的加载反馈，处理期间保留结果与选择；增加有界搜索等待和操作诊断，保持原生 WinGet 安装与 UAC 行为。
- 整理 WinGet 展开设置区的卡片对齐、响应式留白与有界滚动，Details 改用文档图标；UDP Test 状态历史恢复从左向右增长，保留绘制缓存优化。
- AI service 的 Codex 与 Pi 内核统一显式使用 256,000 tokens 上下文窗口。

### 3.4.3

- 修复 WinGet 结果列表闪烁：只通知变化的界面值，保留软件和队列行，仅在视图切换时设置列表模板。
- 页签调整为「更新、已安装、发现软件」，分别记忆筛选、来源、排序和视图；重新搜索成功前保留原结果。
- 操作完成后保留摘要和结果，提供直接可见的历史入口；补充限长、过滤终端控制序列并节流刷新的原生安装输出。

### 3.4.2

- 将 WinGet 重构为软件更新、发现软件和已安装软件三个工作区，加入来源筛选、多选、排序、详细/紧凑/网格视图、命令栏及详情弹窗。
- 修复实机窗口内内容左侧偏移和右侧裁切，工作区受视口约束；完整外壳回归覆盖宽窄窗口、长文本及启用/忙碌状态。
- 加入明确确认后的批量安装、更新、卸载，使用有上限的串行服务队列和原生 WinGet 选项/UAC；支持历史记录、取消待执行项和重启后只读恢复，不自动重放。
- 加入持久化忽略更新、CSV 导出和标准 WinGet 所选软件清单导出；未知已安装版本默认隐藏且不通知，需主动选择后才参与升级。

### 3.4.1

- WinGet 收敛为“更新 / 安装软件”两个标签，增加显式搜索、本地筛选、版本列与响应式详情面板，沿用 WinUI 3 + Mica。
- 安装与升级交给原生 WinGet，按需显示安装器和 UAC；确认精确软件版本与协议，并正确处理取消、安装中断和后续状态检查。
- 根据提供的图片补全 Winget Assets，统一插件入口、原生模块及服务程序的多尺寸图标。
- AI Hub 总开关移至标签栏上方，页面与其他插件对齐，修复优化分组及标题未铺满的问题。

### 3.4.0

- 优化 AI Hub 的固定任务导航、独立滚动位置、候选文件搜索与勾选；所有执行入口统一先核对操作预览。
- 新增可取消的优化执行与本地操作历史（最多 20 次、每次最多 500 条详情），支持复制报告。选择文件时保留分组展开状态，开发缓存的 Git 检查改为批处理。
- 更新全局策略与三份任务策略，仅迁移精确匹配的旧默认模板；修正自检输出契约，支持独立草稿与 AI 关闭时保存策略。修复审计快照/报告竞态及增量扫描水位。
- 新增默认关闭的 WinGet 插件，沿用缓存的 WinUI 3 + Mica 设置页，模块和后台服务均使用配套图标。
- 支持本机 WinGet 状态检测、手动与每日更新检查、版本对比、发行说明及 Windows 更新通知。首版支持官方 winget 社区源。
- 支持手动下载并校验到 `%TEMP%\Kit\Winget`，以及明确无需提权的用户级安装；需要管理员权限或安装元数据不明确时提供手动命令。软件协议需明确确认，不自动安装更新。
- 新增随 Runner 启停的独立后台服务，持久化调度与检查结果，支持操作取消、通知去重和有界临时缓存清理。
- 修复真实 WinGet 服务测试发现的共享服务管道 UTF-8 BOM 握手死锁；打包后的可执行文件保持正常用户完整性，避免继承目录的 Low 标记。

### 3.3.5

- **框架稳定性加固、Awake 托盘韧性与启动生命周期、非中断异常消除与 AIHub 审计优化**:
  - **Awake 托盘结构体标准 Unicode 补全**: 在 `src/modules/awake/Awake/Core/Models/NOTIFYICONDATA.cs` 补齐 `dwState`, `szInfo`, `szInfoTitle`, `guidItem` 等现代 Shell 规范字段，指定 `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]`，将结构体字节数由非标的 168 字节修正为 Windows 11 Explorer 要求的标准 976 字节，根除 `Shell_NotifyIcon` 报 `0x80004005` (`E_FAIL`) 错误。
  - **Awake Win32 P/Invoke 显式 Unicode 标记**: 在 `src/modules/awake/Awake/Core/Native/Bridge.cs` 中为 `Shell_NotifyIcon` 补充 `CharSet = CharSet.Unicode` 声明，确保托管与原生 Win32 消息封送一致。
  - **前置清理僵死托盘图标与超时优化**: 在 `src/modules/awake/Awake/Core/TrayHelper.cs` 中增加 pre-emptive `NIM_DELETE` 调用清理异常退出残留图标（对齐 Runner 托盘机制），并将重试次数与基础延迟由 10 次 / 500ms 调整为 5 次 / 150ms，根除启动时因 Explorer 响应不及时导致的 15.5 秒死锁假死。
  - **命名退出事件信号复位**: 在 `src/modules/awake/Awake/Program.cs` 与 `src/modules/awake/AwakeModuleInterface/dllmain.cpp` 中增加启动前置 `ResetEvent` 清理，防止前次关闭的残存信号触发新实例秒退，避免状态写回导致开关回弹。
  - **日志持久化即时刷盘保障**: 在 `src/common/ManagedCommon/Logger.cs` 中为 `StreamWriter` 显式配置 `AutoFlush = true`，确保多进程在各类退出路径下日志均即时落盘。
  - **AIHub 审计批次切分优化**: 在 `AiHubAuditAnalysisService.cs` 中将单批次大小从 100 调优为 50，平衡多批次工作负载并在多核工作进程间并行执行，将超百条事件的大规模审计总耗时缩减约 40%~50%。
  - **Windows 事件通道预检**: 在 `EventLogService.cs` 中通过 `EventLogSession.GlobalSession.GetLogNames()` 预先校验日志通道是否注册，对本机未启用的通道（如单机缺省的 ForwardedEvents）直接跳过，彻底消除底层 `EventLogNotFoundException` FirstChance 异常。
  - **进程存活预检**: 在 `PortInspector.cs` 和 `ProcessResourceInspector.cs` 中，调用 `Process.GetProcessById` 之前通过轻量级 Win32 `OpenProcess` 进行存活性校验，避免子进程在遍历期间恰好退出时抛出 `ArgumentException`。
  - **ObjectDisposedException 消除与生命周期保护**: 优化 `UDPtestViewModel.cs`、`NetMapViewModel.cs` 与 `DashboardViewModel.Overview.cs` 中的取消令牌生命周期与释放逻辑，增加安全防护块，消除后台轮询取消与页面关闭时的资源释放竞态。
  - **Localserver 探活异常包容**: 在 `HealthProbe.cs` 中扩充异常捕获覆盖 `IOException`，从容吸收服务启动与端口探活期间底层的 Socket 连接重置。
  - **版本更新**: 同步升级项目版本号至 3.3.5（`src/Version.props`、`src/PackageIdentity/AppxManifest.xml`、中英文文档与更新日志）。

### 3.3.4

- **Codex 0.166.0 适配与运行稳定性**:
  - **Codex 原生内核升级与归档校验**: 适配 Codex 0.166.0 最新内核解压、SHA256 完整性比对与隔离存储。
  - **Runner 与设置面板生命周期退出协同**: 解决窗口关闭与托盘退出时后台进程残留问题。

### 3.3.3

- **系统托盘容错、Codex 模型架构克隆与 NetMap 探测加固**:
  - **系统托盘重试清理与便携路径回退**: 在 `src/runner/tray_icon.cpp` 中引入 `add_tray_icon_with_retry`，在执行 `NIM_ADD` 前主动调用 `NIM_DELETE` 彻底清除此前异常退出进程遗留的僵尸托盘图标句柄，并增加 3 次指数退避重试与详细 Win32 错误码记录；在 `src/common/ManagedCommon/PowerToysPathResolver.cs` 中为 Release 模式添加当前进程所在目录回退机制（`GetPathFromCurrentProcess(kitOnly: true)`），确保绿色精简版免安装运行时未注册注册表仍能准确定位安装路径与图标资源。
  - **Codex CLI 模型 Schema 完整克隆**: 在 `src/common/AiHub/Engine/RouteDispatcher.cs` 的 `ConfigureCodexCatalogAsync` 中，将合成简版模型对象改为深度克隆内置官方模型作为模板。完整保留 Codex CLI v0.164.0 强制要求的非空字段（`support_verbosity: bool`、`default_verbosity: string`、`truncation_policy` 等），根除因模型 Schema 缺失被 Codex 内核校验拦截并抛出 `"The kernel could not complete this request."` 的模糊报错。
  - **NetMap ICMP 响应码扩充与延迟兜底**: 在 `src/modules/NetMap/NetMapLib/RouteProbe.cs` 中将有效中继响应状态码扩充纳入 `IPStatus.TimeExceeded` (11041) 与 `IPStatus.TtlReassemblyTimeExceeded` (11014)，适配各类特殊公网路由器的 TTL 耗尽应答；在 `src/settings-ui/Settings.UI/ViewModels/NetMapViewModel.cs` 中优化目标健康与延迟兜底逻辑，当跨国长路由终点服务器禁用 ICMP 回显但代理连接正常时，目标健康度维持 `Good`（24 跳探尽且终点禁 Ping 时给出 `Warning` 提示），并显示目标等待/代理可达提示，避免误判全局为红色 `Target ICMP RTT · N/A`。
  - **版本更新**: 同步升级项目版本号至 3.3.3（`src/Version.props`、`src/PackageIdentity/AppxManifest.xml`、中英文文档与更新日志）。

### 3.3.2

- **快捷访问与仪表盘冷启动状态防抖加固**:
  - **双线机制消除冷启动状态回弹 (B+A 方案)**: 修复在快捷访问 (Quick Access) 中启动自研模块 (如 UDPtest) 时开关“先退回灰色、再跳为亮色”的视觉抖动问题。
  - **前端内存先行预置 (方案 B)**: 在 `AllAppsViewModel.cs` 中对齐 `DashboardViewModel` 架构，在发送 IPC 启动通知的同时立即同步更新内存中的 `_generalSettings` 快照，消除异步写盘期间的前端状态断层。
  - **冷启动过渡状态锁定 (方案 A)**: 在 `AllAppsViewModel` 与 `DashboardViewModel` 中引入 2.0 秒冷启动瞬态保护锁 (`_pendingTransitions`)，彻底隔离子进程初次拉起 (DLL 懒加载 + CLR 引导 + 磁盘历史日志清理) 期间外部 `FileSystemWatcher` 读到旧配置引发的短暂状态回滚；并在磁盘配置写就后自动提前解除锁定。
  - **版本更新**: 同步升级项目版本号至 3.3.2。

### 3.3.1

- **问题修复与诊断加固**：
  - **系统托盘与最小化恢复**：修复 `src/runner/tray_icon.cpp` 中因错误使用低版本未支持的 `NIF_STATE` / `NIS_HIDDEN` 标志导致托盘图标无法显示或状态损坏的问题，全面改用标准 Win32 `NIM_ADD` 与 `NIM_DELETE` 生命周期管理；修复 `src/runner/settings_window.cpp` 中 `bring_settings_to_front` 因硬编码窗口标题 "Kit" 导致非英文界面下最小化无法恢复的问题，改按 PID 与 `WS_CAPTION` 样式精确定位并恢复激活窗口；确保设置主窗口 `AppWindow.IsShownInSwitchers = true`。
  - **AI 服务 Codex 测试与鉴权错误分类**：在 `RouteDispatcher.ConfigureCodexCatalogAsync` 中支持自定义模型（如 `gpt-6-luna`）自动注入 Codex `models.json` 目录；扩充 `ConfigurationFailures` 诊断关键字覆盖 `401 Unauthorized`、`API_KEY_REQUIRED`、`forbidden` 等状态码与描述，根除 `"The kernel could not complete this request."` 模糊报错；在 `AiHubViewModel.TestTarget` 中补齐自动装配安全存储中已持久化 API 密钥的逻辑。
  - **NetMap MTR 路由探测稳定性**：重构 `src/modules/NetMap/NetMapLib/RouteProbe.cs`，探测请求改用独立 `Ping` 实例避免句柄状态污染与并发冲突，移除 `dontFragment` 标志以规避 VPN/TUN（Clash/Sing-box 等）虚拟网卡下的 `IP_GENERAL_FAILURE` 丢包，并将探测超时由 400ms 提高至 1500ms 适应跨国高延迟路由；修复 `NetMapHopRow` 在路由丢包时错误清除已探测到 Router IP 覆盖为 `N/A` 的显示逻辑。
  - **版本升级**：源码版本与稀疏包标识由 3.3.0 升至 3.3.1（`src/Version.props` 与 `src/PackageIdentity/AppxManifest.xml` 同步一致）。

### 3.3.0

- **WinUI 3 设置界面 UI/UX 现代化**：
  - **共享 Fluent 表面体系**：在 `Styles/Surface.xaml` 引入可复用的卡片、Hero 表面与面板样式及命名表面令牌（`KitCardSurfaceStyle`、`KitHeroSurfaceStyle`、`KitHeroPanelStyle`、`KitIconBadgeStyle`、`KitMetricTileValueStyle`、`KitFilterPillToggleStyle`），并让首页、常规页与全部六个模块页收敛到统一样式源，消除逐页手写表面；NetMap 是最后一个仍内联 Hero 表面的页面。
  - **层级排版与语义令牌**：建立层级化字号阶梯与等宽遥测排版，将内联硬编码色值替换为语义画刷，并补齐浅色 / 深色 / 高对比度三套画刷字典，使三种主题均由同一套命名令牌解析。
  - **响应式布局**：为 AIHub 与 NetMap 页引入窗口宽度可视化状态（`ui:ControlSizeTrigger`，640 / 760 / 960），窄窗下 Hero、命令区与指标网格按状态重排，不再被裁切。
  - **无障碍**：设置外壳与各模块页的交互控件现均具稳定 `AutomationId`、屏幕阅读器名称、面向流式状态的实时区域，以及键盘可达的卡片表头。
  - **本地化收尾**：清零 Awake、LightSwitch、Localserver、UDPtest、AIHub、NetMap 及 Quick Access 弹窗中残留的硬编码界面字符串；en-US / zh-CN 键集奇偶现由单测锁定。
  - **状态着色强类型化**：以 NetMap 与仪表盘共用的类型化样式映射（`NetMapHealthStylesStore`、`KitEgressStatusStyles`）替换字符串拼键转换器。
  - **版本标识**：源码版本与稀疏包标识升至 3.3.0（`src/Version.props` 与 `src/PackageIdentity/AppxManifest.xml` 同步一致）。

### 3.2.0

- **对齐 PowerToys 上游核心框架加固与资源安全（RAII）**：
  - **消除 CRT 静态析构死锁**：在 `src/runner/main.cpp` 的 `WinMain` 中引入 `wil::scope_exit shutdown_modules` 退出守卫。在进入 CRT 静态退出锁前，统一取消设置窗口启动挂起、停止全局键盘钩子，并按模块调用 `ClearModuleHotkeys` 与 `UnregisterHotkeysForModule` 彻底注销全局热键后释放模块实例，彻底规避模块后台工作线程与 CRT 退出锁竞争引发的进程假死。
  - **热键注销全量清理与窗口安全防御**：重构 `src/runner/centralized_hotkeys.cpp` 中的 `UnregisterHotkeysForModule`，使用 C++20 `std::erase_if` 批量彻底清除模块绑定的所有关联动作，避免旧实现仅擦除单项遗留残留热键；同时在注销热键前加入 `IsWindow(runnerWindow)` 保护，杜绝系统注销或托盘退出时因顶层窗口已销毁抛出的 Win32 无效句柄异常。
  - **双向命名管道 IPC 智能指针化与句柄防泄露**：在 `src/common/interop/two_way_pipe_message_ipc.h` 及 `.cpp` 中将内部实现对象 `impl` 升级为 `std::unique_ptr`，并将异步写入完成事件 `write_complete_event` 改造为 `wil::unique_handle` RAII 自动管理，消灭所有散落的手动 `CloseHandle`，根除并发断开时的事件句柄泄露隐患。
  - **托盘跨线程调度内存泄漏防护**：重构 `src/runner/tray_icon.cpp` 中的 `dispatch_run_on_main_ui_thread`，采用 `std::make_unique<run_on_main_ui_thread_msg>` 分配并在 `PostMessage` 成功后才放弃所有权，在窗口消息回调中用 `std::unique_ptr` 安全接管；当消息投递因队列满或窗口关闭失败时自动释放堆内存，杜绝内存微泄露。
  - **子线程与安全描述符系统句柄 RAII 化**：在 `src/runner/quick_access_host.cpp` 中使用 `const wil::unique_handle quick_access_thread` 托管悬挂线程句柄，杜绝作业对象绑定异常时的句柄泄露；在 `src/runner/auto_start_helper.cpp` 中将访问令牌及 SID 字符串改用 `wil::unique_handle` 与 `wil::unique_hlocal_string` 自动释放。
  - **3.2.0 瘦身版 Release 打包与依赖校验**：通过 `Stage-Release.ps1` 输出 568.8 MB 瘦身版 Release 交付包（共 1,030 个文件，完全剔除 PDB 调试符号，相比 Debug 版本体积瘦身 41.9% / ~410 MB）。完成全部 6 大模块、独立 Worker、Windows App SDK 运行时资产依赖及 SHA-256 清单 100% 校验。

### 3.1.3

- **Localserver CPU 真实趋势波形图与进程树透明化**：
  - **恢复 60 秒历史波形折线图（Sparkline）**：修复了 Localserver 环境卡片中 CPU 区域因先前 UI 重构缺失折线图、仅保留单条瞬时进度条导致空闲时只在启动瞬间跳动一下的视觉误导问题。在 `LocalserverPage.xaml` 中重新装配并尺寸自适应了 60 秒平滑贝塞尔波形与微光渐变充填（`StatusCurveGeometry` 与 `StatusCurveFillGeometry`），使真实 CPU 历史趋势得以完整动态呈现。
  - **多级进程树与有效载荷进程识别**：扩展 `ProcessResourceInspector` 采集 `ProcessTreeMember` 明细（进程名、CPU 时间与工作集内存），并在 `LineRowViewModel.PidText` 与 Tooltip 中展示由脚本拉起的底层核心业务进程（如 Hongguo `cmd.exe` ➔ `%TEMP%\juku.exe`），以 `launcherPid ➔ childPid` 形式呈现，并在悬浮提示中列出各进程内存分布，彻底消除“未监控到编译可执行文件”的疑虑。
- **比对 PowerToys 源码优化系统进程探测与端口检查**：
  - **对齐 upstream PowerToys 进程访问规范**：参考 PowerToys 源码中 `WindowProcess.cs` 与 `FileLocksmithLib` 访问受保护进程的处理准则，重构 `PortInspector`。
  - **解耦端口监听提取与进程属性描述**：引入 `RawListener` 结构，将全局 TCP 端口枚举与进程描述完全分离。仅针对待检测或冲突的具体目标端口按需解析进程信息，避免每次遍历无谓扫描全系统 50~100 多个不相关监听。
  - **系统内核 PID 零异常保护**：对 PID `<= 4`（内核 System 及 Idle 伪进程）进行直接安全映射，严禁调用 .NET `Process.GetProcessById` 产生访问拒绝异常，彻底消除 `crash.log` 中记录的 4,500 余次 `Win32Exception (0x80004005)` FirstChance 异常。
- **安装包体积深度优化与上游运行时去重**：
  - **对齐 upstream PowerToys 共享运行时目录架构**：将四大插件服务/Worker 工程（`Kit.LocalserverWorker`、`Kit.AIHubWorker`、`Kit.NetMapService` 与 `Kit.UDPtestService`）由原先向独立子目录输出改为向根输出目录 `$(RepoRoot)$(Platform)\$(Configuration)\` 输出，并统一引入 `Common.SelfContained.props`。四大后台进程直接与 `Kit.Awake.exe` 及 `Kit.LightSwitch.Cli.exe` 共享根目录同一份 CoreCLR 与 BCL 依赖，彻底消除每个 Worker 独立携带 125 MB 运行时的冗余问题，单项瘦身近 **500 MB**。
  - **双向弹性加载与打包校验加固**：更新 `KitWorkerProcessManager.h`、`AIHubModuleInterface` 与 `LocalserverModuleInterface`，优先就地拉起根目录下 Worker 可执行文件，并完好保留对历史子目录布局的回退探测。同步升级 `Stage-Release.ps1` 与 `Stage-Debug.ps1` 发布打包脚本，支持双向路径校验与全量 Worker 产物完整性校验。

### 3.1.2

- **主框架对齐与开机冷启动按需加载**：
  - **冷启动模块延迟加载（按需加载）**：在 `runner/main.cpp` 中引入针对 `startupGeneralSettings` 显式禁用状态的过滤判断，开机时对未启用的模块（如 Awake、Localserver、UDPtest）跳过同步 `LoadLibraryExW`，避免磁盘冷读 I/O 开销；当用户在设置中开启某模块时，在 `apply_module_status_update()` 与 `apply_general_settings()` 中按需动态补全 DLL 加载与热键装载。
  - **热键注册时机延迟（按需挂钩）**：将 `KitModule` 构造阶段的键盘全局挂钩延迟至模块显式调用 `enable()` 时执行，并在 `disable()` 时即刻卸载热键钩子，杜绝未激活模块常驻键盘钩子和虚表遍历。
  - **清理 GPO 残留死代码与空壳互操作**：依据 Kit 架构规范彻底移除 `apply_module_status_update()` 中遗留的 GPO 分支；在 `ModuleGpoHelper.cs` 中直接返回 `GpoRuleConfigured.NotConfigured`，消除 UI 启动时向空壳 C++/WinRT DLL 的无效跨语言查询。
  - **ActionRunner 降权执行器品牌与命名归一**：将 `actionRunner.vcxproj` 输出目标统一命名为 `Kit.ActionRunner.exe`，同步加固 `elevation.h` 中的降权回退调用逻辑，并更新自动化打包脚本。
  - **品牌资产归一**：将 `GeneralSettings` 的 Fluent 图标映射更新为 Kit 专属原生图标（`Assets/Settings/Icons/Kit.png`），清理残存的 PowerToys 历史插图。
- **四大第三方插件规范化加固（遵循 PLUGIN_DEVELOPMENT.md）**：
  - **AIHub 启动解耦与信号驱动刷新**：
    - 在 `AIHubModule::enable()` 中将 Supervisor 进程启动改为异步后台拉起，消除 Runner 主消息循环在模块拉起时的 2 秒卡顿。
    - 移除 `Kit.AIHubWorker` 中每 5 秒盲目读取磁盘的轮询逻辑，全面采用 `WaitHandle.WaitAny` 监听 `AIHUB_EXIT_EVENT` 与 `AIHUB_REFRESH_SETTINGS_EVENT` 命名事件，实现空闲时完全零磁盘 I/O，设置变动毫秒级响应。
  - **Localserver 停用信号即时响应**：
    - 在 `Kit.LocalserverWorker` 中引入对 `LOCALSERVER_EXIT_EVENT`（`Local\Kit_Localserver_Exit_Event_3d8a1b21`）的主动监听，收到模块禁用信号后毫秒级优雅释放服务并退出，彻底消除了停用模块时依赖 5 秒文件轮询导致 Runner 陷入 5~8 秒超时的严重风险。
  - **LightSwitch.Cli 重复去重与通用 Worker 管理基类抽离**：
    - 删除 `LightSwitch.Cli` 中冗余的 `PipeServerIdentity.cs`，统一收敛引用 `ManagedCommon` 中的标准实现。
    - 新增 `KitWorkerProcessManager.h` 通用 Native 进程管理基类，重构 `UDPtestModuleInterface` 与 `NetMapModuleInterface`，大幅精简重复样板代码并保障句柄安全释放。
- **看门狗回归测试套件与自动化发布加固**：
  - 在 `Kit.slnx` 的 `Kit.vcxproj` 构建依赖中补齐 `LightSwitch.Cli.csproj`。
  - 扩充 `BuildCompatibility.cs` 架构看门狗测试，覆盖全部 6 个活动模块（`Awake`、`LightSwitch`、`Localserver`、`UDPtest`、`NetMap`、`AIHub`）及 `Kit.png` 原生图标断言。
  - 升级 `Stage-Release.ps1` 校验清单，覆盖全部核心服务/Worker 二进制产物。

### 3.1.1

- **主框架配置备份与还原（Backup & Restore）加固与 N=2 容灾回退**：
  - **修复 `Invalid backup location` 路径解析缺陷**：在 `SettingsUtils.BackupSettings()` 与 `RestoreSettings()` 中将 `Path.GetDirectoryName(_settingsPath.GetSettingsPath(string.Empty, string.Empty))` 修复为 `Path.GetDirectoryName(GetSettingsFilePath())`，消除将 `Kit` 目录误作文件名剥离导致基路径缩退为 `AppData\Local` 的 Bug，彻底解决默认备份目录被拦截报错的问题。
  - **人性化日期时间命名规则**：备份文件命名全面由晦涩的 100ns FileTime 整数串（`settings_<filetime>.ptb`）升级为直观可读的 `Kit_settings_yyyyMMdd_HHmmss.ptb`（如 `Kit_settings_20261026_153022.ptb`），并保持对历史时间戳备份的无缝向后兼容解析。
  - **损坏容灾回退机制（Fallback N=2）**：在 `GetLatestSettingsFolder` 中引入自动解压与 Manifest 完整性校验；当最新的快照文件出现残缺或损坏时，自动平滑回退至上一份有效备份，确保配置始终可读可恢复。
  - **滚动清理策略（保留最新 2 份）**：升级 `RemoveOldBackups` 清理机制，每次成功生成新备份后自动截断并保留最新的 2 份全量快照，清理超出数量的旧快照，杜绝磁盘占用堆积并兼顾误操作回退。
  - **配置对齐与版本同步**：在 `backup_restore_settings.json` 的忽略名单中补全 `kit_version`，防止还原时回退版本号；同步更新 Sparse Package 清单程序集版本至 3.1.1.0。
- **插件架构标准化与独立后台服务解耦**：
  - **基于 `KitModuleServiceBase` 与 `KitServicePipe` 统一服务生命周期**：在 `ManagedCommon` 中沉淀托管后台服务脚手架，标准化父进程守护（`--pid` 看门狗）、命名管道安全通信协议与优雅终止事件机制。
  - **UDPtest 与 NetMap 独立后台服务化**：
    - 新增 `Kit.UDPtestService.exe`（`UDPtestService.csproj`），将 Socket 探测线程池、弱网模拟与 WFP 驱动交互逻辑从 UI 进程彻底解耦剥离，关闭设置窗口后后台探测依然持续平稳运行。
    - 新增 `Kit.NetMapService.exe`（`NetMapService.csproj`），将子网并发扫描、设备指纹识别与拓扑巡检引擎迁入独立后台服务。
    - 升级 `UDPtestViewModel` 与 `NetMapViewModel` 继承自 `PageViewModelBase`，界面操作无缝切换为异步非阻塞 IPC 管道交互。
  - **六大模块原生接口（ModuleInterface）规范化**：
    - 重构 `Localserver`、`UDPtest`、`NetMap`、`AIHub`、`Awake`、`LightSwitch` 的 `dllmain.cpp`，统一日志通道隔离（`Kit.<Module>.log`）、导出双符号兼容（`kit_create` 优先并保留 `powertoy_create` 回退）、严格绑定 Runner PID，并在模块禁用或主程序退出时通过命名 Event 精准下发退出信号，彻底根绝孤儿进程残留。
  - **PowerToys 遗留标识清理**：全量清理 Awake 与 LightSwitch 模块中的 PowerToys 历史硬编码命名与程序集标识。
- **独立后台服务图标全面适配 Win32 标准 DIB ICO 规范**：
  - 将 `Kit.LocalserverWorker`、`Kit.UDPtestService`、`Kit.NetMapService` 与 `Kit.AIHubWorker` 的应用图标重构为标准 Win32 32bpp 无压缩 DIB 格式（完全对齐 `Awake.ico` 的 7 档位帧结构：128x128、64x64、48x48、32x32、24x24、20x20、16x16，配备 40 字节 `BITMAPINFOHEADER` 与 1 字节位图 AND 掩码），彻底解决 Windows 任务管理器（Task Manager）及 Shell 图标缓存无法提取 PNG 压缩帧导致服务显示通用空白图标的问题。
- **Localserver 环境卡片 CPU 实时遥测与动态趋势折线修复**：
  - 在 `LineRowViewModel.RefreshResourceSampleAsync` 中补充首次采样时基于进程启动时间戳的 CPU 差值计算，确保服务启动峰值能够被准确捕获并记录入遥测历史，消除启动后首帧将 CPU 强制置零的问题。
  - 在 `RecordCpuSample` 与 `UpdateChartGeometry` 中新增微量负载精度提示（`<0.1%`）与自适应峰值缩放（`Math.Max(5d, peak * 1.15d)`），彻底消除峰值被 100% 静态缩放压平至 0 像素基线的问题，使服务 CPU 曲线与峰值动态跟随实际负载变动。
  - 在 `ProcessResourceInspector` 中将进程处理器时间与工作集内存查询拆分为独立异常隔离保护，防止单个进程句柄查询异常影响整树遥测。

### 3.1.0

- **WinUI 3 + Mica Alt 视觉体系升级与主界面 UI/UX 全面重构**：
  - **Mica Alt 材质与层级卡片体系**：`MainWindow` 启用 `MicaKind.BaseAlt` 云母背景与半透明层级令牌，统一 `KitHeroSurfaceStyle`、`KitCardSurfaceStyle`、`KitIconBadgeStyle`、`KitStatusPillStyle` 与等宽数字排版（`KitMonoFontFamily`），覆盖 `ShellPage`、`DashboardPage`、`GeneralPage`、`Card`、`ModuleList`、`SettingsGroup` 与 `SettingsPageControl`。
  - **Quick Access 三列等宽对齐网格**：新增 `QuickAccessGridPanel`（`Columns="3" ColumnSpacing="12" RowSpacing="12"`）并在 `QuickAccessViewModel` 中引入 `SyncVisibleItems()` 过滤隐藏项，彻底根除 `ItemsControl` 隐藏 `0x0` 容器导致的跨行错位，实现一行三列严格像素级对齐与左右对称 `16px` 边距。
  - **System Overview 紧凑间距与 GPU 温度动态变动条**：收紧 `DashboardDetailTemplate` 行距（`Margin="0,1" MinHeight="21"`）与分区内边距，消除垂直溢出；为 GPU `Temperature` 新增 `UsageProgressBar` 动态变动条及热力分级着色（`<65°C` 暖琥珀色、`65–79°C` 橙色、`>=80°C` 警示红）。
- **Localserver 架构精简与 Environment 卡片统一重设计**：
  - **移除重复主机监控**：从 `LocalserverPage.xaml` 移除冗余的 `System` 状态框，并从 `LocalserverLib` 删除重复的 `GpuInspector.cs` 与 `SystemResourceInspector.cs`，将整机硬件监控收敛至主界面首页。
  - **Environment 横向平铺与语义标签**：将 `Environment` 卡片横向平铺占满整行，统一采用 `KitCardSurfaceStyle`、`KitIconBadgeStyle`、`KitStatusPillStyle`、4 宫格指标标签卡（`PORT`、`PID`、`STATE`、`RUNTIMES`）、等宽胶囊框（`COMMAND & ARGS`、`WORKING DIR`）以及带状态图标与语义色彩的 `CHECKS` 诊断徽章（`EnvironmentCheckChipModel`）。
  - **统一 CPU 与内存动态变动条**：移除右侧生硬跳动的 `Path` 折线图，替换为与首页一致的双行 `UsageProgressBar` 缓动进度条（实时显示所选服务的 `CPU` 与 `Memory` 占用、峰值 `PEAK` 及运行时间 `Uptime`）。
- **主框架与官方模块同步加固**：
  - 对齐上游 PowerToys 的 `Runner` 启动时序（在消息循环前完成 `start_enabled_kit_modules`）、`apply_general_settings` / `apply_module_status_update` 实时状态快照回传、`FileWatcher` 防抖重挂、`elevation.h`、`IdRecoveryHelper` 以及 `LightSwitch` 服务生命周期。
  - 同步更新 `AiHub.UnitTests` 与 `Settings.UI.UnitTests` 回归测试覆盖。

### 3.0.1

- **Awake 命令行解析对齐 System.CommandLine 2.0.1 正式版规范**：
  - 将 `Kit.Awake`（`Program.cs`）的命令行参数解析语法全面迁移至 `System.CommandLine 2.0.1` 官方 API。
  - 对齐 `Option` 构造器、`Option.Validators.Add` 验证器、`parseResult.GetValue(...)` 动作委托绑定及 `parseResult.Invoke[Async]()` 调用模型。
  - 全仓库统一依赖 `System.CommandLine 2.0.1`，彻底根除 VS Code 与 Visual Studio 2026 全量编译时的破坏性 API 报错与输出目录 DLL 版本覆盖冲突。
  - 完整保留 Kit 特有的 `--use-kit-config` 命令行别名与零遥测策略。

### 3.0.0

- **上游 PowerToys v0.102.2933.0 主框架同步与安全加固**：
  - **跨进程通信 (Interop) 安全加固**：引入 `pipe_caller_auth`，严密校验命名管道客户端进程路径与包标识；在 `two_way_pipe_message_ipc` 中增加 `ClientOpenFlags` 与安全线程回收保障机制。
  - **Runner 主框架与会话防御**：为自启动计划任务添加 SDDL 访问控制防御；在窗口与托盘子系统集成无状态会话结束响应（`handle_stateless_session_end_message`）；集中快捷键模块升级 `MOD_NOREPEAT` 并修正迭代器查找安全；引入 `SettingsWindowStartup` 启动排队机制与具备重试容错的配置加载器（`load_from_file_checked`）。
  - **完整保留 Kit 核心定制**：保留 `%LOCALAPPDATA%\Kit` 隔离存储路径、`KitKnownModules` 白名单、双 ABI `kit_create` 兼容回退以及 1500ms 进程超时强杀机制。
- **Awake 插件升级**：
  - 核心状态计算逻辑（`AwakeStateCalculator`）对齐上游 v0.102。
  - 严格落实零快捷键策略（剔除 Awake 模块全部热键注册与解析代码）。
  - 保持 1500ms 超时强制退出生命周期控制与零遥测。
  - `AwakeProperties` 更新线程安全的托盘时间配置访问器。
- **LightSwitch 插件升级与 CLI 引入**：
  - 现代化 `ThemeHelper`，严格限定夜间模式注册表缓冲区边界（25B–64KB）并统一采用 `LSTATUS` 返回码。
  - 引入全新 `Kit.LightSwitch.Cli` 命令行工具，提供完整 CLI 控制（`status`、`light`、`dark`、`toggle`、`schedule enable/disable`），并通过高安全性命名管道（`Kit_LightSwitch_Cli_{sessionId}`）传输标准 JSON 响应信封。
  - 彻底解耦已废弃的 `PowerDisplay.Models`。
  - 严格落实零快捷键策略（剔除全部热键相关代码）。
  - 增强 `LightSwitchService` 进程间同步，支持 `KIT_LIGHTSWITCH_SERVICE_STOP` 与 `KIT_LIGHTSWITCH_MANUAL_OVERRIDE` 事件感知。
- **SettingsAPI 与架构瘦身优化**：
  - 剔除冗余的 OOBE/SCOOBE 以及 last_version_run 磁盘读取辅助函数，消除启动阶段不必要的磁盘 I/O。

### 2.6.1

- **NetMap 代理探测容错与 MTR 路由/AI 结果保留**：
  - 修复代理探测瞬时失败导致 MTR 路由重跑与 AI Check 结果丢失的问题：对短暂网络波动（连续失败次数 `< 3`）实施容错，保留候选代理 IP，不递增 Generation，不清除已有跳数与 AI 链路判定结果。
  - 统一断开判定标准：对齐 NetMap 连续 3 次失败判定（约 15 秒完全超时），才判定代理真正断开并清空候选 IP、取消 MTR 并重置界面状态。
  - 同 IP 恢复探测时无感衔接，不重复发起 MTR；真实切换代理节点时自动感知并重新采样诊断。
  - 新增 `NetMapAiService.DeleteLatestMtrSnapshot()`，在节点真正切换或连续 3 次断连导致 Generation 变更时自动清除过期 MTR 记录，防止分析陈旧数据。
  - 补充 `TransientProxyFailurePreservesGenerationAndCandidateUntilThreeFailures` 与 `DeleteLatestMtrSnapshot_DeletesExistingSnapshotFile` 单元测试，98 项 NetMap 测试与 222 项 Settings.UI 测试全部通过。
- **NetMap 服务检测连接复用**：
  - Claude 与 ChatGPT 在同一出口代次内复用同一个 HTTP handler，不再每轮新建，耗时为真实响应头时间而非新的 TLS 握手；出口变更或连接级失败时重建。
  - Gemini 与 Google 保持每轮新建 handler，跳转链的 Cookie 不会带到下一轮。
  - 单个端点的意外异常不再影响整代服务轮询：此前异常逃逸 `Task.WhenAll` 会终止整个服务循环并冻结四行状态。
  - 正文缓冲改为 `ArrayPool` 租借；服务循环接收出口代次，连接不会跨节点复用。
  - 新增 `ServiceClientReuseTests`，覆盖代次内复用、代次失效重建、失败重建与代次透传；NetMap 单测 102/102、Settings.UI 单测 222/222 通过。

### 2.6.0

- **NetMap AI 链路判定改走统一 AI Hub 引擎**：
  - NetMap 按最新 MTR 结果判定跨境链路类型（如 CMI、CN2、163，可含移动、联通、电信线路），在代理出口卡片显示链路徽标与一句话摘要，路径证据收进“详情”。
  - 判定运行在 AI Hub 统一入口的轻量 `route-analysis` 任务上：一条内联指令替代部署的 `Chains/route-analysis/AGENTS.md` 任务策略，宿主与插件安全策略、输入脱敏、输出审计、备用链路与取消语义均不变。
  - AI Hub 契约新增 `AiTaskOptions.InlineInstructions`：单句任务无需部署任务策略文件；内联指令优先于部署文件，上限与策略文件一致（64 KiB）。
  - AI 中心未开启、未配置端点、未安装内核或缺少 MTR 数据时改为分别给出可操作的提示，不再只报通用错误。
- **文档与本地化**：
  - `PLUGIN_DEVELOPMENT.md` 14.3 新增轻量内联指令链路说明并以 NetMap 调用为例；README NetMap 图示链路加入 AI 判定。
  - 修复 NetMap AI 链路分析输出语言跟随系统 UI 语言，新增双语段提取与运营商标签精炼清洗，严格控制卡片徽章与摘要字数，防止 Proxy 出口卡片内容溢出排版。
  - 修正 NetMap 与 LightSwitch 中文文案。

### 2.3.13

- **仪表盘 UI/UX 与 Fluent 动态色彩呈现（深度结合 Mica + WinUI 3）**：
  - 增强 `UsageProgressBar`，按指标类别动态应用 Fluent 语义色彩（CPU 青蓝、内存亮紫、存储翠绿、GPU 琥珀橙），并根据浅色/深色主题动态适配，卡片层次与辨识度显著提升。
  - 升级 `DashboardDetailTemplate` 进度条规范至 6px 高度、3px 圆角，配合半透明底轨材质无缝融入 Windows 11 Mica 云母背景。
  - 系统概览卡片（`SystemOverviewCard`）采用现代 WinUI 3 风格圆角图标容器（32x32 CornerRadius="8"），为存储与 GPU 增加彩色语义徽标。
- **启动各阶段细分仪表化与遥测去重（批次 8 项）**：
  - 补齐 `MainWindow`（标题栏扩展、位置反序列化、位置应用）、`ShellPage`（组件加载完成、导航绑定、ViewModel 初始化）与 `App` 构造函数细分子阶段的 `STARTUP_TIMING` 启动耗时度量。
  - 剔除 `RefreshFastTelemetryAsync` 中的冗余 `UpdateUptimeTick()` 调用，消除一秒双刷并保持既有时钟接口契约。
  - 优化 `CrashLog.RecordFirstChance`，在达到上限时直接跳过 `StackTrace` 原生栈抓取与内存分配。
  - 优化 `SettingsBackupAndRestoreUtils` 在 dev 开发环境直接启动时的 dry-run 备份检查逻辑，缺文件时优雅回退并修复日志空占位符。
  - 清理无调用者的死代码 `Helper.AllowRunnerToForeground`。

### 2.3.12

- **设置主窗口首帧体验与启动性能提速**：
  - 调整窗口激活时序，在激活主窗口之前先行导航至启动页面，彻底消除打开设置时可能出现的短暂空壳延迟，实现首帧即时呈现。
  - 在 `MainWindow` 构造流程各子阶段（主题应用、窗口位置恢复、回调绑定、组件加载）补齐详细的启动耗时埋点仪表化（`STARTUP_TIMING`）。
- **通用设置页与 AI 服务惰性化加载**：
  - 将 `GeneralViewModel` 中的 AI 服务模型改为惰性按需构造，避免进入通用设置页时因内核扫描与安全策略文件 I/O 阻塞导航，显著压降导航耗时。
  - 优化 `SyncLogSettingsFile` 文件同步逻辑，在内容未变动时跳过冗余磁盘写入。
- **后台遥测降频与子进程风暴治理**：
  - 为 `GpuInspector.SampleAsync` 引入失败缓存（15秒）与成功缓存（3秒），彻底治理每秒高频拉起 `nvidia-smi` 造成的子进程颠簸与 `Win32Exception` first-chance 异常风暴。
  - 优化 `CrashLog.RecordFirstChance` 异常采样逻辑，在生成栈信息前先执行键值查重，杜绝重复异常频繁分配 StackTrace 带来的性能损耗。
- **主框架与壳 UI/UX 过渡动效完善**：
  - 标题栏最小化/最大化/关闭按钮增加高对比度主题自动检测与回退，高对比模式下自动恢复系统默认样式以确保可访问性。
  - 在 `App.xaml` 中增加共享的 `DynamicListTransitions`（增删与平滑位移动画），并应用于 Localserver、UDPtest 以及 NetMap 动态列表。
  - 为 AI Hub 页面内多处非虚拟化 ItemsControl 列表补充平滑过渡动效（`SettingsCardsAnimations`）。

### 2.3.11

- **NetMap UI/UX 视觉质感全面优化**：
  - 为 `代理服务连通性`（`ServicesCard`）与 `MTR 路由与地图`（`MapCard`）增加 Fluent 36x36 大标题图标徽章与清晰副标题说明。
  - 优化服务项排版，增加品牌专属 Fluent 图标、等宽字体延迟胶囊标签以及实时健康状态指示灯。
  - 将设置折叠项精简为“地图设置”（`Map settings`）。
- **NetMap 配置精简与后台解耦**：
  - 完全移除界面上的代理模式（`ProxyMode`）下拉框与代理地址输入框，仅保留纯粹的地图与 GeoIP 数据库配置项（GeoLite2 ASN/City 路径、浏览文件按钮、在线 MMDB 兜底开关及 ASN 更新器）。
  - 清理后台冗余字段与接口，探测客户端统一复用系统网络代理设置，无需再手动维护与传递代理配置参数。
- **MTR 路由探测与地图链路响应大幅提速**：
  - 将节点链路探测初始就绪稳定延时由 5.0 秒骤降至 400 毫秒，开启诊断后几乎瞬间完成拓扑路由与地图呈现。
  - 将单跳 ICMP Ping 探测超时由 800 毫秒缩短至 400 毫秒。
  - 将 MTR 路由多跳轮询采样周期由 2.0 秒缩短至 1.0 秒。
  - 将在线 IP/ASN 地理信息富化请求的流控限速由每跳 1000 毫秒缩短至 200 毫秒。
- **设置页面即时呈现与加载过渡优化**：
  - 彻底消除点击进入设置（`GeneralPage`）时内容区域先“白屏/空白”再缓慢逐项浮现的卡顿问题。移除冗余且触发元素隐藏（`Opacity=0`）的 `EntranceThemeTransition` 级联交错延迟动画，同时保留卡片折叠与展开时的平滑位移过渡（`RepositionThemeTransition`）。
  - 让 WinUI 3 原生 `NavigationThemeTransition` 与 Mica 材质平滑承载页面整页切入，内容卡片与顶部彩色标签首帧完整呈现，杜绝白屏延迟。

### 2.3.10

- **AI 内核安装瞬时文件锁容错优化**：
  - 修复下载或更新 Pi 内核时因临时暂存目录原子重命名报错 `拒绝访问`（`0x80070005`）而导致安装失败的问题。
  - 扩展 `MoveDirectoryAsync` 瞬时错误重试机制，纳入 Windows 系统在自检进程刚刚退出后因杀毒软件瞬时扫描和句柄释放延迟而返回的拒绝访问状态（Access Denied），确保无感重试并成功安装；完全不影响 Codex CLI 现有的下载与更新逻辑。

### 2.3.9

- **WinUI 3 Fluent Design 全面 UI/UX 重构**：
  - 设置界面全面对齐 Windows 11 Fluent Design 规范，引入层级设计令牌与语义化画刷（`SubtleFillColorSecondaryBrush`、`CardStrokeColorDefaultBrush`、`ControlCornerRadius` 等）。
  - 统一技术数据排版，采用标准 Cascadia Code 等宽字体家族（`KitMonoFontFamily`），覆盖公网 IP、路由跳数、延迟耗时、控制台日志与策略编辑器。
  - 实现 100% 完整中英双语本地化（`en-us` 与 `zh-CN`），消除所有界面硬编码字符串，规范严重级别与弹窗文案。
  - 深度重构 AI Hub：引入过滤胶囊按钮组（`KitFilterPillToggleStyle`）、严重级别角标、三项关键指标磁贴、优化候选项审核卡片、策略编辑器与本地化详情弹窗。
  - 深度重构 NetMap：双出口卡片自适应换行堆叠、紧凑两行地理信息 MTR 路由列表、太平洋居中 Natural Earth 离线地图与四项代理服务健康状态指示灯。
  - 深度重构 UDPtest、Localserver、Awake、LightSwitch 与 Dashboard 页面，提升卡片交互质感与响应式布局。
  - 清理 Runner 托盘关于弹窗冗余代码。
- **构建与测试验证**：x64 Debug 构建 0 错误通过；全量通过模块页面冒烟（`Invoke-ModulePageSmoke.ps1`）、双语仪表盘生命周期冒烟（`Invoke-DashboardPageSmoke.ps1`）与 NetMap 网络诊断冒烟（`Invoke-NetMapPageSmoke.ps1`）。

### 2.3.8

- **首页系统概览核显（iGPU）信息修复**：
  - 修复核芯显卡（iGPU）或缺少独立显存/驱动读数的显卡在首页系统概览中显示错位或缺失的问题。
  - 完善共享显存显卡降级容错、显卡驱动版本显示逻辑，确保单显卡与双显卡（核显 + 独显）配置下的优雅展示。

### 2.3.7

- **首页系统概览**：新增设备与 Windows 信息、CPU 负载、内存、运行时间、磁盘空间及可用的 GPU 驱动/显存/占用/温度读数。系统、存储与 GPU 的标签、数值和进度条统一对齐，减少留白，并适配窄窗口。
- **网络出口**：首页使用已保存的 NetMap 设置，对比直连与代理的公网 IP、地区和连接方式。查询失败时显示错误和 N/A，避免保留过期的成功状态。移除两块概览的手动刷新按钮、采集时间、成功状态说明及刷新频率底栏。
- **自动刷新**：首页可见时，运行时间及 CPU/内存/GPU 动态数据每秒更新，存储每 5 分钟更新，网络出口每 10 秒更新。离开首页或隐藏/最小化 Settings 时暂停轮询并取消页面请求，返回后恢复；在途探测复用而不重叠，旧请求的迟到结果不能覆盖新请求。
- **Mica 与设置**：主框架、内容层和卡片统一采用原生 WinUI 半透明色彩及高对比度回退。保留快捷访问和实用工具控件，移除宣传页头图片，将外观设置前置，并加入六个紧凑彩色图标按钮，按宽度换行、直接定位分组，保留原生键盘、悬停和按下反馈。
- **AI 调度与进度**：限制单请求同时排队的批次数，让后来的短请求不必等待大审计全部批次完成；结果顺序和按引擎实例生效的 FIFO 并发上限保持不变。补充排队及原生活动阶段，去除重复阶段诊断，隔离同步进度回调异常，不记录模型正文。
- **AI 重试、超时与取消**：Pi 原生传输重试后可接纳有效的最终成功响应，认证、配置和策略错误仍判失败。Windows Job 清理会确认所有子进程退出，再允许备用链路接续；清理失败仍禁止回退。生产链路/整轮超时预算和取消边界未改变。
- **稀疏包构建**：`BuildSparsePackage.ps1` 显式加载当前 PowerShell 宿主自带的 Security 模块，避免从 PowerShell 7 会话经 MSBuild 启动的 Windows PowerShell 误加载 PowerShell 7 模块、导致 `Cert:` 提供程序缺失；不修改全局环境，也不更换 PowerShell 版本。
- **发布版本与本地化**：补齐 AI Hub 原生模块 VERSIONINFO。`Stage-Release.ps1` 不再要求已按构建配置剔除的 `zh-CN` 卫星目录；翻译保留在 PRI 资源中，中文实际运行检查通过。
- **Release 验证**：完整 x64 Release 重新构建完成，0 个错误、63 个警告。最终 AI 回归共 312 项，311 项通过，1 项因目录链接创建不可用跳过；首轮一个 Pi 短时限用例失败，原二进制定向复测 2/2 及完整复测均通过。中英文 Dashboard、Settings 的明暗/窄窗口布局、刷新和取消检查通过，ModulePage 冒烟检查通过；未调用真实 AI 端点。界面截图使用合成中性色背景，不代表桌面 Mica 背景效果。
- **整理与启动**：发布目录含 1,409 个文件、817,610,935 字节，依赖哈希校验通过；48 个 Kit 自有 EXE/DLL 及 KitSparse 版本均为 2.3.7.0。整理后的 `Kit.exe` 实际启动并成功加载六个模块，初始化 116 ms 仅为单次观察，不是性能基准。

### 2.3.6

- **NetMap 地图空间与跨太平洋路径**：收紧 MTR 列宽和行距，将更多宽度分给地图。地图按节点经度分布选择中心，跨日期变更线连续铺设底图，中国经美国到新加坡的路线可在图内连续呈现。Debug 构建和双语 WinUI 检查通过，覆盖太平洋/日期变更线几何、明暗布局及采样滚动保持。
- **NetMap 状态与周期**：新增 Google，四项 Proxy 服务每 10 秒检测一轮，轮次不重叠。服务/ICMP 指示灯按 ≤75 ms 绿色、>75 ms 或验证/登录问题黄色、错误红色显示。成功出口 IP 为绿色；连续三次失败后不可用实时值显示 N/A，成功后自动恢复。保留 MTR 累计统计和滚动位置，颜色适配明暗主题。103 项核心测试、x64 Debug 构建和双语 WinUI 检查通过，覆盖失败恢复及 75 ms 边界；实际请求均到达四个服务。Gemini 保留网页检测，不引入 API Key 或模型调用。
- **NetMap Proxy 检查点与地区**：服务检测仅使用 Proxy；Claude/ChatGPT 校验各自 `/cdn-cgi/trace` 并展示域名出口，Gemini 检测 `gemini.google.com`。MTR 新增 Loc 地区列，保留省市字段并跟随 Kit 语言，避免国家冲突数据将已观测的大陆出口绘制到境外。90 项核心测试、x64 Debug 与双语 WinUI 检查通过，包括地区延迟补齐不跳动；真实 Claude/ChatGPT trace 校验和 Gemini 网页响应通过。
- **NetMap 延迟与刷新**：MTR 行原位更新，保留滚动和选中项，常驻最近/平均 RTT 与丢包率，并直接展示目标延迟。地图放大已知节点区域，区分观测实线和未知段/出口示意虚线。网页正文读取失败时保留 HTTP 响应证据，单独计量响应头耗时，支持页面解压与跳转 Cookie，各项结果独立回填。地图标签跟随页面主题；快速返回缓存页后恢复操作，不自动重启检测。核心测试 77 项通过，最终 x64 Debug 构建和中英文 WinUI 检查通过，包括第 19 跳连续刷新 12 次后保持滚动位置。
- **NetMap ASN 更新**：新增手动 GitHub Release 下载入口，来源为 P3TERX/GeoLite.mmdb 的 GeoLite2-ASN。发布方 SHA-256、大小和 MMDB 类型全部通过校验后才替换托管副本，失败或取消保留旧库，自定义路径继续优先；Natural Earth 底图保持内置，不提供更新器。核心测试增至 68 项通过，实际下载、哈希校验、本地 ASN 查询和重复更新跳过已通过。
- **NetMap 插件**：新增默认关闭的出口观测模块，随用户在外部客户端换节点而更新 Direct 与 Proxy。Direct 读取 Bilibili zone；Proxy 读取 Cloudflare trace，支持 Windows 系统代理、指定 HTTP/HTTPS/SOCKS5 或系统路由/TUN。完成原生接口、设置页、模块开关、导航/深链及 Dashboard/QuickAccess 资源注册。
- **NetMap 反馈修订**：检测开关改为同侧开始/停止按钮与状态灯，控件和动态文案跟随 Kit 中英文配置。本地 MMDB 优先，缺失的 ASN/位置默认由可关闭的 ipwho.is 在线查询补齐，跳过内网地址，加入缓存与限额。MTR 持续累计各跳丢包率/RTT，仅连接相邻已定位节点。网页改测 claude.ai、chatgpt.com、gemini.google.com，区分浏览器验证和登录页，不再依赖未鉴权的模型列表 API。修订后 53 项核心测试、3 项设置测试及中英文 WinUI 冒烟检查通过。
- **NetMap 地图与诊断**：内置 Natural Earth v5.1.2 离线地图，通过 MaxMind.GeoIP2 可选读取本地 GeoLite2-ASN/City。连续两次 Proxy 成功且一致后，进行无凭据服务响应比较和 IPv4 ICMP 路径观测。没有 AI/模型调用或历史存储；国家代表点和系统 ICMP 路径不表示设备精确位置或代理隧道。
- **NetMap 布局与生命周期**：检测栏收为单行，出口次要信息放入详情，窄窗口卡片堆叠，合成数据检查中 1200×900 窗口可完整显示地图。修正窄卡片对齐、地图说明乱码和深色标记。停止、离页、隐藏/最小化及外部关闭模块均停止采样，缓存页返回不自动启动；迟到结果不能覆盖已替换会话。
- **NetMap 验证与文档**：定向 x64 Debug 构建、28 项核心测试、3 项 NetMap 设置测试，以及使用合成探针的实际 WinUI 生命周期/布局检查通过。较广的设置/注册回归为 92 项中 88 项通过，4 项既有失败已记录于插件计划。真实代理/PAC/TUN、有效 MMDB 数据和 Release 验证尚待完成。补全插件 README，并将根目录中英文 README 同步为六个模块。
- **构建修正**：UI 调度重载的取消令牌移至最后一个参数，并同步所有调用点（CA1068）；移除优化执行块结束大括号前的空行（SA1508）。尚待重新编译 Release 验证。
- **AI Hub 任务并行**：Security Audit 与 Optimization 分别管理取消、进度和提示状态，任一任务运行时均可启动另一项；切换标签页保留各自提示，优化进度不再覆盖审计卡片或侧栏。
- **独立取消**：两页各提供“取消任务”按钮，深度分析纳入审计取消生命周期；关闭模块或销毁页面会取消两项任务。取消扫描后不再写回过期结果，取消优化执行后保留尚未处理的候选项。
- **并发覆盖**：新增 Codex/Pi 合成用例，覆盖两条独立 AI 任务、取消隔离、单任务回退时另一任务继续，以及共享原生进程上限；WinUI 冒烟断言覆盖按钮、进度和提示隔离。Optimization 本身仍使用本地文件服务。
- **源码交付**：应用与稀疏包版本保持 2.3.6，README 同步手工验证步骤和按引擎实例生效的并发边界。新增 AI Hub 并发测试及真实 AI 请求尚未运行，Release 与实机表现等待反馈；上述 NetMap Debug 检查不代表 AI Hub 并发流程已经验收。

### 2.3.5

- **AI 服务响应**：常规设置与备份状态刷新不再向 Runner 回发设置命令，消除 IPC 循环和反复排队的备份任务，避免 AI 服务重新开启时初始化被拖延。
- **审计加速与回退**：每批最多 100 条记录，保留原有 96 KB 输入预算，按排队顺序执行。整轮仍限 30 分钟，每次原生链路限 5 分钟；主链超时并完成清理后，切换到已配置且启用的备用链路。保留已验证的部分结果，界面显示批次及回退状态。
- **回退边界**：进程或请求目录清理失败保留原失败类型，不再被覆盖成链路超时。用户取消、整轮超时和输出校验失败不会将批次转给 Fallback。Main 强度与已保存的端点配置保持原值。
- **本轮验证状态**：已补充分批、字节上限、先进先出、Codex/Pi 超时回退、进程清理及取消的回归用例，新增用例尚未运行；本次交付由维护者编译、回归并反馈真实端点表现。下文历史验证记录早于本轮分批和回退修改。
- **原生 AI 链路**：继续由 Pi/Codex 负责 Responses 调用，移除 Kit 对 Codex 的 `max→xhigh` 转换。模型名保持自由输入，界面只提供 `low/high/max`，默认 `high`；旧档位读取时兼容归并，正常保存前不改写配置或凭据。审计路由日志记录模型及传入内核的强度，不记录端点或密钥。
- **备份与诊断**：默认备份目录改为 `%LOCALAPPDATA%\Kit\Backup`，采集时跳过该子目录。备份日志区分预览与缺少历史记录；AI 审计记录批次进度、耗时及结果。异常采样限制条目数，省略异常消息，保留类型、HRESULT 和崩溃堆栈。
- **Optimization**：下载散文件按 Documents、Compressed、Programs、Music、Video 五类整理，图片与未知类型留在原处。下载文件要求至少 10 分钟未修改，明确的临时/缓存文件要求至少 7 天；执行前复查范围与元数据，跳过链接和占用文件，缓存只逐文件移入回收站。默认 Task policies 自动同步，保留自定义策略。
- **回归覆盖**：常规页冒烟检查模拟 Runner 回传，验证状态刷新不发送设置命令，用户修改设置只发送一次命令。
- **验证**：VS 2026 Debug x64 全解决方案构建通过。AI Hub 测试通过 252 项，1 项目录链接测试因环境不支持创建链接而跳过。WinUI 的数据目录内备份创建/比较、递归排除、两轮 AI 服务开关、控件恢复、端点保存及插件设置写回检查均通过。此前 IPC 回归在 2.3.4 上复现 86 次多余命令，在 2.3.5 上通过。未调用真实 AI 端点，也未对用户文件执行清理。

### 2.3.4

- **AI 服务设置**：修复异步操作缺少 UI 同步上下文时，完成后子项仍置灰的问题；自检命令随忙碌及启用状态刷新。
- **配置保留**：共享服务使用 `AiHub/service-settings.json`，插件使用 `AIHub/settings.json`，避免 Windows 目录大小写导致文件覆盖；兼容迁移有效旧配置并保留加密凭据，事务恢复兼容两个版本。短自定义审计策略不再被当作旧模板覆盖，服务保存保留已有审计偏好。
- **AI Hub 界面**：增加服务设置直达入口、检测防重入及进行中状态；审计操作分行、活动统计折叠、优化页精简重复卡片；修复任务策略默认选择及保存反馈。
- **VS 构建依赖**：为 Runner 补齐 AI Hub 原生模块和 Worker 的解决方案依赖，确保构建启动项目时包含这两个运行组件。
- **源码交付**：应用与稀疏包版本统一为 2.3.4；补充全新配置测试步骤、输出目录低完整性标签导致拒绝访问/保存失败的排查方法，以及内部服务剩余边界。根目录构建日志和旧测试产物归档至 `TestResults`，移除临时脚本及缓存，保留源码和必要构建输入。
- **验证**：此前 Debug 回归通过 226 项 AI Hub 测试，1 项目录链接测试跳过。2026-09-30 恢复输出目录正常完整性标签后，本地 Release Runner 成功加载全部五个模块，无加载错误或日志回退；Release WinUI 的开关、端点保存、异步控件恢复、插件写回和布局检查通过。UI 测试现使用 Runner 启动参数、要求明确 PASS，且不再单独覆盖测试 EXE 的完整性标签。未调用真实 AI 端点或执行清理。完整重新编译、实机验证和发布打包仍待完成。

### 2.3.3

- **Utilities 状态同步回归覆盖**：
  - 增加 PowerToys `module_status` 完整往返回归覆盖：Runner 回传各已加载模块实际 `is_enabled()` 状态，Settings 合并状态时不会覆盖响应中未包含的模块。
  - 扩展 Awake、Light Switch、Localserver、UDPtest、AI Hub 及未建模官方模块键的合并测试，并检查 Runner 回传分发与 Dashboard 刷新链路。
  - 从常规设置、持久化 JSON 和 Kit 专属 GPO 策略中移除“实验性功能”开关。
  - 应用与稀疏包身份版本升级到 `2.3.3`，便于与此前运行日志中发现的旧版 `2.3.0` Settings 组件区分。

### 2.3.2

- **Utilities 插件状态同步**：
  - Runner 在全局设置和模块开关更新后回传运行中的真实模块状态；Settings 合并到共享仓库，Utilities 按模块原生 `is_enabled()` 结果更新。
  - 单模块开关、完整全局设置更新和启动流程统一应用模块接口提供的 GPO 策略。
  - enabled JSON 保留尚未建模的官方模块键，后续接入更多 PowerToys 模块时不丢失已有设置。

### 2.3.1

- **插件状态同步修复**：
  - Dashboard ViewModel 销毁后不再缓存页面；从插件设置页返回时会重新创建有效的设置订阅，Utilities 状态可以随设置变化刷新。
  - AI Hub 启用状态改用原生模块键 `AIHub` 写入，同时继续兼容读取旧键 `AiHub`。

### 2.3.0

- **任何退出路径都不再残留孤儿进程**：
  - worker 现在无论因何种原因退出 —— 插件被禁用、父进程（Kit runner）退出、或收到关闭请求 —— 都会停止全部受管服务，而不只限于禁用插件这一条路径。此前 runner 若未执行模块析构就退出，worker 会走"父进程死亡"路径并保留可恢复的进程树，导致服务链变成孤儿继续运行。
  - 关闭最后一个 Settings 窗口时，如果"最小化到托盘"未开启，现在会一并结束 runner 自身。此前只有托盘菜单能让 Kit.exe 退出，没有托盘图标时关闭设置页会留下一个无界面的 runner，连同模块、worker 和服务一起驻留。
- **日志轮转清理修复**：
  - worker 启动时清理旧版本日志目录不再报 IOException：版本路径携带了重复的路径分隔符，导致当前版本目录从未被排除，清理逻辑试图删除正在写入的日志文件本身。
### 2.2.6

- **本地服务模块生命周期修复 —— 关闭插件不再残留运行中的服务**：
  - 启用 LocalServer 插件不再自动拉起目录中的所有启用服务。此前 worker 启动时调用 `StartAutoStartServicesAsync`，只要插件一开就会启动每个 `isEnabled: true` 的服务（如 Deepseek、Hongguo）。现在启用插件仅让目录可用；每个服务由用户在设置页单独开启，worker 只收养（绝不重新启动）已在运行的进程树。
  - 关闭插件现在会停止所有受管服务。此前插件用 `TerminateProcess` 硬杀 worker，而可恢复作业对象刻意不带 kill-on-close，导致服务进程树（cmd → conhost → node）变成孤儿继续运行。
  - 插件现在写入 `module-disabled.flag`，给 worker 最多 8 秒优雅停止服务并退出，超时才回退到强制终止；重新启用插件时清除该标记。
  - worker 每 5 秒轮询时会重新收养设置页在启动之后打开的服务，保证页面里开启的链路始终受监督，并在关闭插件时一并停止。
  - 为 worker 监督器新增 `RecoverRunningServicesAsync` 与 `StopAllAsync`，新的关闭路径已有单元测试覆盖。
### 2.2.5

- **AI 智能中心任务策略布局**：
  - 任务策略编辑卡片改为纵向布局（`ContentAlignment="Vertical"`），Task Policies 主标题直接位于 Security audit / Optimization 链选择器上方，消除了两者之间的大片横向空隙。
### 2.2.4

- **AI 智能中心审计可靠性**：
  - 修复宽范围下 AI 分析超时。1 个月全量扫描采集到 1590 条事件并报告 `ai=failed`（`Timeout`）：此前只提交前 120 条事件，且 600 秒预算无法覆盖 max effort 下的分批请求。
  - 事件选取改为按严重度排序（错误/严重优先，其次最新），不再按时间从旧到新截断；上限提升至 400 条，超时提升至 1800 秒。
  - 发现项现在携带来源通道。规则引擎此前未写入 `LogName`，而页面按通道过滤与计数，导致所有规则发现被列表丢弃、各通道计数显示 `(0)`，尽管扫描实际已发现问题。
  - Windows 事件级别现在作为严重度下限：Critical (1) 至少为 High，Error (2) 不低于 Medium，即使规则表对该事件 ID 的判定更低。规则仍提供上下文与建议。
  - 崩溃类发现通过解析 Windows 错误报告描述，直接给出出错程序与故障模块，例如 "应用程序异常崩溃: AUDIODG.EXE（故障模块 NahimicAPO4.dll）"，并针对驱动侧模块给出驱动相关建议。
- **Light Switch / Awake 现已构建**：
  - Light Switch 与 Awake 模块接口此前未出现在构建产物中，而 runner 会按名称加载全部五个模块，因此 Light Switch 无论设置如何都不会切换主题。现已构建完整模块集，`Kit.LightSwitchService.exe` 随 runner 一同运行。
- **扫描语义与原项目对齐**：
  - 快速扫描覆盖当天（本地零点至当前）；全量扫描范围选项为 2 天 / 1 周 / 1 个月。
  - 连续手动扫描会重新扫描所选范围，而不再收缩为距上次扫描的间隔（此前会导致空审计结果）。
  - Security 与防火墙通道仍仅在 Full 模式下可用。
- **审计界面**：
  - 审计会上报各阶段（采集事件日志 / 分析发现 / 完成），导航栏显示紧凑的工作流区块（状态图标、百分比、进度条、阶段计数）。其所替代的流水线条已移除。
  - 选择扫描范围不再自动触发扫描，页面会说明当前展示的是上一次窗口的结果。
  - 结果列表、严重度分布与通道计数现在与实际采集到的发现保持一致。
### 2.2.3
- **侧栏审计进度（移植自原项目）**：
  - 审计进度移至导航栏页脚 —— 状态图标、标题、百分比、4px 紧凑进度条与阶段计数，因此在任何页面都可见，对齐原项目布局。
  - 此前审计完全没有阶段上报（只有优化扫描有），这正是从未出现进度条的原因。现已上报"采集事件日志 / 分析发现 / 完成"，且共享进度模型支持自定义阶段名，两种工作流复用同一套加权逻辑。
  - 移除 AI Hub 流水线条（`Codex / Pi → 策略 → 摘要 → 操作`），该区域由侧栏占据。

- **扫描不再自动触发**：
  - 选择扫描范围或切换审计模式会在属性 setter 中触发扫描，而双向绑定会在页面初始化时调用它，导致大量非用户发起的扫描并使结果看起来不一致。现在选择仅更新标签。

- **AI 智能中心审计修复 —— 扫描结果为空**：
  - 修复 Fast/Full 扫描无论选择 1/2/7 天都返回"健康评分 100/100，0 项发现"。手动扫描误用了定时审计的增量窗口，首次扫描后每次只覆盖"距上次扫描的几分钟"，因此采集不到任何事件。
  - 通过显式 `ScanIntent` 恢复原版 `GetScanStart` 语义：手动全量扫描与重新分析始终覆盖整个选定范围；仅定时运行才从上次扫描续扫。
  - 移除事件读取处的静默 catch：此前读取失败与日志为空无法区分，导致空结果被当成"系统健康"。
### 2.2.2

- **AI 智能中心扫描进度与工作流阶段**：
  - 新增 `ScanProgressModel`：四阶段加权工作流（准备、缓存扫描、下载扫描、完成）折算为 0-100 进度，对齐原项目优化视图模型。此前移植版只有"正在扫描..."随后直接成功，慢速扫描看起来像瞬间完成。
  - 引入 `ScanPhase` 状态机（Idle/Scanning/SelectingTargets/ExecutionPending/Failed）与双语阶段文案，三个扫描命令全部接入阶段上报。
  - 用实时阶段文字、进度条、百分比与阶段计数替换了静态的 `Codex / Pi → 策略 → 摘要 → 操作` 流水线标签行。
- **无头审计 Worker 加固**：
  - 未配置审计节奏时 Worker 直接退出，不再空转常驻，符合"不为健康检查单独保活进程"的插件规范。
  - 模块接口在停用时发送命名停止事件并等待清理，超时后才兜底终止，符合文档化的 Worker 生命周期。
- **导航与外壳**：
  - 为 General、Awake、Light Switch、Dashboard 页面启用缓存（`NavigationCacheMode="Required"`）。此前每次导航都重建页面，而 General 页在构造期还要读取设置、启动文件监视与枚举语言。
  - 回退了导航项的模块启用状态门控：模块页面无论启用与否都可进入（与主页行为一致），各页面自身负责置灰内容。
- **优化执行上报**：
  - 批量优化保留逐项失败原因而非仅计数，显示 `(n/N)` 进度，并在结果横幅中以警告级别列出失败文件。
- **本地化、文档与卫生**：
  - 补齐 AI Hub 面板剩余硬编码文案，并将 `FindingDetailsDialog` 迁移到 `x:Uid` 资源模式。
  - 安全审计策略与原项目对齐（补回 Analysis depth 一节），并新增"操作安全边界"一节：无边界删除、通配符删除、远程内容管道执行、依赖优先级与密钥泄露。
  - 补写缺失的 UDP Test 模块 README，按实现校正 AI Hub README，并修正 `src/README.md`、`doc/devdoc/README.md`、`doc/devdoc/AGENTS.md`、`kit-architecture.md`、`ARCHITECTURE_OVERVIEW.md` 中过期的模块列表。
### 2.2.1

- **WinUI 3 页面崩溃修复与导航稳定性提升**：
  - **常规设置页（`GeneralPage.xaml`）**：修复页面加载时 `Resources.resw` 中的 `AiHub_MainEndpoint_ApiKeyCard.PlaceholderText` 误将属性应用在父级 `SettingsCard`（控件无此属性）上引发的致命 `XamlParseException` / `0xC000027B` 崩溃。为子级 `PasswordBox` 赋予专用 `x:Uid="AiHub_MainEndpoint_ApiKeyBox"` 并将 ViewModel 初始化提升至 `InitializeComponent()` 之前。
  - **UDP 探测测试页（`UDPtestPage.xaml` & `UDPtestPage.xaml.cs`）**：
    - 修复因 `Resources.resw` 中 `UDPtest_ClearHistoryButton.Text` 尝试向 `Button` 反射设置不存在的 `Text` 属性导致的崩溃，纠正为 WinUI 附加属性语法 `[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip`。
    - 修复直接索引 `Application.Current.Resources["AccentButtonStyle"]` 抛出 `COMException: Element not found` 崩溃问题（WinUI 3 内置系统样式不在 `Application.Current.Resources` 根字典中），通过在页面局部资源显式派生 `AccentHealthButtonStyle` 并通过 `TryGetValue` 强化空安全防御。
    - 引入 `ThemeBrushHelper` 安全笔刷助手，在 `UDPtestViewModel.cs`、`UDPtestLineRowViewModel.cs` 与 `RecentProbeBarViewModel.cs` 中提供安全的 `TryGetValue` 与 Fluent 回退笔刷，彻底消除深浅主题切换与初始化时的笔刷索引崩溃。
  - **AI 智能中心页（`AIHubPage.xaml` & `AIHubPage.xaml.cs`）**：
    - 修复编译型绑定 `AIHubPage_obj1_Bindings.Update_ViewModel_HealthScoreGrade` 中 `SolidColorBrush` 无法转换为 `Windows.UI.Color` 的 `InvalidCastException` 崩溃，将 `SeverityToBrushConverter` 直接绑定至 `Ellipse.Fill` 笔刷属性。
    - 将 ViewModel 初始化提升至 `InitializeComponent()` 之前，确保在首次 XAML 布局遍历与绑定求值时已存在有效实例。
- **故障诊断与崩溃日志基础设施**：
  - 在 `App.xaml.cs` 中集成同步 First-Chance 与 Unhandled Exception 异常捕获机制，自动输出完整堆栈、时间戳和线程 ID 至 `%LOCALAPPDATA%\Kit\crash.log`，实现事后秒级精准定界。
- **开发文档与插件规范优化**：
  - 在 `PLUGIN_DEVELOPMENT.md` 中补充 WinUI 3 页面生命周期规范、`x:Uid` 本地化强类型属性对齐规则、附加属性声明语法以及利用 `ThemeBrushHelper` 安全获取主题笔刷的最佳实践。

### 2.2.0

- **AI Hub 安全审计界面重构与策略管线架构升级**：
  - 重构分层安全策略体系：全局安全策略（`%LOCALAPPDATA%\Kit\AiHub\security.md`）与特定任务约束策略（`chains/{task}/AGENTS.md`），在 `SecurityPolicyService.cs` 中增加自动缺省模板脚手架，防范 I/O 崩溃并在常规设置中提供专属 Expander 配置卡片。
  - 正式形成任务策略执行管线规范：`Codex / Pi → 安全策略 + AGENTS.md → 审计摘要 → 建议动作`。
  - 深度还原并美化 `AIHubPage.xaml` 安全审计界面：健康状况概览环、A-F 级健康评级徽章、风险严重等级分布条、审计活动指标、首要建议操作横幅，以及详情弹窗 `FindingDetailsDialog.xaml`。
  - 修复点击审计详情弹窗时的 WinUI 3 崩溃：在 `SeverityToBrushConverter.cs` 中修正类型映射，强制返回 `SolidColorBrush` 笔刷，杜绝底层 XAML 绑定抛出 `E_NOINTERFACE`。
  - 审计结果动态多语种格式化：检测事实、根因分析和处置建议（`PriorityActionText`）根据运行时系统语言（`zh-CN` 与 `en-US`）动态呈现对应语言。
  - 恢复 AI Hub 原项目浅色紫色图标（`#A756FF`），统一侧边栏导航与模块资产视觉质感。
- **Kit 主框架与插件 100% 纯正中英双语对齐**：
  - 全面清除主界面与插件中的中英混杂小括号与斜杠（如 `(保持唤醒)` -> `保持唤醒`、`启用 Awake` -> `启用保持唤醒`、`启用 UDP Test` -> `启用网络探测`、`启用 AI Hub` -> `启用 AI 智能中心`、`Essential Policy (全局任务策略)` -> `基础任务策略`）。
  - 全面汉化 Localserver 监控卡片（40 余处全大写英文字段标签均替换为纯中文）、UDPtest 表头及元数据条纯中文、侧边栏导航、仪表盘、快捷键冲突与分配弹窗、托盘快速访问浮窗。
  - 完整汉化 `FindingDetailsDialog.xaml.cs` 内部拼接文案（事件 ID、影响范围、严重级别、时间戳及格式化报告输出）。
- **自动化测试套件与质量验证**：
  - `Kit.Settings.csproj`：0 警告、0 错误。
  - `Kit.AiHub.UnitTests.csproj`：108 通过，0 失败，1 跳过。
  - `Settings.UI.UnitTests.dll`：196 通过，0 失败。

### 2.1.1

- 深度对齐 Localserver 与 UDPtest 状态遥测条 UI/UX，完美还原原项目质感：
  - 调整状态微条宽度为 5px、圆角为 2px，彻底解决 3px 竖条过于细长针状与过密视觉问题。
  - 保持 2px 间距与 7px 节拍，呈现饱满、清晰、比例协调的药丸形竖柱时序条。
  - 对齐柱高层级（16px 全高，UDPtest 告警 11px、失败 6px），高度与原项目（`LocalServerHub.App`、`NetworkMonitor.App`）完全一致。
  - 扩充历史样本缓冲区至 240 条，检测到运行中服务时自动预填已有时序点，首尾边界精准对齐且满格无缝。

### 2.1.0

- 新增 UDPtest 模块及设置页：
  - 高性能网络探测引擎，支持 TCP HTTPS 延迟探测、UDP Echo 回显、STUN 绑定检测及 NAT 类型发现。
  - 交互式健康状态看板、节点验证（Node Verified）与历史探针条（容量倍增至 60 条）。
- 全面对齐插件主开关生命周期与原生（Awake / LightSwitch）规范：
  - 修复 GPO 规则判定，杜绝未配置策略模块出现 “This setting is managed by your organization” 的误报与锁死。
  - 主开关关闭时级联停用所有子链路与服务：Localserver 同步调用 `StopAllLinesAsync()` 停止全部子服务；UDPtest 同步调用 `StopAsync()` 停止所有探针 Worker 并挂起后台网络身份探测。
  - 主开关关闭时全局应用 WinUI 3 标准 `0.38` 暗化与置灰，状态指示灯与健康环切为中性禁用灰态（零亮绿灯、零后台活动）。
- 状态进度条与节拍优化：
  - Localserver：遥测节拍严格对齐为 1s/次，状态竖条高度增加 1/5 至 20px（容器增至 24px）。
  - UDPtest：状态条历史容量翻倍扩充至 60 条，竖条高度增至 20px（失败为 8px）。
- 同步更新主目录 `PLUGIN_DEVELOPMENT.md` 规范文档。

### 2.0.23

- 重新设计常规设置中“AI 服务”的 UI/UX：统一采用原生 PowerToys SettingsExpander 与 SettingsCard 排版，使内核与端点子选项层级与原生设置规范一致。
- 精简主/备用端点摘要显示，仅保留模型名称与思考强度（Model · Effort，如 gpt-5.6-luna · medium），去除冗余的小字备注与标签。
- 彻底移除 Localserver 插件中的 AI 分析卡片、ViewModel、服务类与 Prompt 链路依赖，保持 Localserver 纯净。
- 参考 PowerToys 日志系统在 Kit 常规设置中增加集中式“诊断与日志”管理：提供主日志开关、日志级别选择（trace/debug/info/warn/error/critical/off）及一键打开日志文件夹按钮，并同步联动 ManagedCommon.Logger 与 %LOCALAPPDATA%\Kit\log_settings.json。
- 完善单元测试覆盖并校验通过。

### 2.0.22

- 重构 AI Hub 设置为常规设置中的就地紧凑布局，彻底移除多余的子页面跳转与返回面包屑按钮。
- 增加总开关折叠/展开联动：AI Hub 未启用时隐藏全部详细配置，开启时就地展开。
- 增加 AI 执行内核（Codex CLI / Pi CLI）切换确认按钮 [应用]，避免误触。
- 对齐原项目紧凑接口端点（主/备用）与全局安全策略（security.md）配置面板，提供完整中英双语支持。

### 2.0.21

- 将 AI Hub 收入 Kit 设置，移除独立侧栏入口和首页插件卡片，全局启用开关只保留在 AI Hub 设置页。
- 增加双语设置入口和返回链接；直接打开或从 Localserver 跳转 AI Hub 时，侧栏保持“设置”选中。

### 2.0.20

- 修复 Kit 更名后遗漏的 SettingsAPI 命名空间、Awake WinRT 投影、Settings/Quick Access 启动路径和 PRI 资源加载。
- 恢复与本地上游一致的原生接口虚表槽位，保留旧工厂入口回退，加固 DLL 加载和配置缓冲区读取。
- 搜索索引改为首次查询时加载；没有快捷键时跳过键盘钩子；两种兼容 IPC 字段共用一次模块配置序列化。
- 修复 Localserver 优雅停止超时和健康检查期间取消的进程回收；关闭前异步保存待提交配置，有活跃服务时隐藏设置窗口并保留宿主和输出管道。
- 日志预览改为有界定时刷新，修正 Kit 日志目录入口、共享开关刷新及硬件状态双语资源。
- LightSwitch 配置与运行状态改为加锁快照；同步原生模块模板、插件开发指南和可复现的 Debug 交付校验脚本。
- 验证覆盖托管/原生回归和 AI Hub Native AOT 冒烟；Windows 自动化无法绑定 Kit 窗口，完整 WinUI 视觉交互仍待实际反馈。

### 2.0.19

- 版本：Kit 升级到 `2.0.19`。
- Localserver 状态卡片排版与视觉体验优化：
  - 修复 HOST 标签因列宽过小折行变为“HOS\nT”的排版缺陷，调整列宽为 `Auto,*` 并将操作系统版号与 Build 编号纵向优雅堆叠。
  - 硬件信息展示对齐原版 `LocalServerHub`：CPU 从原始环境变量识别符精简为友好型号（如 `Ryzen 5 5600H · 12 logical cores`），GPU 显示精简型号（如 `RTX 3050 Ti`）与规范驱动/设备信息，系统版号精简为 `Windows 11 LTSC` 与 `Build 26100.9168`。
  - 环境自检文本对比度与渲染优化：`All environment checks passed` 绑定独立 `EnvSummaryBrush`，通过时呈现高对比度绿色（`SystemFillColorSuccessBrush`）粗体，彻底杜绝浅灰不可见问题。
  - 健康环呼吸感提升：健康环中心居中展示清晰的健康状态文本（如 `IDLE` / `STOPPED`），移除拥挤的重叠图标与静态“HEALTH”标签。
  - 路径单行显示：为命令行与工作目录添加 `NoWrap` 与单行文本省略，附带鼠标浮动提示。
  - 关键指标层级强化：引入 `MetricPrimaryStyle` 与 `MetricCompactStyle` 等宽粗体字形，大幅突出 PORT、PID、REGISTERED、RUNNING、FAULTED 数值。
- LightSwitch 主题手动与夜间自动切换缺陷修复：
  - 修复 `DetectAndHandleExternalThemeChange` 中的重大缺陷：外部变更检测由比对当前系统与认知状态改为直接比对 `shouldBeLight`，导致夜间到达时误判为外部变更而死锁在 manual override，彻底修复夜间无法自动切换到深色主题的问题。
  - 修复手动切换状态机逻辑：手动切换智能判定是否脱离或回归计划，杜绝状态拉扯与立即自动复原。
  - 修复日落日出模式下未配置有效经纬度时边界退化为 `0,0` 导致全天恒为浅色（Light）的缺陷，无缝回退至默认配置时间。
  - 统一 `ToggleTheme` 目标主题，确保系统主题与应用主题同步切换。

### 2.0.18

- 版本：Kit 升级到 `2.0.18`。
- 彻底移除快捷键功能：从主页 Dashboard（`DashboardPage.xaml`、`DashboardViewModel.cs`）中彻底移除 Shortcuts（快捷键）卡片及刷新逻辑，从根源上解决因集合刷新重绘导致的主页图标持续闪烁问题。
- 设置界面与模块清理：移除 `LightSwitchPage.xaml` 与 `LightSwitchViewModel.cs` 中的快捷键设置分组、卡片与绑定；从 `LightSwitchProperties.cs` 与 `LightSwitchSettings.cs` 中清理 `ToggleThemeHotkey` 属性。
- 底层 C++ 接口精简：从 `LightSwitchModuleInterface/dllmain.cpp` 中完全移除热键配置读取、注册接口（`get_hotkeys`）与消息响应接口（`on_hotkey`），不再向系统注册全局底层键盘钩子。
- 快捷入口清理：优化 `QuickAccessViewModel.cs` 提示文本逻辑，移除已废弃的热键属性读取。

### 2.0.17

- 版本：Kit 升级到 `2.0.17`。
- 工具栏精简与自动保存：移除服务工具栏中冗余的“Save”与“Reload”按钮；新增配置自动保存逻辑：点击展开抽屉配置完毕折叠收起时自动持久化到 `services.json`，修改参数时防抖自动保存，离开页面时自动保存。
- 添加链路体验优化：点击“Add Line”后自动展开该链路的配置抽屉，方便用户直接录入或调整参数。
- 表格列比例与对齐统一：重构服务表格为统一的 8 列比例网格（`NAME` 1.8*、`PORT` 0.7*、`STATE` 1.1*、`UPTIME` 0.9*、`CPU` 0.6*、`MEM` 0.8*、`PID` 0.7*、操作栏 110px），彻底消除 `NAME` 栏过宽导致的空白断层。
- 状态栏竖条对齐原项目：Row 1 中 `Status: ● [State]` 固定在 Col 0（`NAME` 正下方），竖条状态栏（`RecentBars`）起始位置精确对齐 Col 1（`PORT` 端口正下方）并向右延伸至 `PID`，与原项目设计保持完全一致。
- 停止链路响应优化：修复 `IsOn` 属性在 `Stopping` 状态下仍为 `true` 导致开关反弹的问题，开关点击后立即显示关闭并防重入；优化 `ServiceRunner.StopCoreAsync()` 终止逻辑，无 GUI 窗口时快速升级进程销毁，将停止延迟从 5-10 秒降低至 1 秒以内。

### 2.0.16

- 版本：Kit 升级到 `2.0.16`。
- 主导航栏紧凑化：主程序侧边栏未隐藏时宽度优化为 `OpenPaneLength="176"`（比 132 拓宽三分之一），既保证主界面空间充裕，又彻底避免图标文字被遮挡。
- 语言统一规范：严格遵循 Kit 原生仅支持中英双语规范，彻底清除所有双语混合斜杠（中/En），实现 `en-us` 与 `zh-CN` 资源字典 100% 键值对齐与地道表述。
- 服务链路 UI/UX 全面重构：严格重构服务列表为高密度表格样式，集成最近状态色块条（`RecentBars`）、运行中锁定标志（`🔒`，停止后方可修改参数）以及 Targets 风格的展开配置抽屉。
- 链路配置精简与下沉：移除链路手动上下排序按钮与“开机自启”开关；将“删除链路”入口下沉至当前链路展开抽屉底部并配备防误触二次确认。
- 诊断看板与日志抽屉：顶部看板融合健康圆环（HealthRing）、60 秒 CPU 趋势图、系统硬件与会话统计；底部常驻可折叠输出日志抽屉（支持跟随滚动、日志目录直达与清空）。
- 稳定性修复：修复 Localserver 页面中由于部分 `TextBlock` 绑定了包含 `.Content` 的 `x:Uid` 导致的 `XamlParseException` 崩溃问题。

### 2.0.15

- Localserver 界面：Health（健康状态）与 System（系统资源）恢复到服务清单上方常驻；内容区达到 720 DIP 时并列，较窄时纵向排列。移除顶部介绍图，减少留白。
- 日志：删除 Localserver 日志面板及 UI 刷新循环。已脱敏的服务输出经有界后台队列批量接入 Kit 现有 Settings Logger，保留服务 Id、流类型、时间与序号；过载和写入失败均计数，释放不阻塞 UI，进程退出等待有明确上限。
- 语言：页面文案、服务状态、环境检查与操作反馈复用 Kit 中英文资源；运行状态与可用操作不再依赖翻译后的文本判断。
- 稳定性：保存保留配置来源与并发校验，修复跨文件重排后连续保存的误冲突；复用秘密值加密迁移，显式空服务目录保持为空。强制终止和释放端口增加确认与进程身份核验；服务链接复用变量展开与实际端口。
- 生命周期与规范：离页暂停硬件采样，刷新防重入，缓存管理状态在 Settings 真正关闭时释放。开发规范与中英文 README 补齐三个活动模块、日志目录、布局要求，以及当前由 Settings 承载管理的生命周期边界。

### 2.0.14

- 版本：Kit 升级到 `2.0.14`。
- 原生插件化迁移：将原本地服务链路管理器完整迁移并重构为 Kit 原生内置插件 `Localserver`，严格遵循插件开发规范（`PLUGIN_DEVELOPMENT.md`），源码归置于 `src/modules/Localserver/`。
- WinUI 3 + Mica 统一架构：彻底放弃独立应用窗口模式，以单页形式原生嵌入 Kit 主设置界面（`LocalserverPage.xaml`），完美复用 WinUI 3 + Mica Alt 设计语言。
- 诊断与硬件监控看板：打造区域 1 双卡片诊断区，包含 Environment 环境依赖项检测（支持交互式芯片命令复制与一键释放被占端口）与 System 硬件监控（GPU 核心利用率 / 显存占用 / 核心温度指标、宿主 CPU & 内存占用仪表盘及 60 秒历史 CPU 曲线 Canvas）。
- 服务链路管理 (Target -> Line)：将目标服务链路统一命名为 `Line`。主标题行融合状态指示点、运行时长、端口、PID、资源占用率、快捷打开链接与单链路启用开关；实现严格的运行期配置只读锁定（`IsEnabled="{x:Bind IsEditable}"`）；将删除链路入口下沉至“展开详细配置”底部并加入二次确认浮窗。
- 历史冗余精简：彻底移除“Last Error”文本标签、彻底移除“链路隐藏（主界面显示）”开关、彻底移除单链路“开机/启动自启”开关。运行时数据严格隔离于 `%LOCALAPPDATA%\Kit\Localserver\`。

### 2.0.13

- 版本：Kit 升级到 `2.0.13`。
- 生命周期与 PowerToys 规范对齐：严格沿用 PowerToys 原生进程模型。主窗口关闭（`Window_Closed`）仅关闭设置前端界面，Runner 保持在后台托盘常驻守护，确保 Awake（防息屏）、LightSwitch（快捷键监听）等后台服务持续有效；彻底退出完全交由系统托盘右键“退出”处理并干净退出。
- 冷启动直接拉起修复：彻底修复了冷启动点击 `Kit.exe` 不弹出界面、只拉起 `kit.runner` 且需要点击第二次才启动的问题。交互式双击 `Kit.exe` 时默认启用开窗逻辑，无论此前后台是否有 Runner，均保证在第 1 次点击时立即拉起并展示主程序设置界面。
- 开机自启参数化：在计划任务注册中添加 `--autorun` 参数，确保系统开机启动时保持静默常驻系统托盘，不弹窗打扰用户。

### 2.0.12

- 版本：Kit 升级到 `2.0.12`。
- 启动与计划任务：修复 `is_auto_start_task_active_for_this_user()` 在 `\Kit` 计划任务文件夹尚未创建时误触发 `ExitOnFailure` 的问题；将其作为正常未启用状态（`S_FALSE`）处理，彻底消除每次打开设置时的虚假 `[error] ITaskFolder doesn't exist: -7ff8fffe` 错误日志。
- Settings 与 Runner 进程生命周期：将 `killrunner` IPC 处理程序从阻塞式的 `SendMessageW` 改为非阻塞的 `PostMessageW(..., WM_CLOSE, ...)`。在 Settings `Window_Closed` 事件中补齐 IPC `killrunner` 与托盘窗口消息的双通道退出兜底，确保无论窗口句柄查找状态如何，Runner 进程均可平稳退出且无孤儿残留。
- 打包与验证脚本：修复 `Stage-Debug.ps1` 在计算哈希列表总字节数时的属性管道问题与对象类型转换；同步适配 `2.0.12` 交付目录与清单校验。
- 测试与运行时质量：全套单元测试与集成测试 100% 通过（680/680）。实测 Runner 启动耗时收敛至 18ms，退出无后台孤儿残留。

### 2.0.11

- 版本：Kit 升级到 `2.0.11`。
- Settings：串行处理启动、退出、重启与 IPC 清理。正常关闭异步通知 Runner，重启等待旧 Settings 进程退出后再交接，启动失败不再导致 Runner 退出。
- LightSwitch：Worker 生命周期改为事件驱动。Off 仅保留手动操作，不启动 Worker；重复启用不重复创建进程，Worker 崩溃后的首次操作恢复调度。保留提前停止信号、校验父进程，并让设置 debounce 可取消。
- Awake：单实例 mutex 隔离为 `Local\Kit.Awake`，进程查询限定 Kit 路径与会话，支持与官方 PowerToys 并存。
- Quick Access：首次使用时才启动进程，启动工作移出键盘钩子；合并重复请求，停用时取消排队任务。
- 启动与隐私：移除后台版本检查、重试、更新 toast 及无关旧启动清理，保留手动版本检查。GPO 兼容入口统一返回 `not_configured`；自启操作只针对确认属于 Kit 的任务，配置未变时不重复注册。
- 依赖：移除 Monitor 遗留且已无用途的 `Microsoft.Data.Sqlite` 引用、中央版本 pin 和对应 notice。
- 插件开发：补全根目录规范中的兼容边界、注册、Logo 规格与路径、数据隔离、生命周期和 WinUI 3 + Mica Alt 要求；同步模板源码、ZIP 元数据、依赖与编译覆盖，纠正 README 构建输出说明。
- 升版前验证基线：`Settings.UI.UnitTests` 通过 200/200，完整 x64 Debug 构建 0 警告、0 错误；LightSwitch 隔离 smoke 通过，包括真实 Worker 提前停止与无效父进程检查，主题值未改变且原设置已恢复。最终 `2.0.11` 复测结果待补；WinUI 交互验收与启动耗时测量仍待完成。

### 2.0.10

- 版本：Kit 升级到 `2.0.10`。
- UI/UX 移除冗余退出按钮：彻底移除侧边栏底部的“退出 Kit”导航项与确认弹窗；完全统一采用窗口右上角标准关闭按钮（'X'）管理窗口与退出生命周期。
- 进程生命周期与退出修复：彻底解决关闭主程序窗口后后台 `kit.runner` (`Kit.exe`) 依旧残留运行的 bug。主窗口关闭时协同联动退出 Settings 与后台 Runner（通过 IPC `killrunner` 指令、托盘窗口消息兜底以及 Runner 端的子进程退出看门狗自动联动），确保无后台孤儿进程。
- 语言设置与崩溃修复：彻底修复切换语言时程序崩溃问题。将语言项精简收敛为仅支持中文（简体）与英语（默认），加入健全的越界防御、独立的 `%LOCALAPPDATA%\Kit\language.json` 本地持久化，并在独立模式下实现自动平滑自重启。
- 本地化对齐：补全原生 WinUI 3 MRT Core 简体中文资源文件（`Strings/zh-CN/Resources.resw`），与英文键值 1:1 完整对齐，彻底消除 PRI263 构建告警，并彻底剔除多余的遗留语言字符串。
- UI/UX 控件尺寸对齐：将 LightSwitch 等插件的模式下拉选择框与时间选择器左右宽度统一对齐为上游 PowerToys 标准宽度（`SettingActionControlMinWidth` = 240px），确保排版整齐规范。
- UI/UX 卡片与 Mica 质感调优：参考 `Locals` 现代 WinUI 3 设计语言，进一步优化卡片半透明度（浅色 `#80FFFFFF` 50% 填充、深色 `#0AFFFFFF` 4% 填充及细致边缘描边），彻底消除小窗口和子项白斑突兀问题，使整体视觉和谐统一。
- 质量与产物归档：全量单元测试（186/186）持续 100% 通过；全量产物完整归档至 `bin/debug/2.0.10/`。

### 2.0.9

- 版本：Kit 升级到 `2.0.9`。
- UI/UX 侧栏导航重构：采用 WinUI 3 标准 `LeftCompact` 紧凑模式；点击折叠后平滑收缩为 48px 图标条，每个模块保持独立图标显示，点击顶部汉堡按钮平滑展开。
- UI/UX 默认展开对齐：恢复侧边栏默认处于展开状态，沿用 PowerToys 原生展示风格；移除左下角与顶部重复的多余缩放图标，仅保留顶部控制按钮。
- UI/UX 设置按钮交互修复：将左下角“通用设置”项迁移至标准的 `<NavigationView.FooterMenuItems>`，并在 `ShellViewModel` 路由中补充项解析，解决点击底部设置无反应的问题。
- UI/UX Mica Alt 现代视觉质感：全面升级为 WinUI 3 + Mica Alt 材质背景（对齐 `Locals` 视觉规范），优化整体窗口层级与通透感。
- UI/UX 卡片色彩与重影优化：深度定制 Mica Alt 下的卡片背景色，使用半透明柔和笔刷（浅色主题 `#90FFFFFF`、深色主题 `#0DFFFFFF`、描边 `#1F000000`），彻底消除小窗口与卡片过白刺眼的问题；修复 `Card.xaml` 原语中内外容器双层绘制边框与背景导致的边缘发白与重影。
- 零遥测基线合规审计：全量审计 Awake 与 LightSwitch 模块；彻底清除意外引入的上游 ETW 遥测 Provider (`TraceLoggingWrite`)，恢复纯粹的内联 no-op 桩 (`trace.h/cpp`)，严格杜绝任何遥测事件泄漏。
- 优雅生命周期与孤儿进程消除：恢复 Worker 进程的 PID 心跳看门狗与命名退出事件（Named Exit Event），Runner 退出或禁用时限时等待优雅退出，超时兜底终止，彻底避免后台僵尸服务残留。
- 模块性能与解耦：LightSwitch 调度模式置为 Off 时彻底终止服务进程，快捷键切主题不误拉起调度服务，且彻底解耦上游 PowerDisplay。
- 插件开发权威文档：在仓库根目录正式发布 `PLUGIN_DEVELOPMENT.md`，基于 upstream PowerToys 与 Kit 生产级源码详尽解析双层进程模型、C++ `PowertoyModuleIface` 契约、零遥测规范、进程看门狗、WinUI 3 卡片前端与 Runner 注册规范。
- 质量与回归测试：全量单元测试 `Settings.UI.UnitTests` 保持 186/186（100%）全部通过。
- 产物规范整理：构建并严格按规范同步全套产物至 `bin/debug/2.0.9/`。

### 2.0.8

- 版本：Kit 升级到 `2.0.8`。
- 轻量瘦身：彻底移除 `Monitor` 模块，将活动模块收敛为专注高频实用的 `Awake` 与 `LightSwitch`。
- 运行隔离：加固 LightSwitch 与 Awake 的 `%LOCALAPPDATA%\Kit\` 独立存储目录与 IPC 通道。
- 产物规范：建立 `bin/debug/2.0.8/` 版本化构建输出目录体系。

### 2.0.7


- 版本：Kit 升级到 `2.0.7`。
- Monitor：在长时间目录枚举期间持续写入 hashing 进度心跳，避免最终文件数尚未计算出来时被误判为手动扫描无进度。
- Monitor：scanner、organizer 和 installer cleaner 改为流式文件/目录枚举，大型 Downloads 文件夹不再需要先完整物化单个目录才能继续处理。
- Monitor：扫描状态摘要在 SQLite 查询层按范围过滤，worker 和 Settings 共用同一套进度 freshness 判断。
- Monitor：无进度超时现在只在进度 reporter 返回后刷新，避免进度输出失败时仍被当作 worker 心跳。
- Monitor：无进度超时 watcher 在 dispose 时会被唤醒，不再等待下一次轮询 sleep。
- Monitor：手动扫描启动参数会校验 Settings 传入的 scan id，并使用 Windows 命令行引用规则。
- Monitor：非法手动 scan id 会为请求的 scan id 写入失败进度快照并直接返回，不再启动无法追踪的一次性 worker。
- Monitor：为扫描状态数据库开启 SQLite WAL 日志与忙等待超时，使后台 worker（写）与 Settings（读）不再相互争用，消除后台扫描期间偶发的"状态不可用"闪烁。
- Monitor：在 Settings 中新增可配置的安装包清理置信阈值（50-95%，默认 70）；worker 在匹配安装包前会将其收敛到安全的 0.5-0.95 区间。
- Monitor：新增非破坏性的"预览清理"操作，在不删除任何文件的前提下报告将会清理多少个安装包及可释放空间；真实清理现在也会报告已删除/已释放摘要。
- Monitor：抽取 scanner、organizer 与 installer cleaner 共用的文件枚举 helper，并集中无进度超时常量，去除重复逻辑且行为不变。
- Monitor：修复 Settings 状态图例把 `Warning` 和 `No data` 标签尾部截断的问题——改用水平 stack panel 布局，使每个图例项保持自身自然宽度，而不再按首项尺寸统一单元格。
- 清理：移除一个无任何活动 Settings 界面引用、源自 PowerDisplay 时期的 Monitor 选择 view model。
- 文档：同步 README、README_zh、changelog、development log、sparse package version 和 GPO support marker `SUPPORTED_KIT_2_0_7`。
- 测试：新增 Monitor 目录枚举心跳、流式枚举、按范围查询状态摘要、共享进度 freshness、进度超时顺序、scan-id 校验和 `2.0.7` 版本元数据回归覆盖。
- 测试：新增安装包清理置信阈值收敛、dry-run 安装包预览报告，以及新增 Settings 置信度/预览卡注册的覆盖。

### 2.0.6

- 版本：Kit 升级到 `2.0.6`。
- Monitor：`OrganizeDownloads` 默认改为关闭，后台与单次扫描默认只索引 Downloads 文件夹，需用户主动开启才整理；显式的"整理"操作行为不变。
- Monitor：后台 worker 仅在其真正读取的设置发生变化时才重启，无关或重复的配置保存不再打断进行中的后台扫描。
- Monitor：加固 worker 生命周期监视线程，消除拆卸竞态可能抛出的未观察 `ObjectDisposedException`。
- 品牌：将 Kit 自有界面上残留的 `aka.ms/PowerToys*` 链接（托盘文档菜单、Quick Access 文档、General 提权帮助链接、Awake 了解更多与 CLI 帮助、Light Switch 概览与了解更多、提权通知帮助）替换为 Kit 项目页面。
- 清理：删除陈旧的构建输出和一个残留的原生构建临时目录；不影响任何受版本控制的文件。
- 文档：同步 README、README_zh、changelog、development log、sparse package version 和 GPO support marker `SUPPORTED_KIT_2_0_6`。
- 测试：更新版本元数据、Monitor 默认值和 GPO support marker 的覆盖到 `2.0.6`。

### 2.0.5

- 版本：Kit 升级到 `2.0.5`。
- UI：将 General settings 跟随新版 PowerToys-main 布局，把 Run at startup 和管理员状态归入 `Startup & permissions` 分组。
- UI：保持 Appearance & behavior 专注于语言、主题、系统托盘和 Quick Access 设置，并同步上游系统托盘 expander 图标。
- 文档：同步 README、README_zh、changelog、development log、sparse package version 和 GPO support marker `SUPPORTED_KIT_2_0_5`。
- 测试：更新 General 页面静态布局和版本元数据覆盖。

### 2.0.4

- 版本：Kit 升级到 `2.0.4`。
- UI：将 Settings 启动页、刷新、空搜索回退和 Dashboard 深链路由对齐到 PowerToys-main 的 Dashboard 优先主框架行为。
- UI：保留 `Overview` 深链到 General settings，确保现有 Quick Access 更新入口仍然打开更新区域。
- 精简：删除已禁用 updater install/download 功能残留的资源字符串，避免资源层继续暴露 Kit 没有启用的安装更新行为。
- 文档：同步 README、README_zh、changelog、development log、sparse package version 和 GPO support marker `SUPPORTED_KIT_2_0_4`。
- 测试：新增 Dashboard 作为 Settings 默认首页，以及禁用 updater install/download 资源清理的静态回归覆盖。

### 2.0.3

- 版本：Kit 升级到 `2.0.3`。
- 审查：再次将 Kit 的 runner、Settings、common build/package、sparse package identity 和 policy surface 与本地 PowerToys-main 主框架基线对比。
- 运行时：Monitor 手动扫描在 worker 完成事件发出后，即使无法读取 progress JSON，也会结束进度显示。
- 运行时：Monitor 后台扫描不再触发手动扫描完成事件，避免 Settings 将后台完成误判为手动扫描结果。
- 运行时：Monitor installer cleanup 现在为每个 installer 保留置信度最高的已安装软件匹配，不再被枚举顺序抢占。
- UI：Monitor VCP capability 缓存比较现在包含 value metadata，色温预设变化会正确刷新 Settings。
- 文档：同步 README、README_zh、changelog、sparse package version 和 GPO support marker `SUPPORTED_KIT_2_0_3`。

### 2.0.2

- 版本：Kit 升级到 `2.0.2`。
- 运行时：从活动插件/模块表面移除 PowerDisplay，包括 runner 加载、解决方案条目、Settings 导航、Quick Access 路由、GPO 投影、Settings 序列化、资源、资产和模块源码。
- 运行时：当前活动模块集为 `Awake`、`Light Switch` 和 `Monitor`。
- 运行时：同步本地 PowerToys-main 中的 Awake 和 LightSwitch 模块形状，同时保留 Kit 专用存储、IPC 名称、禁用遥测的 trace hook 和更新边界。
- 运行时：LightSwitch 现在使用 Kit 命名的 toggle、manual-override 和 service-stop 事件；schedule mode 切换到 `Off` 时会停止 scheduler service，toggle hotkey 不再重新拉起 scheduler 进程。
- 精简：移除 LightSwitch 到 PowerDisplay 的 profile bridge，以及删除 PowerDisplay 后无效的 Force Light/Force Dark custom-action 管线。
- 策略：Kit ADMX/ADML support marker 更新为 `SUPPORTED_KIT_2_0_2`。
- 测试：更新三活动模块和 PowerDisplay 删除边界的静态注册/兼容性覆盖。

### 2.0.1

- 版本：将 Kit 提升到 `2.0.1`。
- 运行时：Light Switch 现在只在服务进程成功创建后才将模块标记为已启用，`SearchPathW`/`CreateProcessW` 启动失败时不再让模块保持已启用且 tracing 开启的状态。
- 运行时：Light Switch 在计划模式切换为 `Off` 时改为停止调度服务而非重启，先发出 service-stop 事件让服务优雅退出，再走有界的 terminate 兜底，并从禁用注释中恢复了 `stop_worker_only`/`stop_service_if_running` 生命周期。
- 运行时：Light Switch 切换热键现在直接切换主题，而不是重新启动已停止的调度服务，同时移除了现已未使用的 `is_process_running` helper 和一个无用的计划模式局部变量。
- 运行时：Quick Access 现在在构建 launcher、coordinator 和 Settings dashboard 接线时不再携带未使用的 runner 提权状态；Light Switch 和 PowerDisplay 的直接切换操作从未使用它，因此移除了无用字段、coordinator 属性、接口成员和 `App.IsElevated` 参数。
- 重构：将 Light Switch 热键解析错误信息改为指向当前的 toggle-theme 快捷键，而非已移除的 force-dark 操作。
- 测试：为 Quick Access 提权状态移除、Light Switch 启动后再标记启用的顺序、计划 `Off` 时停止服务，以及切换热键直接切换的行为添加回归覆盖。
- 重构：将 Quick Access 和 Settings 序列化收敛到四个活动模块：`Awake`、`Light Switch`、`Monitor` 和 `PowerDisplay`。
- 隐私：从托管 Settings 和 Quick Access 层移除 telemetry 发送、telemetry 事件源和 `ManagedTelemetry` 项目引用。
- 隐私：删除非活动的 `ManagedTelemetry` 源码树和托管 telemetry base 文件，此前所有活动项目引用已移除。
- 隐私：将 Awake 和 PowerDisplay native module trace provider 改为 no-op 兼容钩子，与 Light Switch 保持一致。
- 隐私：将 LightSwitchService、MonitorModuleInterface 和 ModuleTemplate 的 trace 源码改为 no-op 运行时钩子，并移除其 telemetry include 路径或 `EtwTrace` 引用。
- 隐私：从活动 native module-interface trace 头文件和项目中移除剩余的 `TraceBase` 继承和 telemetry include 路径。
- 隐私：从 Awake 和 PowerDisplay 移除剩余的 no-op 托管 telemetry 调用和事件源类。
- 隐私：删除 runner settings telemetry worker 后，移除 PowerDisplay 的 settings telemetry IPC 事件和 module-interface 信号路径。
- 构建：活动输出现在会移除旧构建图遗留的 `PowerToys.ManagedTelemetry` 和 TraceEvent 支持二进制。
- 瘦身：将 `PowerToys.Interop` WinRT 和共享 IPC 常量裁剪到 Kit 的活动运行时表面，移除非活动 PowerToys Run、FancyZones、Advanced Paste、CmdPal、Keyboard Manager、鼠标工具、预览、Hosts、Workspaces 和 telemetry 事件名。
- 运行时：将活动的 Settings 终止 WinRT 投影从 `PowerToysRunnerTerminateSettingsEvent` 重命名为 `KitRunnerTerminateSettingsEvent`，底层 Kit 命名事件保持不变。
- 瘦身：删除非活动且仅供 AdvancedPaste 使用的 `LanguageModelProvider` 源码树，并移除其 AI provider 包 pin、provider UI metadata/helper、非序列化 AI enum helper、陈旧的 Foundry Local UI 字符串和陈旧的 `OpenAI` 第三方 notice 条目，同时保留历史 settings 序列化模型。
- UI：移除 Shortcut Conflict 窗口中针对非活动 AdvancedPaste、Mouse Without Borders、Peek 和 PowerToys Run settings 的特殊分支，同时保留通用的活动模块冲突处理流程。
- UI：将 `SettingsFactory` 收窄为显式的 Quick Access、LightSwitch 和 PowerDisplay 热键 settings，删除 shortcut-conflict 路径中的宽泛 `IHotkeyConfig` 反射发现和未使用 factory API。
- UI：从 `PageViewModelBase` 删除非活动 MouseUtils 冲突特殊分支，让活动 Settings 页面统一使用模块名匹配的冲突路径。
- 构建：将仍引用非活动 CmdPal、Mouse Without Borders 和 Advanced Paste 的 Settings 包引用注释改为当前 Settings 运行时依赖对齐说明。
- 瘦身：确认没有 Kit 项目引用后，移除仅服务于非活动 Registry Preview 的 `SkiaSharp.Views.WinUI` central package pin 和陈旧第三方 notice 条目。
- 瘦身：确认没有 Kit 项目引用 `Microsoft.CommandPalette.Extensions` 后，移除未使用的 Command Palette extension central package pin。
- 瘦身：确认没有 Kit 项目引用 `AdaptiveCards.ObjectModel.WinUI3`、`AdaptiveCards.Rendering.WinUI3`、`AdaptiveCards.Templating` 或 `Microsoft.Bot.AdaptiveExpressions.Core` 后，移除未使用的 Command Palette Adaptive Cards central package pins 和陈旧 AdaptiveCards 第三方 notice 条目。
- 瘦身：确认没有 Kit 项目引用 `Microsoft.WindowsPackageManager.ComInterop` 后，移除未使用的 Command Palette WinGet interop central package pin。
- 瘦身：确认没有 Kit 项目引用 `HtmlAgilityPack` 或 `ReverseMarkdown` 后，移除未使用的 AdvancedPaste Markdown conversion central package pins 和陈旧 ReverseMarkdown 第三方 notice 条目。
- 瘦身：确认没有 Kit 项目引用 `hyjiacan.pinyin4net`、`Mages` 或 `UnitsNet` 后，移除未使用的 PowerToys Run central package pins 和陈旧 PowerToys Run Mages 第三方 notice 段。
- 瘦身：确认本地 PowerToys-main 参考中 Wox/Window Walker 仅服务已删除 Launcher/CmdPal 路径、HexBox 仅服务已删除 Registry Preview 路径后，移除陈旧的 PowerToys Run Wox/Window Walker 和 Registry Preview HexBox utility notice 段。
- 瘦身：确认没有 Kit 项目引用 `HelixToolkit`、`HelixToolkit.Core.Wpf` 或 `UnicodeInformation` 后，移除未使用的 PreviewPane STL 和 PowerAccent central package pins。
- 瘦身：确认没有 Kit 项目引用 `Shmuelie.WinRTServer` 或 `ToolGood.Words.Pinyin` 后，移除未使用的 Command Palette toolkit/host central package pins 和陈旧 ToolGood.Words.Pinyin 第三方 notice 段。
- 瘦身：确认没有 Kit 项目引用 `ModernWpfUI`、`NJsonSchema`、`ScipBe.Common.Office.OneNote` 或 `SharpCompress` 后，移除仅服务于已删除 DSC、Workspaces/FancyZones、Peek 和 PowerToys Run OneNote 路径的 central package pins。
- 瘦身：确认没有 Kit 项目引用 `CommunityToolkit.WinUI.Collections`、`CommunityToolkit.WinUI.UI.Controls.DataGrid`、`ControlzEx`、`Interop.Microsoft.Office.Interop.OneNote`、`LazyCache`、`Microsoft.Toolkit.Uwp.Notifications`、`RtfPipe` 或 `WPF-UI` 后，移除仅服务于已删除 Hosts、Registry Preview、PowerToys Run、PowerAccent 和 RTF conversion 路径的 central package pins。
- 瘦身：确认没有 Kit 项目引用 `Microsoft.Graphics.Win2D`、`Microsoft.WindowsAppSDK.AI`、`NLog`、`NLog.Extensions.Logging`、`NLog.Schema`、`System.ClientModel`、`System.Numerics.Tensors` 或 `WyHash` 后，移除仅服务于已删除 Launcher、AI 和 CmdPal 路径的 central package pins；`Microsoft.Data.Sqlite` 保留用于 Monitor scan status storage，并删除陈旧 CmdPal WyHash 第三方 notice 段。
- 瘦身：确认 `PowerToys-main` 只在已删除 CmdPal、PreviewPane、Peek、installer 或 Registry Preview 路径中使用 `CalculatorEngineCommon`、`FilePreviewCommon`、Monaco 资产、`modulesRegistry.h` 和 shell-extension 注册 helper 后，删除这些 CmdPal Calculator 与 File Explorer/Peek 共享资产；同时移除未使用的 `UTF.Unknown` package pin、陈旧 NOTICE 段、File Explorer logger 常量，以及 Awake 中陈旧的 launcher logger 命名。
- 瘦身：删除旧 sibling Settings 资产树以及非活动 Settings 模型、源码、单元测试、资产、图标、控件、转换器和 OOBE ViewModel，不再把它们隐藏在项目排除规则后面。
- 策略：将 GPOWrapper 和 Settings GPO helper 策略表面裁剪到活动模块，以及仍保留的启动、更新和诊断策略读取器。
- 策略：将 ADMX/ADML 策略资产裁剪到同一套 Kit 2.0.1 活动策略表面。
- 运行时：删除上游 BugReportTool 源码，以及 runner、托盘、General 和 Quick Access 的启动路径，避免 Kit 收集非活动 PowerToys 模块状态。
- 构建：删除非活动的独立 module_loader 工具和孤立的 CmdPal 版本 props，直到 Command Palette 成为活动 Kit 模块。
- UI：Quick Access 现在使用当前 WinUI SystemBackdrop API，清除了已弃用 WinUIEx backdrop 造成的构建警告。
- UI：将 Quick Access 窗口标题从上游 `PowerToys Quick Access (Preview)` 改为 `Kit Quick Access`。
- 重构：改写共享模块接口和 Settings 分发注释，避免运行时代码继续把非活动 AdvancedPaste 或 PowerToys Run 特殊分支描述为当前行为。
- 构建：本地 sparse package 重新注册现在使用 package helper 生成并写入 `.user/PowerToysSparse.AppxManifest.xml` 的 publisher-adjusted manifest，不再要求开发者直接注册检入的 manifest。
- 构建：加固本地构建 helper，使 MSBuild 参数保持数组边界，Visual Studio 环境导入会缓存解析出的 MSBuild 路径并归一化 `PATH`，本地构建默认跳过 CopyOnWrite/RunVSTest SDK resolver 导入。
- 构建：加固签名 helper，加入 Windows SDK `signtool` 查找，默认使用当前用户证书信任，机器级根信任改为显式选择，并且默认只签 sparse package，除非显式指定目标或全部包。
- 重构：`UITestAutomation` 删除非活动 FancyZones、Hosts、Workspaces、PowerRename、Command Palette 和 Screen Ruler 启动目标；harness 现在指向 Kit 安装根目录、`Kit.exe`、Kit Settings 和四个活动模块可执行文件。
- 运行时：PowerDisplay runner IPC 启动现在会绕过独立 AppInstance 重定向，普通用户启动仍保留单实例行为；设置深链接现在启动 `Kit.exe`。
- 运行时：PowerDisplay 切换现在始终使用 runner 拥有的 `kit_power_display_` 命名管道，而不是启动无参数独立实例；WinUI 窗口创建前的早期管道消息会被缓存，并且管道写入失败后会重启自有 IPC 管道再重试一次。
- 运行时：Common 和 PowerDisplay Settings 深度链接现在只启动 `Kit.exe`；Kit 不再从 Settings 或模块设置链接回退到已安装的上游 `PowerToys.exe`。
- 重构：将 `ModuleHelper` 的启用状态、图标、标签以及 IPC/settings 模块键行为收窄到活动 Kit 模块和 General settings，同时只在兼容 DTO 中保留历史 module-key 映射。
- 测试：Kit UI 自动化清理现在按当前 Kit 输出或安装根目录限定路径，因此 `PowerToys.Settings.exe` 等活动模块可执行文件名不会对已安装的官方 PowerToys 构建执行全局进程终止。
- 构建：`.slnf` 本地构建现在遵守 `-RestoreOnly`，构建脚本默认属性检测识别 `/property:` 覆盖，直接 package 签名入口可以选择 `-RequireMachineRoot`，共享 native `version.vcxproj` 使用 `/FS` 避免 `Version.pdb` 写入竞争。
- 运行时：PowerDisplay 管道启动现在将 `ERROR_PIPE_CONNECTED` 视为客户端已连接，模块销毁会等待 runner 拥有的子进程停止路径执行完毕，独立启动重定向也改为有限 COM 等待而不是无限等待。
- 瘦身：删除剩余未被活动 Kit 页面引用的非活动 Keyboard Manager、File Explorer add-ons、Mouse utilities、Screen Ruler、Peek、Workspaces 和 Hosts Settings 资源字符串。
- 运行时：Settings 深度链接现在使用 Kit-only 安装路径解析器；保留的上游兼容 `PowerToys.exe` 解析器只用于复制模块兼容 helper，不再被 Kit Settings 链接使用。
- 运行时：runner 现在遵守 `enable_quick_access` 通用设置，不再强制关闭 Quick Access；后台更新 toast 也会遵守 Settings 中的通知开关。
- 运行时：Quick Access 在 runner IPC 更新失败时会回滚模块开关，避免 UI 状态和真实模块状态分离。
- 运行时：Awake 模块销毁现在会通知子进程退出、等待关闭；信号路径失败时使用有界 terminate fallback，并在 module interface 删除前关闭 process/thread handles。
- 瘦身：从 Settings 兼容模型中移除非活动 CmdPal package-state 探测，并删除剩余非活动 Settings 资源字符串和未使用的 VariantAssignment package pins。
- 瘦身：从活动 Settings 资源文件中删除剩余非活动 File Explorer Preview、Shortcut Guide activation、Screen Ruler 和 ZoomIt picker 资源字符串。
- 构建：XAML search index generation 现在排除 `SearchResultsPage` 和 `ShortcutConflictWindow`，生成的 Settings 搜索数据只指向可导航的 Settings 页面。
- 运行时：Settings 启动失败时现在会在返回前清理 launch-in-progress guard，避免缺失或启动失败的 Settings 进程阻断后续打开尝试。
- 运行时：Settings 启动现在会在创建 launcher 线程前原子抢占 launch-in-progress guard，并保持该 guard 直到 runner/settings IPC 已启动且 Settings 进程 ID 已注册；如果 token 或 IPC 设置无法继续，会终止已创建的 Settings 子进程。
- 运行时：LightSwitch 现在会在有界 terminate fallback 前通知具名 service-stop event，并在模块销毁时关闭所有模块拥有的 event handles。
- 瘦身：移除已禁用的 LightSwitch Force Light/Force Dark UI 注释、自定义 action 管线，以及未使用的 force-mode event handles，使模块只暴露活动 toggle 路径。
- 瘦身：Settings 命令行 `set`/`get` 解析现在只允许 General 以及活动的 `Awake`、`LightSwitch`、`Monitor` 和 `PowerDisplay` 设置模块，并拒绝 Mouse Without Borders 等非活动 enabled-state key。
- 运行时：Light Switch 和 PowerDisplay 现在是 `EnabledModules` 中显式默认启用的活动模块，Monitor 仍保持默认关闭直到用户启用。
- 测试：新增 PowerDisplay 管道早连接、同步 process-manager stop、有界重定向等待、Kit-only 深度链接解析器、更丰富 UI 自动化清理结果报告，以及扩大非活动资源清理范围的回归覆盖。
- 测试：新增 Quick Access 设置/IPC 回滚、update-toast 通知开关、Awake 关闭清理、CmdPal package 探测移除、sparse package helper 输出、签名 helper 默认值、非活动资源清理、search-index 页面排除、Settings 启动 guard 清理和 IPC 设置失败清理、Settings 命令行活动模块 allowlist、LightSwitch service-stop 生命周期、已禁用 force-mode 移除，以及未使用 package pin 移除的回归覆盖。
- 构建：XAML search index builder 不再携带非活动上游模块图标和 panel 兜底，活动页面图标改为从 Settings XAML 派生。
- 运行时：从 runner 键盘钩子和模块接口中移除非活动的 Shortcut Guide Win-key 跟踪路径。
- 运行时：删除 pressed-key 定时器后，移除键盘钩子的 no-op 窗口注册路径。
- 隐私：删除非活动的 settings telemetry worker 源文件和 runner 项目 filters 条目。
- 测试：删除仍指向已移除 OOBE 和 PowerToys 表面的非活动 Settings UI test 项目。
- 构建：从 `Kit.slnx` 移除 DSC 项目后，删除非活动的 DSC 源码树和 manifest 生成脚本。
- 构建：删除只供 DSC 使用的 Settings `setAdditional` 命令行入口，因为 DSC 生成已移除。
- 瘦身：删除已移除模块页面和 OOBE 表面的非活动 Settings UI 资源字符串。
- 运行时：从 runner 和 Settings 入口点移除已禁用的 OOBE/SCOOBE 启动标志管线。
- 瘦身：移除未使用的 OOBE/SCOOBE SettingsAPI 状态 helper、备份规则、残留资源和 XAML 样式。
- 瘦身：将备份/恢复默认值裁剪到活动 Kit 设置表面，删除非活动的 Keyboard Manager、FancyZones、Workspaces、PowerToys Run 恢复规则以及 PowerToys Run 插件修正代码路径。
- 构建：Settings 和 Quick Access 会从共享 WinUI 输出中移除陈旧的非活动 Settings 资产，Quick Access 只复制活动 Settings 图标。
- 测试：新增旧 Settings 资产副本删除和 ADMX/ADML 策略资产的回归覆盖。
- 测试：新增活动模块 Quick Access 边界、非活动 Settings 表面删除、GPO 策略裁剪、BugReportTool 删除、陈旧输出清理、托管应用无 telemetry 引用、活动托管模块无 telemetry 发送、已删除托管 telemetry 源码、活动 native module no-op trace provider、无 telemetry 构建目标和头文件、ModuleTemplate no-op trace 默认值、PowerDisplay settings telemetry IPC 删除、`PowerToys.Interop` IPC 常量表面裁剪、Kit 命名 Settings 终止投影、AdvancedPaste AI provider 源码/包/UI/enum helper 残留删除、Shortcut Conflict 非活动模块特殊分支移除、显式 SettingsFactory 热键边界、非活动 MouseUtils page conflict branch 删除、Settings 包引用注释清理、仅供 Registry Preview 使用的 SkiaSharp 包 pin 移除、Command Palette extension 包 pin 移除、Command Palette Adaptive Cards 包 pin 移除、Command Palette WinGet interop 包 pin 移除、AdvancedPaste Markdown conversion 包 pin 移除、PowerToys Run 包 pin 移除、已删除 PowerToys Run 和 Registry Preview utility notice 段、PreviewPane STL 和 PowerAccent 包 pin 移除、Command Palette toolkit/host 包 pin 移除、deleted-module package pin removal、deleted-utility package pin removal、deleted Launcher/AI/CmdPal package pin removal，以及已删除 Preview/Peek/CmdPal 共享资产的回归覆盖。
- 测试：新增 Kit UI-test 启动目标、按路径限定的清理、活动模块 module key、Common 和 PowerDisplay `Kit.exe` 设置链接、PowerDisplay runner IPC 单实例行为、早期管道消息缓存、管道写入重试，以及构建/签名 helper 稳定性默认值的回归覆盖。

### 1.2.0

- 版本：将 Kit 提升到 `1.2.0`。
- 更新：加固仅检查更新的 Kit release 调度逻辑，遇到未来时间的 last-check 值会重新检查，而不是触发后台紧循环。
- 文档：同步 README 版本元数据和 changelog 发布记录。
- 测试：更新 README 到 changelog 文档拆分后的版本元数据覆盖。

### 1.1.6

- 通用：将 General 顶部的版本/更新区域恢复为 PowerToys-main 风格，同时保持 Kit 的更新边界为仅检查。
- 通用：将更新结果提示移动到版本/更新 expander 下方，让检查中的 "Checking for updates" 行沿用上游布局。
- 通用：移除底部 About 卡片，因为版本号已经显示在更新区域中。
- 更新：继续使用 `https://github.com/guijianchou/Kit/releases` 作为 Kit release 链接，并保持自动下载/安装入口隐藏。
- 测试：更新 `1.1.6` 版本元数据覆盖，并新增 General 更新/About 布局清理的回归检查。

### 1.1.5

- 更新：将 release 检查重新收敛到上游 `UpdateState.json` 边界；runner 负责检查 GitHub 并写入状态，Settings 只监听并重载该状态。
- 设置：手动检查会保持 "Checking for updates" 状态，直到监听到更新状态文件里的新结果或超时，避免缓存状态覆盖正在进行的检查。
- 设置：检查期间禁用重复点击 Check for updates；仅在发现新版本时显示 release 链接。
- 构建：让共享 update-state 存储可以在 runner 中直接编译，不需要拉回完整 updater 项目。
- 测试：新增上游风格 update-state 边界、缓存状态竞态保护，以及 `1.1.5` README/版本/开发日志元数据回归覆盖。

### 1.1.4

- 更新：强制 GitHub release 检查绕过 HTTP 缓存，避免断网后的手动检查复用旧缓存并误报"已是最新"。
- 设置：避免陈旧缓存的"已是最新"状态覆盖正在进行的手动检查结果。
- 测试：新增 no-cache release 检查，以及 `1.1.4` README/版本/开发日志元数据回归覆盖。

### 1.1.3

- 通用：在 About 中添加 GitHub 仓库链接和手动检查更新入口，并与版本文本左对齐。
- 更新：新增仅检查的 GitHub release 检查，目标为 `https://github.com/guijianchou/Kit/releases`，后台每日检查一次，仅在有新版本时弹出 toast。
- 更新：保持 Kit 的更新边界为仅检查，不会自动下载、安装或启动更新程序。
- 设置：将 About 中的版本号和仓库文本从 caption 字号提升到 body 字号。
- 测试：为 Kit release 检查 IPC 路径、About 反馈状态和 `1.1.3` README/版本元数据添加回归覆盖。

### 1.1.2

- 启动：通过重用已加载的通用设置对象进行初始模块启用，而不是读取设置两次，减少了启动和首帧工作。
- 启动：从 Kit 运行器启动中删除了非活动的 OOBE/SCOOBE 版本状态读取和写入。
- 托盘：在托盘初始化期间停止读取 `UpdateState.json`，同时保持更新徽章 API 可用于任何未来的显式更新程序状态集成。
- 设置：将通用页面诊断清理、备份试运行刷新和搜索索引构建推迟到首帧之后。
- 主页：从主页快捷方式卡中隐藏了 Monitor 的仅状态激活行，因此 Monitor 不再显示为仅快捷方式模块，同时它仍然在模块列表、设置页面和快速访问设置回退中可用。
- 测试：为启动/加载优化边界、Monitor 主页快捷方式过滤以及 `1.1.2` 的更新版本元数据检查添加了回归覆盖。

### 1.1.1

- 构建：将 Kit 设置/通用 UI 构建层与本地 PowerToys-main .NET 10 基线对齐，包括共享的 CsWinRT 目标框架、快速访问、设置 UI 控件、通用 UI 控件、UITestAutomation 和中央包固定。
- 构建脚本和开发者文档现在引用 .NET 10 目标框架用于设置发布和 PowerToys Run 插件检查清单指导。
- 设置：添加了回归覆盖，以便 .NET 10 构建层、README 版本元数据和 Kit 的禁用更新程序/遥测边界不会悄悄漂移。
- 更新程序边界：Kit 保留系统托盘更新徽章渲染用于现有的 Kit 更新状态，但自动更新检查、下载、更新启动和遥测保持禁用。

### 1.1.0

- 将 PowerDisplay 导入到活动 Kit 模块集中，包括运行器加载、解决方案构建条目、设置导航、仪表板元数据、快速访问操作、序列化和 LightSwitch 配置文件路由。
- 设置：跨不同实用工具的多个 UI 和可用性改进。
- 通用：简化了默认模块状态，以便新安装以更轻的初始体验开始。
- 系统托盘图标：更新了单色 PowerToys 系统托盘图标，并保留了现有 Kit 更新状态的更新徽章渲染；自动更新检查和下载保持禁用。
- PowerDisplay 现在使用 Kit 应用数据路径和 Kit 前缀的运行时事件，因此它不与已安装的官方 PowerToys 构建共享状态或命名事件。

### 1.0.4

- Monitor 立即扫描现在遵循来自 `%LOCALAPPDATA%\Kit\Monitor\scan-progress.json` 的工作器报告进度和命名的扫描完成事件，而不是依赖于设置本地进度计时器。
- Monitor 在每次立即扫描请求之前清除陈旧的手动扫描进度，以便设置页面无法重用旧的已完成或临时进度状态。
- Monitor 工作器从扫描管道写入进度快照，包括阶段、已处理/总文件计数、完成时间和最终记录计数。
- Monitor 模块接口现在从模块输出目录解析工作器，并在调试输出没有 apphost `PowerToys.Monitor.exe` 时回退到 `dotnet.exe "PowerToys.Monitor.dll"`。
- 为 Monitor 进度文件报告、设置进度消费和模块接口工作器启动回退添加了回归覆盖。

### 1.0.3

- 发布构建在 `Kit.exe` 构建后从运行时输出中修剪本机链接工件（`*.lib`、`*.exp` 和静态库分析标记）。
- 发布构建从活动 Kit 输出中删除非英语运行时卫星文件夹和非活动 AI 模型提供程序工件，与托管卫星修剪匹配。
- 添加了 `tools\build\clean-stale-versions.ps1` 用于显式清理旧版本输出文件夹，同时保留活动版本、`Debug` 和 `Release`。
- 添加了 `tools\build\verify-runtime-artifacts.ps1` 以检查版本化或 `Release` 输出中的链接工件、PDB、Foundry 资产和非英语区域设置文件夹。
- 从 `Common.UI` 中删除了未使用的 WPF/WinForms 依赖项，以便设置和快速访问不会通过该共享库拉取 WPF 运行时程序集。
- 删除了非活动的设置模块源/XAML 文件，而不是将它们隐藏在 `Compile Remove` 和 `Page Remove` 规则后面。
- 从 `Kit.slnx` 中修剪了非活动的通用、DSC 和未使用的 Awake 服务项目，同时保留 `Common.Search`，因为设置搜索仍在使用它。
- 快速访问现在在可见磁贴没有直接启动器操作时打开模块的设置页面，包括 Monitor。
