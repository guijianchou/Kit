using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kit.AIHubLib.Services;
using Kit.Settings.UI;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.ViewModels;
using Kit.Settings.UI.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

internal static partial class AiHubUxSmoke
{
    private static readonly bool LoadingBaseline = Environment.GetEnvironmentVariable("KIT_LOADING_BASELINE") == "1";
    private static async Task CheckFirstOpenAndTabs()
    {
        using var heartbeat = new LoadingHeartbeat();
        try
        {
            await CheckFirstOpenAndTabsCore(heartbeat);
        }
        finally
        {
            heartbeat.Report("entire loading scenario");
        }
    }

    private static async Task CheckFirstOpenAndTabsCore(LoadingHeartbeat heartbeat)
    {
        string historyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kit", "AiHub", "State", "audit_history.json");
        Require(new FileInfo(historyPath).Length >= 11_000_000, "First-open regression requires a large synthetic history.");
        var watch = Stopwatch.StartNew();
        Require(NavigationService.Navigate(typeof(AIHubPage)), "Could not open AI Hub.");
        var page = (AIHubPage)NavigationService.Frame.Content;
        var vm = page.ViewModel;
        // Observe readiness independently: waiting for optional tab warmup must
        // not be counted as history restoration latency in either binary.
        Task<long> historyReady = ObserveHistoryReady();
        async Task<long> ObserveHistoryReady()
        {
            await WaitUntil(() => vm.AllIssues.Count == 120 && vm.OverviewFindings.Count == 120);
            heartbeat.Mark("history ready");
            return watch.ElapsedMilliseconds;
        }
        heartbeat.Observe(page);
        heartbeat.Mark("Navigate returned");
        long navigationMilliseconds = watch.ElapsedMilliseconds;
        Require(Tab(page, 0) == null && Tab(page, 1) == null && Tab(page, 2) == null,
            "First navigation must construct the shell before any heavy tab subtree.");
        Require(Field<object>(page, "AiHubFindingDetails") == null, "Unopened finding details must not be constructed on navigation.");
        Require(!Field<Lazy<CacheCleanupService>>(vm, "_cacheCleanupService").IsValueCreated,
            "Opening AI Hub must not enumerate browser profiles for the cleanup service.");

        await WaitUntil(() => page.IsLoaded);
        await WaitUntil(() => Tab(page, 0) is { IsLoaded: true });
        long firstTabMilliseconds = watch.ElapsedMilliseconds;
        if (!LoadingBaseline)
        {
            Require(Tab(page, 1) == null, "The unvisited analysis tab must not be created with the first selected tab.");
            await NextRendering();
            Require(Tab(page, 1) == null, "The first selected-tab frame must not immediately create the unused tab.");
            Require(Field<object>(page, "AuditHistoryContent") == null, "The unopened history flyout must not construct its calendar.");
        }
        long historyReadyMilliseconds = await historyReady;
        await WaitUntil(() => Tab(page, 1) != null);
        long warmupMilliseconds = watch.ElapsedMilliseconds;
        Require(Tab(page, 2) == null, "Warmup must retain only analysis tabs; an unvisited editor must stay unloaded.");
        foreach (string name in new[] { "AuditFindingsCard", "AuditReportContent", "OptimizationHistoryContent", "InventoryPanel" })
        {
            Require(Field<object>(page, name) == null, "First open must leave unused/collapsed content unloaded: " + name);
        }

        if (!LoadingBaseline)
        {
            int changes = 0;
            NotifyCollectionChangedEventHandler changed = (_, _) => changes++;
            vm.OverviewFindings.CollectionChanged += changed;
            try
            {
                vm.SetSeverityFilter("High");
                Require(changes == 1 && vm.OverviewFindings.Count == 120, "Filtering a large restored result must publish one batch without dropping findings.");
                changes = 0;
                vm.SetSeverityFilter("All");
                Require(changes == 1 && vm.OverviewFindings.Count == 120, "Restoring all findings must publish one batch.");
            }
            finally { vm.OverviewFindings.CollectionChanged -= changed; }
        }
        Require(vm.AllIssues.All(issue => issue.IsHigh && issue.Title.StartsWith("First-open synthetic finding", StringComparison.Ordinal)),
            "Large-history restoration must preserve every finding and the observed error risk floor.");
        Log($"AIHub first-open: history={new FileInfo(historyPath).Length} bytes, navigate={navigationMilliseconds} ms, first tab={firstTabMilliseconds} ms, history ready={historyReadyMilliseconds} ms, unused tab warm={warmupMilliseconds} ms; no cleanup enumeration or eager editor/details PASS");
        heartbeat.Report("first open and large history");
        if (!LoadingBaseline) await CheckDeferredHistoryFlyout(page);

        var audit = Tab(page, 0);
        var optimization = Tab(page, 1);
        var sections = (Selector)page.FindName("AiHubSections");
        vm.AuditResultViewIndex = 1;
        await NextRendering();
        var findings = Field<FrameworkElement>(page, "AuditFindingsCard");
        Require(findings is { IsLoaded: true }, "Selecting findings must construct the current result view.");
        vm.AuditResultViewIndex = 0;
        Require(ReferenceEquals(findings, Field<FrameworkElement>(page, "AuditFindingsCard")),
            "Leaving findings must retain its controls and filters.");
        sections.SelectedIndex = 1;
        if (!LoadingBaseline)
        {
            Require(Field<object>(page, "OptimizationDirectorySummaryContent") == null, "Collapsed directory summaries must stay unloaded.");
            vm.UserDirectorySummaries.Add("Synthetic directory summary");
            var directories = (Expander)page.FindName("OptimizationDirectoriesExpander");
            directories.IsExpanded = true;
            var content = Field<FrameworkElement>(page, "OptimizationDirectorySummaryContent");
            Require(content != null, "Expanding directory summaries must create their current contents.");
            directories.IsExpanded = false;
            Require(ReferenceEquals(content, Field<FrameworkElement>(page, "OptimizationDirectorySummaryContent")), "Directory summaries must survive collapse.");
            vm.UserDirectorySummaries.Clear();
        }
        foreach ((string expanderName, string contentName) in new[]
        {
            ("OptimizationHistoryExpander", "OptimizationHistoryContent"),
            ("InventoryExpander", "InventoryPanel"),
        })
        {
            var expander = (Expander)page.FindName(expanderName);
            expander.IsExpanded = true;
            var content = Field<FrameworkElement>(page, contentName);
            Require(content != null, "Expanding must materialize " + contentName);
            expander.IsExpanded = false;
            Require(ReferenceEquals(content, Field<FrameworkElement>(page, contentName)),
                "Collapsing must retain " + contentName);
        }

        sections.SelectedIndex = 2;
        Log($"AIHub policy before first realization: loaded={vm.AiHub.PoliciesLoaded}, selected={vm.AiHub.ActivePolicyIndex}, dirty={vm.AiHub.IsCurrentPolicyDirty}, modelLength={vm.AiHub.CurrentPolicyContent.Length}");
        Require(Tab(page, 2) == null, "The first task-policy click must yield before constructing its editor.");
        var inputTurn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () => inputTurn.TrySetResult(Tab(page, 2) == null));
        Require(await inputTurn.Task.WaitAsync(TimeSpan.FromSeconds(5)), "Normal-priority UI work must run before deferred editor construction.");
        await WaitUntil(() => Tab(page, 2) is { IsLoaded: true } && vm.AiHub.PoliciesLoaded && !vm.AiHub.IsBusy);
        var editor = (TextBox)page.FindName("AiTaskPolicyContentBox");
        var policy = Tab(page, 2);
        Log($"AIHub policy editor constructed: editorLoaded={editor.IsLoaded}, editorReady={Field<bool>(page, "_taskPolicyEditorReady")}, loaded={vm.AiHub.PoliciesLoaded}, selected={vm.AiHub.ActivePolicyIndex}, dirty={vm.AiHub.IsCurrentPolicyDirty}, modelLength={vm.AiHub.CurrentPolicyContent.Length}, editorLength={editor.Text.Length}");
        await WaitUntil(() => editor.IsLoaded && Field<bool>(page, "_taskPolicyEditorReady"));
        Require(Field<object>(page, "AiTaskPolicyPreviewHost") == null, "Editing must not construct or parse the hidden Markdown preview.");
        int policyIndex = vm.AiHub.ActivePolicyIndex;
        object[] policyDrafts = Field<object[]>(vm.AiHub, "_policyDrafts");
        string saved = Field<string>(policyDrafts[policyIndex], "_savedContent");
        Log($"AIHub policy initial saved baseline: savedLength={saved.Length}, modelLength={vm.AiHub.CurrentPolicyContent.Length}, editorLength={editor.Text.Length}, dirty={vm.AiHub.IsCurrentPolicyDirty}, modelMatchesSaved={NormalizeNewlines(vm.AiHub.CurrentPolicyContent) == NormalizeNewlines(saved)}, editorMatchesSaved={NormalizeNewlines(editor.Text) == NormalizeNewlines(saved)}");
        Require(!vm.AiHub.IsCurrentPolicyDirty && NormalizeNewlines(saved) == NormalizeNewlines(vm.AiHub.CurrentPolicyContent)
            && NormalizeNewlines(editor.Text) == NormalizeNewlines(saved),
            "Initial editor text must represent the saved policy before drafting.");
        string draft = saved + "\n<!-- loading smoke unsaved draft -->";
        editor.Text = draft;
        var snapshot = vm.AllIssues.ToArray();
        var mode = (Selector)page.FindName("AiTaskPolicyModeSegmented");
        mode.SelectedIndex = 1;
        var preview = (CommunityToolkit.WinUI.Controls.MarkdownTextBlock)page.FindName("AiTaskPolicyPreview");
        Require(NormalizeNewlines(preview.Text) == NormalizeNewlines(draft), "First preview must display the current unsaved draft.");
        mode.SelectedIndex = 0;
        editor.Text = draft + "\nsecond edit";
        Require(NormalizeNewlines(preview.Text) == NormalizeNewlines(draft), "Hidden Markdown must not reparse every edit.");
        mode.SelectedIndex = 1;
        Require(NormalizeNewlines(preview.Text) == NormalizeNewlines(editor.Text), "Returning to preview must publish the newest draft.");
        mode.SelectedIndex = 0;

        for (int cycle = 0; cycle < 3; cycle++)
        {
            foreach (int tab in new[] { 0, 1, 2 })
            {
                watch.Restart();
                sections.SelectedIndex = tab;
                long selectionMilliseconds = watch.ElapsedMilliseconds;
                await NextRendering();
                Require(ReferenceEquals(audit, Tab(page, 0)) && ReferenceEquals(optimization, Tab(page, 1)) && ReferenceEquals(policy, Tab(page, 2)),
                    "Warm tab switching must retain every realized panel.");
                Require(Tab(page, tab).Visibility == Visibility.Visible && snapshot.SequenceEqual(vm.AllIssues),
                    "Tab switching must preserve the selected panel and authoritative results.");
                Log($"AIHub warm tab {tab}: selection={selectionMilliseconds} ms, next frame={watch.ElapsedMilliseconds} ms");
            }
        }

        Require(NormalizeNewlines(editor.Text) == NormalizeNewlines(draft + "\nsecond edit") && vm.AiHub.IsCurrentPolicyDirty,
            "Warm tabs must retain the editor and its unsaved draft.");
        await Navigate(typeof(GeneralPage));
        await Navigate(typeof(AIHubPage));
        Require(ReferenceEquals(page, NavigationService.Frame.Content) && ReferenceEquals(editor, page.FindName("AiTaskPolicyContentBox")),
            "Sidebar return must reuse the same page and draft editor.");
        Log($"AIHub discard before gate: policy={vm.AiHub.ActivePolicyIndex}, loaded={vm.AiHub.PoliciesLoaded}, busy={vm.AiHub.IsBusy}, canToggle={vm.AiHub.CanToggle}, canEdit={vm.AiHub.CanEditPolicies}, dirty={vm.AiHub.IsCurrentPolicyDirty}, savedLength={saved.Length}, modelLength={vm.AiHub.CurrentPolicyContent.Length}, editorLength={editor.Text.Length}");
        // General can refresh the shared service asynchronously. Respect the same
        // enabled gate as the real Discard button before testing the command.
        await WaitUntil(() => vm.AiHub.CanEditPolicies);
        Require(vm.AiHub.ActivePolicyIndex == policyIndex && vm.AiHub.DiscardActivePolicyCommand.CanExecute(null),
            "Returning from General must retain the selected dirty policy and enable Discard after initialization.");
        vm.AiHub.DiscardActivePolicyCommand.Execute(null);
        Log($"AIHub discard after command: policy={vm.AiHub.ActivePolicyIndex}, dirty={vm.AiHub.IsCurrentPolicyDirty}, modelMatchesSaved={NormalizeNewlines(vm.AiHub.CurrentPolicyContent) == NormalizeNewlines(saved)}, editorMatchesModel={NormalizeNewlines(editor.Text) == NormalizeNewlines(vm.AiHub.CurrentPolicyContent)}");
        Require(!vm.AiHub.IsCurrentPolicyDirty && NormalizeNewlines(vm.AiHub.CurrentPolicyContent) == NormalizeNewlines(saved),
            "Discard must synchronously restore the saved model before updating the editor.");
        Require(NormalizeNewlines(editor.Text) == NormalizeNewlines(saved), "Discard must restore the original saved policy.");
        Require(!Field<Lazy<CacheCleanupService>>(vm, "_cacheCleanupService").IsValueCreated,
            "Tab warmup and optimization history must never construct the filesystem scanner.");
        Log("AIHub first unvisited tab yields to input; warm tabs and sidebar retain controls, findings and drafts; preview parses only when shown PASS");
        if (!LoadingBaseline) await CheckDeferredAuditReadAndRetry(page, historyPath);
    }

    private static async Task CheckDeferredAuditReadAndRetry(AIHubPage page, string historyPath)
    {
        var general = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default);
        var module = SettingsRepository<AIHubSettings>.GetInstance(SettingsUtils.Default);
        int previousTab = module.SettingsConfig.Properties.ActiveTabIndex.Value;
        try
        {
            module.SettingsConfig.Properties.ActiveTabIndex.Value = 1;
            using var cold = new AIHubPageViewModel(general, module, _ => 0);
            await (Task)typeof(AIHubPageViewModel).GetProperty("Initialization", PrivateInstance).GetValue(cold);
            await NextRendering();
            Require(cold.ActiveTabIndex == 1 && Field<object>(cold, "_auditHistoryStorageTask") == null,
                "Starting on system optimization must leave audit storage unopened.");
            cold.ActiveTabIndex = 0;
            await WaitUntil(() => cold.AllIssues.Count == 120);
            long generation = Field<long>(cold, "_auditHistoryGeneration");
            cold.ActiveTabIndex = 1;
            cold.ActiveTabIndex = 0;
            Require(Field<long>(cold, "_auditHistoryGeneration") == generation, "Returning to the audit tab must reuse the restored audit.");
        }
        finally { module.SettingsConfig.Properties.ActiveTabIndex.Value = previousTab; }

        var vm = page.ViewModel;
        vm.ActiveTabIndex = 0;
        var goodBytes = await File.ReadAllBytesAsync(historyPath);
        var lastDate = vm.SelectedAuditDate.Value;
        DateTimeOffset requested = lastDate.AddDays(-2);
        var findings = vm.AllIssues.ToArray();
        string label = vm.SelectedAuditLabel, report = vm.AiReportSummaryText, stats = vm.ActivityScansText;
        bool wasEnabled = general.SettingsConfig.Enabled.AiHub;
        bool CanRetry() => (bool)typeof(AIHubPageViewModel).GetProperty("CanRetryAuditHistory").GetValue(vm);
        var retry = (System.Windows.Input.ICommand)typeof(AIHubPageViewModel).GetProperty("RetryAuditHistoryCommand").GetValue(vm);
        var button = (DropDownButton)page.FindName("AuditHistoryDropDown");
        var popup = (Flyout)button.Flyout;
        try
        {
            general.SettingsConfig.Enabled.AiHub = true;
            vm.RefreshEnabledState();
            await OpenHistoryPopup(button, popup);
            var calendar = ((StackPanel)popup.Content).Children.OfType<CalendarDatePicker>().Single();
            await File.WriteAllTextAsync(historyPath, "{");
            calendar.Date = requested;
            await WaitUntil(CanRetry);
            Require(vm.SelectedAuditDate == lastDate && calendar.Date?.Date == lastDate.Date && vm.SelectedAuditLabel == label
                && findings.SequenceEqual(vm.AllIssues) && vm.HasAiReport && vm.AiReportSummaryText == report && vm.ActivityScansText == stats,
                "A failed date selection must preserve the displayed date, report, statistics and findings.");
            Require(vm.IsStatusOpen && vm.StatusSeverity == InfoBarSeverity.Warning && retry.CanExecute(null),
                "A failed read must show a retryable warning.");
            await File.WriteAllBytesAsync(historyPath, goodBytes);
            retry.Execute(null);
            await WaitUntil(() => vm.SelectedAuditDate?.Date == requested.Date && calendar.Date?.Date == requested.Date);
            Require(vm.AllIssues.Count == 120 && !CanRetry(), "Retry must load the date whose read failed.");
        }
        finally
        {
            popup.Hide();
            general.SettingsConfig.Enabled.AiHub = wasEnabled;
            vm.RefreshEnabledState();
            await File.WriteAllBytesAsync(historyPath, goodBytes);
        }
        Log("AIHub persisted optimization skips audit history; first audit restores once; corrupt date read preserves report and calendar, retry loads the requested date PASS");
    }

    private static FrameworkElement Tab(AIHubPage page, int index) =>
        Field<FrameworkElement>(page, index == 0 ? "AuditPanel" : index == 1 ? "OptimizationPanel" : "TaskPolicyPanel");

    private static async Task CheckDeferredHistoryFlyout(AIHubPage page)
    {
        var button = (DropDownButton)page.FindName("AuditHistoryDropDown");
        var flyout = (Flyout)button.Flyout;
        var selectedDate = page.ViewModel.SelectedAuditDate;
        long generation = Field<long>(page.ViewModel, "_auditHistoryGeneration");
        var general = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default);
        bool wasEnabled = general.SettingsConfig.Enabled.AiHub;
        Require(Field<object>(page, "AuditHistoryContent") == null, "The history popup must start without a calendar subtree.");
        try
        {
            general.SettingsConfig.Enabled.AiHub = true;
            page.ViewModel.RefreshEnabledState();
            await OpenHistoryPopup(button, flyout);
            var content = (StackPanel)flyout.Content;
            var calendar = content.Children.OfType<CalendarDatePicker>().Single();
            Require(ReferenceEquals(content, Field<FrameworkElement>(page, "AuditHistoryContent")) && calendar.IsLoaded,
                "Opening history must attach the deferred calendar to the real popup.");
            Require(calendar.Date?.Date == selectedDate?.Date && calendar.MaxDate.Date == page.ViewModel.LatestSelectableAuditDate.Date,
                "The deferred calendar must show the selected history date and its current upper bound.");
            Require(page.ViewModel.SelectedAuditDate == selectedDate && Field<long>(page.ViewModel, "_auditHistoryGeneration") == generation,
                "Opening history must not change the selected date or initiate another history read.");
            await CloseHistoryPopup(flyout);
            await OpenHistoryPopup(button, flyout);
            Require(ReferenceEquals(content, flyout.Content) && ReferenceEquals(calendar, content.Children.OfType<CalendarDatePicker>().Single())
                && calendar.Date?.Date == selectedDate?.Date,
                "Closing and reopening history must retain its calendar and selected date.");
            Log("AIHub history flyout: native open realizes calendar, date unchanged, close/reopen retains controls PASS");
        }
        finally
        {
            try { await CloseHistoryPopup(flyout); }
            finally
            {
                general.SettingsConfig.Enabled.AiHub = wasEnabled;
                page.ViewModel.RefreshEnabledState();
            }
        }
    }

    private static async Task OpenHistoryPopup(DropDownButton button, Flyout flyout)
    {
        button.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 0.5 });
        await NextRendering();
        Require(button.IsEnabled && button.IsLoaded && button.XamlRoot != null, "Audit history requires an enabled, loaded anchor.");
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnOpened(object sender, object args) => opened.TrySetResult();
        flyout.Opened += OnOpened;
        try
        {
            flyout.ShowAt(button);
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(8));
            await WaitUntil(() => flyout.IsOpen && flyout.Content is FrameworkElement { IsLoaded: true });
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException($"History popup open did not settle: opened={opened.Task.IsCompleted}, isOpen={flyout.IsOpen}, content={flyout.Content?.GetType().Name}, loaded={(flyout.Content as FrameworkElement)?.IsLoaded}, enabled={button.IsEnabled}.", ex);
        }
        finally { flyout.Opened -= OnOpened; }
    }

    private static async Task CloseHistoryPopup(Flyout flyout)
    {
        if (!flyout.IsOpen) return;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnClosed(object sender, object args) => closed.TrySetResult();
        flyout.Closed += OnClosed;
        try
        {
            flyout.Hide();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(8));
            Require(!flyout.IsOpen, "The history popup must close before another open.");
        }
        finally { flyout.Closed -= OnClosed; }
    }

    private sealed class LoadingHeartbeat : IDisposable
    {
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private readonly Stopwatch _elapsed = Stopwatch.StartNew();
        private readonly List<string> _observations = new();
        private readonly List<FrameworkElement> _shellElements = new();
        private bool _firstRenderObserved;
        private AIHubPage _page;
        private string _state;
        private string _lastPhase = "before navigation";
        private int _reportedObservations;
        private double _previous;
        private double _maximumGap;
        private int _samples;

        internal LoadingHeartbeat()
        {
            _timer.Tick += OnTick;
            _timer.Start();
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            if (_page != null)
            {
                _page.Loaded -= OnLoaded;
                _page.LayoutUpdated -= OnLayoutUpdated;
                CompositionTarget.Rendering -= OnRendering;
            }
            foreach (var element in _shellElements) element.Loaded -= OnShellElementLoaded;
        }

        internal void Observe(AIHubPage page)
        {
            _page = page;
            page.Loaded += OnLoaded;
            page.LayoutUpdated += OnLayoutUpdated;
            CompositionTarget.Rendering += OnRendering;
            foreach (string name in new[] { "AiHubPageHeader", "AiHubEnableSettingsCard", "AiHubMasterCardSurface", "AiHubSections", "AiHubContentScroll" })
            {
                var element = (FrameworkElement)page.FindName(name);
                _shellElements.Add(element);
                element.Loaded += OnShellElementLoaded;
            }
            page.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () => Mark("normal dispatcher after Navigate"));
            page.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => Mark("low dispatcher after Navigate"));
        }

        private void OnShellElementLoaded(object sender, RoutedEventArgs args)
        {
            var element = (FrameworkElement)sender;
            element.Loaded -= OnShellElementLoaded;
            Mark("shell Loaded " + element.Name);
        }

        internal void Mark(string phase)
        {
            _lastPhase = phase;
            _observations.Add($"AIHub loading phase: {_elapsed.Elapsed.TotalMilliseconds:F1} ms, {phase}; {State()}");
        }

        private string State() => _page == null ? "no page" :
            $"pageLoaded={_page.IsLoaded}, audit={PanelState(Tab(_page, 0))}, optimization={PanelState(Tab(_page, 1))}, issues={_page.ViewModel.AllIssues.Count}, overview={_page.ViewModel.OverviewFindings.Count}";

        private static string PanelState(FrameworkElement panel) => panel == null ? "absent" : panel.IsLoaded ? "loaded" : "created";

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            Mark("page Loaded");
            _page.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () => Mark("normal dispatcher after Loaded"));
        }

        private void OnLayoutUpdated(object sender, object args) => ObserveState("LayoutUpdated");

        private void OnRendering(object sender, object args)
        {
            if (!_firstRenderObserved)
            {
                _firstRenderObserved = true;
                Mark("first Rendering callback");
            }
            ObserveState("Rendering");
        }

        private void ObserveState(string phase)
        {
            string state = State();
            if (state != _state)
            {
                _state = state;
                Mark(phase);
            }
        }

        internal void Report(string phase)
        {
            foreach (string observation in _observations.Skip(_reportedObservations))
            {
                Log(observation);
            }

            _reportedObservations = _observations.Count;
            double gap = Math.Max(_maximumGap, _elapsed.Elapsed.TotalMilliseconds - _previous);
            Log($"AIHub UI heartbeat {phase}: samples={_samples}, maximum observed dispatcher gap={gap:F1} ms (16 ms requested; diagnostic measurement, not a latency threshold)");
        }

        private void OnTick(object sender, object args)
        {
            double now = _elapsed.Elapsed.TotalMilliseconds;
            if (now - _previous >= 70)
            {
                _observations.Add($"AIHub loading dispatcher interval: {_previous:F1}..{now:F1} ms, gap={now - _previous:F1} ms, last phase={_lastPhase}; {State()}");
            }

            _maximumGap = Math.Max(_maximumGap, now - _previous);
            _previous = now;
            _samples++;
        }
    }
}
