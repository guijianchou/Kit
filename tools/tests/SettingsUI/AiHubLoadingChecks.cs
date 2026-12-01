using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kit.AIHubLib.Services;
using Kit.Settings.UI;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

internal static partial class AiHubUxSmoke
{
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
        await WaitUntil(() => Tab(page, 1) != null);
        Require(Tab(page, 2) == null, "Warmup must retain only analysis tabs; an unvisited editor must stay unloaded.");
        foreach (string name in new[] { "AuditFindingsCard", "AuditReportContent", "OptimizationHistoryContent", "InventoryPanel" })
        {
            Require(Field<object>(page, name) == null, "First open must leave unused/collapsed content unloaded: " + name);
        }

        await WaitUntil(() => vm.AllIssues.Count == 120 && vm.OverviewFindings.Count == 120);
        Require(vm.AllIssues.All(issue => issue.IsHigh && issue.Title.StartsWith("First-open synthetic finding", StringComparison.Ordinal)),
            "Large-history restoration must preserve every finding and the observed error risk floor.");
        Log($"AIHub first-open: history={new FileInfo(historyPath).Length} bytes, navigate={navigationMilliseconds} ms, first tab={firstTabMilliseconds} ms, history ready={watch.ElapsedMilliseconds} ms; no cleanup enumeration or eager editor/details PASS");
        heartbeat.Report("first open and large history");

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
    }

    private static FrameworkElement Tab(AIHubPage page, int index) =>
        Field<FrameworkElement>(page, index == 0 ? "AuditPanel" : index == 1 ? "OptimizationPanel" : "TaskPolicyPanel");

    private sealed class LoadingHeartbeat : IDisposable
    {
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private readonly Stopwatch _elapsed = Stopwatch.StartNew();
        private readonly List<string> _observations = new();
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
        }

        internal void Observe(AIHubPage page)
        {
            _page = page;
            page.Loaded += OnLoaded;
            page.LayoutUpdated += OnLayoutUpdated;
            CompositionTarget.Rendering += OnRendering;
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

        private void OnRendering(object sender, object args) => ObserveState("Rendering");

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
