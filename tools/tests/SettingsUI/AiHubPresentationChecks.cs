using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.Settings.UI;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.ViewModels;
using Kit.Settings.UI.Views;
using Microsoft.UI.Windowing;

internal static partial class AiHubUxSmoke
{
    private static async Task CheckPresentationActivity(AIHubPage page)
    {
        var vm = page.ViewModel;
        var window = App.GetSettingsWindow();
        var original = Field<AuditResult>(vm, "_auditOverviewSnapshot");
        int originalTab = vm.ActiveTabIndex;
        string draft = vm.AiHub.CurrentPolicyContent;
        var residentProperty = typeof(MainWindow).GetProperty("RetainForTray", PrivateInstance);
        bool resident = (bool)residentProperty.GetValue(window);
        var presenter = window.AppWindow.Presenter as OverlappedPresenter
            ?? throw new InvalidOperationException("Visibility smoke needs an overlapped Settings window.");
        INotifyCollectionChanged[] collections =
        [
            vm.AllIssues, vm.AiReportFindings, vm.FindingSections, vm.FilteredIssues,
            vm.OverviewFindings, vm.RelatedEvidenceFindings, vm.AuditCategories,
            vm.OptimizationCategories,
        ];
        int changed = 0;
        void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs args) => changed++;
        void OnInventoryChanged(object sender, PropertyChangedEventArgs args)
        {
            if (string.IsNullOrEmpty(args.PropertyName)
                || args.PropertyName == nameof(OptimizationInventoryViewModel.Rows)
                || args.PropertyName == nameof(OptimizationInventoryViewModel.FilteredRows))
            {
                changed++;
            }
        }

        foreach (var collection in collections)
        {
            collection.CollectionChanged += OnCollectionChanged;
        }

        // Inventory replaces read-only row snapshots and notifies their properties.
        // The page binds its ItemsSource to FilteredRows rather than collection events.
        vm.Inventory.PropertyChanged += OnInventoryChanged;

        string latest = string.Empty;
        void PublishHiddenSnapshots(string phase)
        {
            Require(!vm.IsPresentationActive, phase + " must deactivate presentation.");
            changed = 0;
            var inventoryRows = vm.Inventory.Rows;
            var filteredInventoryRows = vm.Inventory.FilteredRows;
            for (int version = 0; version < 12; version++)
            {
                latest = phase + "/" + version;
                var findings = Enumerable.Range(1, 12).Select(index => new AuditIssueEnhanced
                {
                    Key = "presentation-" + index,
                    EventRef = $"item-{index:D6}",
                    EventId = index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Title = latest + "/" + index,
                    Severity = "High",
                    Category = "System",
                    LogName = "System",
                    ObservedEventLevel = 2,
                    Occurrences = 1,
                }).ToList();
                Invoke(vm, "ApplyHistoricalAudit", new AuditResult
                {
                    RiskPolicyVersion = AuditRiskPolicy.CurrentVersion,
                    Timestamp = DateTime.UtcNow,
                    ScanStart = DateTime.UtcNow.AddDays(-2),
                    ScanEnd = DateTime.UtcNow,
                    Findings = findings,
                    EventsScanned = findings.Count,
                    HealthScore = 0,
                    AnalysisOutcome = "ok",
                    AiReportSummary = latest,
                });
            }

            Require(changed == 0, phase + " must retain model state without rebuilding any presentation collection.");
            Require(ReferenceEquals(inventoryRows, vm.Inventory.Rows) && ReferenceEquals(filteredInventoryRows, vm.Inventory.FilteredRows),
                phase + " must not replace either inventory row snapshot while presentation is inactive.");
            Require(vm.AllIssues.Count == 12 && vm.AllIssues.All(issue => issue.IsHigh && issue.Title.StartsWith(latest, StringComparison.Ordinal)),
                phase + " must retain the newest authoritative findings and their risk floor.");
            Require(vm.AiReportSummaryText == latest, phase + " must preserve the latest report while hidden.");
            Require(vm.AiHub.CurrentPolicyContent == draft, "Presentation changes must not rewrite a policy draft.");
        }

        async Task CheckLatestVisible(string phase)
        {
            await WaitUntil(() => vm.IsPresentationActive
                && vm.OverviewFindings.Count == 12
                && vm.OverviewFindings.All(issue => issue.Title.StartsWith(latest, StringComparison.Ordinal))
                && vm.AiReportFindings.Count == 12
                && vm.AiReportFindings.All(issue => issue.Title.StartsWith(latest, StringComparison.Ordinal)));
            Require(ReferenceEquals(page, NavigationService.Frame.Content) && !Field<bool>(vm, "_disposed"),
                phase + " must restore the same page and view model.");
            Require(changed > 0, phase + " must eventually publish the deferred snapshot.");
            Log("AIHub presentation " + phase + ": retained 12 hidden snapshots, resumed latest data PASS");
        }

        try
        {
            vm.ActiveTabIndex = 0;
            await WaitUntil(() => vm.IsPresentationActive);
            await Navigate(typeof(GeneralPage));
            await WaitUntil(() => !vm.IsPresentationActive);
            PublishHiddenSnapshots("navigation");
            await Navigate(typeof(AIHubPage));
            await CheckLatestVisible("navigation");

            presenter.Minimize();
            await WaitUntil(() => !vm.IsPresentationActive);
            PublishHiddenSnapshots("minimized");
            presenter.Restore();
            window.Activate();
            await CheckLatestVisible("minimized");

            window.AppWindow.Hide();
            await WaitUntil(() => !vm.IsPresentationActive);
            PublishHiddenSnapshots("hidden");
            window.Activate();
            await CheckLatestVisible("hidden");

            residentProperty.SetValue(window, true);
            window.Close();
            await WaitUntil(() => !window.AppWindow.IsVisible && !vm.IsPresentationActive);
            Require(!Field<bool>(vm, "_disposed"), "Closing a resident window must retain AIHub state.");
            PublishHiddenSnapshots("tray-close");
            window.Activate();
            await CheckLatestVisible("tray-close");
        }
        finally
        {
            residentProperty.SetValue(window, resident);
            presenter.Restore();
            window.Activate();
            if (!ReferenceEquals(page, NavigationService.Frame.Content))
            {
                await Navigate(typeof(AIHubPage));
            }

            await WaitUntil(() => vm.IsPresentationActive);
            foreach (var collection in collections)
            {
                collection.CollectionChanged -= OnCollectionChanged;
            }

            vm.Inventory.PropertyChanged -= OnInventoryChanged;

            if (original is null)
            {
                Invoke(vm, "ClearAuditSnapshot");
            }
            else
            {
                Invoke(vm, "ApplyHistoricalAudit", original);
            }

            vm.ActiveTabIndex = originalTab;
            await NextRendering();
        }
    }
}
