// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Kit.AiHub.Contract;
using Kit.AiHub.Engine;
using Kit.AiHub.Models;
using Kit.AiHub.Security;
using Kit.AiHub.Storage;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.AIHubLib.Storage;
using Kit.GPOWrapper;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Library.Interfaces;
using Kit.Settings.UI.Services;
using ManagedCommon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kit.Settings.UI.ViewModels;

public sealed class FindingSection : Observable
{
    private const double BarWidth = 96;
    private const double MinSegmentWidth = 6;
    private bool _isExpanded;

    public FindingSection(string name, IReadOnlyList<AuditIssueEnhanced> issues, bool isExpanded)
    {
        Name = name;
        Issues = new ObservableCollection<AuditIssueEnhanced>(issues);
        HighCount = issues.Count(issue => issue.IsHigh);
        MediumCount = issues.Count(issue => issue.IsMedium);
        LowCount = issues.Count(issue => issue.IsLow);
        _isExpanded = isExpanded;

        int total = Math.Max(1, issues.Count);
        HighBarWidth = SegmentWidth(HighCount, total);
        MediumBarWidth = SegmentWidth(MediumCount, total);
        LowBarWidth = SegmentWidth(LowCount, total);

        var parts = new List<string>();
        if (HighCount > 0)
        {
            parts.Add("AIHub_SeveritySummary_HighFormat".FormatLocalized("{0} high", HighCount));
        }

        if (MediumCount > 0)
        {
            parts.Add("AIHub_SeveritySummary_MediumFormat".FormatLocalized("{0} medium", MediumCount));
        }

        if (LowCount > 0)
        {
            parts.Add("AIHub_SeveritySummary_LowFormat".FormatLocalized("{0} low", LowCount));
        }

        SeveritySummary = string.Join(", ", parts);
    }

    public string Name { get; }
    public ObservableCollection<AuditIssueEnhanced> Issues { get; }
    public int Count => Issues.Count;
    public int HighCount { get; }
    public int MediumCount { get; }
    public int LowCount { get; }
    public bool HasHigh => HighCount > 0;
    public bool HasMedium => MediumCount > 0;
    public bool HasLow => LowCount > 0;
    public double HighBarWidth { get; }
    public double MediumBarWidth { get; }
    public double LowBarWidth { get; }
    public string SeveritySummary { get; }

    public string CountLabel
    {
        get
        {
            return Count == 1
                ? "AIHub_FindingCount_Single".GetLocalizedOrFallback("1 finding")
                : "AIHub_FindingCount_PluralFormat".FormatLocalized("{0} findings", Count);
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    private static double SegmentWidth(int count, int total)
    {
        if (count == 0)
        {
            return 0;
        }

        return Math.Max(MinSegmentWidth, Math.Round(BarWidth * count / total));
    }
}

/// <summary>
/// One AI-produced advisory finding shown in the Security Audit AI report panel.
/// The AI engine only ever returns advisory text; no action is executed.
/// </summary>
public sealed class AiReportFinding
{
    public AiReportFinding(string title, string severityLabel, string description, string recommendation, string eventId)
    {
        Title = title;
        Severity = severityLabel;
        Description = description;
        Recommendation = recommendation;
        EventId = eventId;
    }

    public string Title { get; }

    public string Severity { get; }

    public string Description { get; }

    public string Recommendation { get; }

    public string EventId { get; }

    public string SeverityLabel => Severity;
}

public sealed partial class AIHubPageViewModel : Observable, IDisposable, ILiveLocalizable
{
    private static readonly char[] LineSeparators = ['\r', '\n'];

    private readonly ISettingsRepository<GeneralSettings> _generalSettingsRepository;
    private readonly ISettingsRepository<AIHubSettings> _moduleSettingsRepository;
    private readonly Func<string, int> _ipcSendMethod;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly TaskProgressClock _auditClock;
    private readonly TaskProgressClock _optimizationClock;
    private readonly GpoRuleConfigured _gpoConfiguration;
    private readonly Lazy<CacheCleanupService> _cacheCleanupService = new(() => new CacheCleanupService());
    private readonly DownloadOrganizerService _downloadOrganizerService = new();
    private readonly OptimizationHistoryStorage _optimizationHistoryStorage = new();
    private readonly object _historyStorageLock = new();
    private Task<AuditHistoryStorage> _auditHistoryStorageTask;

    private Task<AuditHistoryStorage> GetAuditHistoryStorageAsync()
    {
        lock (_historyStorageLock)
        {
            if (_auditHistoryStorageTask == null || _auditHistoryStorageTask.IsFaulted)
            {
                _auditHistoryStorageTask = Task.Run(() => new AuditHistoryStorage());
            }
            return _auditHistoryStorageTask;
        }
    }
    private readonly AIHubPresentationCollection<AiReportFinding> _aiReportFindings = new();
    private readonly List<SecurityEvent> _lastAuditEvents = new();
    private readonly ScanProgressModel _scanProgress = new();

    // Audit stages differ from the optimization scan stages.
    private readonly ScanProgressModel _auditProgress = new(
        new[] { "Collect event logs", "Analyze findings", "Finish" });

    private readonly AuditAnalysisCache _incrementalAiCache = new(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kit", "AIHub", "State", "audit_analysis_cache.json"));
    private OptimizationAnalysisService _optimizationAnalysisService;
    private OptimizationExecutionService _optimizationExecutor;
    private OptimizationExecutionService OptimizationExecutor => _optimizationExecutor ??= new(_cacheCleanupService.Value, _downloadOrganizerService, _optimizationHistoryStorage);
    private bool _persistCurrentAudit;
    private Task _auditHistoryWriteTask = Task.CompletedTask;
    private DateTime? _lastCompletedAuditUtc;
    private bool _hasAuditResult;
    private ScanPhase _scanPhase = ScanPhase.Idle;
    private ScanPhase _auditPhase = ScanPhase.Idle;
    private double? _auditDetailedPercent;
    private bool _auditWasDeepAnalysis;
    private bool _auditIncomplete;
    private string _aiAnalysisRanText = string.Empty;
    private AiReadinessLevel _aiReadinessLevel = AiReadinessLevel.Unverified;
    private string _aiReadinessText = string.Empty;
    private CancellationTokenSource _auditCts;
    private CancellationTokenSource _optimizationCts;
    private CancellationTokenSource _readinessCts;
    private bool _isCheckingAiReadiness;
    private bool _disposed;
    private IAiTaskEngine _aiEngine;
    private int _activeTabIndex;

    // Security Audit state
    private int _healthScore = 100;
    private string _healthScoreGrade = "AIHub_HealthScoreGrade_Good".GetLocalizedOrFallback("Good");
    private int _highCount;
    private int _mediumCount;
    private int _lowCount;
    private string _auditTimestampText = "AIHub_AuditTimestamp_NotScanned".GetLocalizedOrFallback("Not scanned yet");
    private int _selectedScopeIndex; // 0 = 2d, 1 = 1w, 2 = 1mo
    private string _severityFilter = "All"; // "All", "High", "Medium", "Low"
    private string _sourceFilter = "All"; // "All", "Application", "Security", "System", "Setup", "ForwardedEvents"
    private bool _isPriorityView = true;
    private bool _showAllFindings;
    private string _findingSearchText = string.Empty;
    private bool _isAuditing;
    private string _auditStatusText = "AIHub_AuditStatus_Ready".GetLocalizedOrFallback("Ready");
    private bool _isAiAnalyzing;
    private string _aiStatusText = string.Empty;
    private bool _hasAiReport;
    private string _aiReportSummaryText = string.Empty;
    private string _aiReportMetaText = string.Empty;

    private string _healthVerdict = "AIHub_HealthVerdict_NotScanned".GetLocalizedOrFallback("Not scanned yet");
    private string _healthSummaryText = "AIHub_HealthSummary_NotScanned".GetLocalizedOrFallback("Comprehensive event scan has not been performed yet. Click scan above to begin.");
    private string _selectedAuditLabel = "AIHub_SelectedAudit_Latest".GetLocalizedOrFallback("Latest audit");
    private DateTimeOffset? _selectedAuditDate = DateTimeOffset.Now;
    private bool _suppressAuditDateLoad;
    private bool _initialAuditHistoryRequested;
    private DateTime? _pendingAuditDate;
    private DateTime? _failedAuditDate;
    private bool _historyReadFailed;
    private long _auditHistoryGeneration;
    private string _activityScansText = "0";
    private string _activityFindingsText = "0";
    private string _activeDaysText = "0";
    private string _healthAverageText = "—";
    private string _scanTypeText = "AIHub_FastScanLabel".GetLocalizedOrFallback("Quick refresh");
    private string _finishedText = "—";
    private string _windowText = "—";
    private string _eventCountText = "AIHub_EventCount_Zero".GetLocalizedOrFallback("0 events");

    // Optimization state
    private bool _isOptimizing;
    private string _optimizationWorkflowStatus = "AIHub_OptimizationWorkflow_Ready".GetLocalizedOrFallback("Ready to scan");
    private int _candidatesCount;
    private long _candidatesBytes;
    private int _selectedCandidatesCount;
    private long _selectedCandidatesBytes;
    private string _downloadsStatusText = "Not scanned yet";
    private int _downloadsItemCount;
    private long _downloadsBytes;
    private string _temporaryFilesStatusText = "Not scanned yet";
    private int _temporaryFilesItemCount;
    private long _temporaryFilesBytes;

    // Status bar
    private string _statusMessage = string.Empty;
    private InfoBarSeverity _statusSeverity = InfoBarSeverity.Informational;
    private string _optimizationStatusMessage = string.Empty;
    private InfoBarSeverity _optimizationStatusSeverity = InfoBarSeverity.Informational;
    private bool _isOptimizationStatusOpen;
    private bool _isStatusOpen;

    public AIHubPageViewModel(
        ISettingsRepository<GeneralSettings> generalSettingsRepository,
        ISettingsRepository<AIHubSettings> moduleSettingsRepository,
        Func<string, int> ipcSendMethod,
        DispatcherQueue dispatcherQueue = null,
        bool presentationActive = true)
    {
        _generalSettingsRepository = generalSettingsRepository ?? throw new ArgumentNullException(nameof(generalSettingsRepository));
        _moduleSettingsRepository = moduleSettingsRepository ?? throw new ArgumentNullException(nameof(moduleSettingsRepository));
        _ipcSendMethod = ipcSendMethod ?? throw new ArgumentNullException(nameof(ipcSendMethod));
        _dispatcherQueue = dispatcherQueue ?? DispatcherQueue.GetForCurrentThread();
        _auditClock = new TaskProgressClock(_dispatcherQueue, RefreshAuditElapsed);
        _optimizationClock = new TaskProgressClock(_dispatcherQueue, () => OnPropertyChanged(nameof(OptimizationElapsedText)));

        _gpoConfiguration = ModuleGpoHelper.GetModuleGpoConfiguration(ModuleType.AIHub);
        _auditAiAvailable = () => _aiEngine is not null && _auditAiCanAttempt;

        AiHub = AiHubViewModel.AcquireShared(_dispatcherQueue);
        SetPresentationActive(presentationActive);

        // Load persisted tab
        try
        {
            int persistedTab = _moduleSettingsRepository.SettingsConfig.Properties.ActiveTabIndex.Value;
            _activeTabIndex = persistedTab is >= 0 and <= 2 ? persistedTab : 0;
            _moduleSettingsRepository.SettingsConfig.Properties.ActiveTabIndex.Value = _activeTabIndex;
        }
        catch
        {
            _activeTabIndex = 0;
        }

        // Commands
        FastScanCommand = new RelayCommand(() => RunAudit(fast: true), () => IsEnabled && !_isAuditing && !_isAiAnalyzing);
        FullScanCommand = new RelayCommand(() => RunAudit(fast: false), () => IsEnabled && !_isAuditing && !_isAiAnalyzing);
        SelectLatestCommand = new RelayCommand(LoadRecentAudit, () => CanConfigureAudit);
        RetryAuditHistoryCommand = new RelayCommand(() => _ = LoadAuditSelectionAsync(_failedAuditDate), () => CanRetryAuditHistory);
        DeepAnalyzeCommand = new RelayCommand(() => RunDeepAnalysis(), () => CanRunDeepAnalysis);
        CancelAuditCommand = new RelayCommand(() => _auditCts?.Cancel(), () => IsAuditing || IsAiAnalyzing);
        ResetFindingFiltersCommand = new RelayCommand(ResetFindingFilters);
        FilterHighSeverityCommand = new RelayCommand(() => SetSeverityFilter("High"));
        JumpToAiReportCommand = new RelayCommand(() => RequestJumpToAiReport?.Invoke(this, EventArgs.Empty));

        ScanAllCommand = new RelayCommand(RunScanAll, () => CanSelectOptimizationItems);
        ScanDownloadsCommand = new RelayCommand(RunScanDownloads, () => CanSelectOptimizationItems);
        ScanTemporaryFilesCommand = new RelayCommand(RunScanTemporaryFiles, () => CanSelectOptimizationItems);
        SelectAllCandidatesCommand = new RelayCommand(SelectAllCandidates, () => HasCandidates && CanSelectOptimizationItems);
        DeselectAllCandidatesCommand = new RelayCommand(DeselectAllCandidates, () => HasCandidates && CanSelectOptimizationItems);
        ExecuteOptimizationCommand = new RelayCommand(() => RunExecuteOptimization(), () => CanExecuteOptimization);
        CleanAllCommand = new RelayCommand(() => RunExecuteOptimization(OptimizationCandidates.Where(item => item.Action == "delete").ToList()), () => CanCleanAll);
        OrganizeDownloadsCommand = new RelayCommand(() => RunExecuteOptimization(OptimizationCandidates.Where(item => item.Action == "move").ToList()), () => CanSelectOptimizationItems && OptimizationCandidates.Any(item => item.Action == "move" && item.IsSelected));
        CancelOptimizationCommand = new RelayCommand(() => _optimizationCts?.Cancel(), () => IsOptimizing);
        InitializeInventory();
        InitializeFluentView();
        RefreshOptimizationHistoryCommand = new RelayCommand(() => _ = RefreshOptimizationHistoryAsync());

        EnsureInitialAuditHistory();
        _ = LoadDownloadsPathAsync();

        // Seed the indicator from the cached verdict. This deliberately does not probe:
        // opening the page must not start a kernel process, and the constraint is that the
        // AI service is only exercised while the module is enabled.
        Initialization = InitializeAiReadinessAsync();
        if (ActiveTabIndex == 1)
        {
            _ = RefreshOptimizationHistoryAsync();
        }
    }

    internal Task Initialization { get; }

    private async Task InitializeAiReadinessAsync()
    {
        try
        {
            await AiHub.Initialization.ConfigureAwait(false);
            if (_disposed || !AiHub.CanToggle)
            {
                return;
            }

            // Shared configuration owns policy initialization. Constructing the
            // consumer here cannot synchronously initialize the engine on page entry.
            _optimizationAnalysisService = await Task.Run(() => new OptimizationAnalysisService()).ConfigureAwait(false);
            EnqueueOnUI(() =>
            {
                _aiEngine = AiHubEngine.Current;
                _aiEngine.StateChanged += OnEngineStateChanged;
                RefreshAiReadinessFromCache();
                OnPropertyChanged(nameof(CanRecheckAiReadiness));
            });
        }
        catch (Exception exception)
        {
            Logger.LogError("Failed to initialize AI Hub page services", exception);
            EnqueueOnUI(() => ShowStatus("AIHub_Optimization_ExecutionFailed".GetLocalizedOrFallback("The operation could not finish. Review the execution history before trying again."), InfoBarSeverity.Error));
        }
    }

    public void RefreshLocalization()
    {
        _aiAnalysisRanText = _aiAnalysisRanText.Relocalize();
        _aiReadinessText = _aiReadinessText.Relocalize();
        _auditStatusText = _auditStatusText.Relocalize();
        _aiStatusText = _aiStatusText.Relocalize();
        _selectedAuditLabel = _selectedAuditLabel.Relocalize();
        _scanTypeText = _scanTypeText.Relocalize();
        _eventCountText = _eventCountText.Relocalize();
        _optimizationWorkflowStatus = _optimizationWorkflowStatus.Relocalize();
        _downloadsStatusText = _downloadsStatusText.Relocalize();
        _temporaryFilesStatusText = _temporaryFilesStatusText.Relocalize();
        _statusMessage = _statusMessage.Relocalize();
        _optimizationStatusMessage = _optimizationStatusMessage.Relocalize();
        _inventoryStatusText = _inventoryStatusText.Relocalize();
        _systemDiagnosisStatus = _systemDiagnosisStatus.Relocalize();
        foreach (var run in OptimizationHistory)
        {
            run.RefreshLocalization();
        }

        HealthScoreGrade = HealthScore >= 80 ? "AIHub_HealthScoreGrade_Good".GetLocalizedOrFallback("Good")
            : HealthScore >= 60 ? "AIHub_HealthScoreGrade_Warning".GetLocalizedOrFallback("Warning")
            : "AIHub_HealthScoreGrade_Critical".GetLocalizedOrFallback("Critical");
        if (HasAuditData)
        {
            UpdateHealthSummary(HealthScore, HighCount, MediumCount, LowCount);
            ApplyHistoricalRiskPolicyNotice(_auditOverviewSnapshot);
        }
        else
        {
            HealthVerdict = "AIHub_HealthVerdict_NotScanned".GetLocalizedOrFallback("Not scanned yet");
            HealthSummaryText = "AIHub_HealthSummary_NotScanned".GetLocalizedOrFallback("Comprehensive event scan has not been performed yet. Click scan above to begin.");
            AuditTimestampText = "AIHub_AuditTimestamp_NotScanned".GetLocalizedOrFallback("Not scanned yet");
        }

        if (!IsAuditing && !HasAuditData)
        {
            AuditStatusText = "AIHub_AuditStatus_Ready".GetLocalizedOrFallback("Ready");
        }

        RefreshAuditSummary();
        OnPropertyChanged(string.Empty);
    }

    private static bool PreferChinese() => CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// AI service configuration (kernel, endpoints, policy) hosted by this page.
    /// </summary>
    /// <remarks>
    /// Scheduled for relocation to General: the service is shared by every module, so its
    /// settings belong with the base configuration rather than inside one consumer.
    /// </remarks>
    public AiHubViewModel AiHub { get; }

    public bool IsEnabledGpoConfigured => _gpoConfiguration is GpoRuleConfigured.Enabled or GpoRuleConfigured.Disabled;

    public bool IsEnabled
    {
        get
        {
            if (_gpoConfiguration == GpoRuleConfigured.Enabled)
            {
                return true;
            }

            if (_gpoConfiguration == GpoRuleConfigured.Disabled)
            {
                return false;
            }

            return _generalSettingsRepository.SettingsConfig.Enabled.AiHub;
        }
        set
        {
            if (IsEnabledGpoConfigured)
            {
                return;
            }

            if (_generalSettingsRepository.SettingsConfig.Enabled.AiHub != value)
            {
                ModuleHelper.SetIsModuleEnabled(_generalSettingsRepository.SettingsConfig, ModuleType.AIHub, value);

                OnPropertyChanged();
                OnPropertyChanged(nameof(CanToggle));
                OnPropertyChanged(nameof(CanRecheckAiReadiness));

                if (!value)
                {
                    _readinessCts?.Cancel();
                    _auditCts?.Cancel();
                    _optimizationCts?.Cancel();
                }

                RefreshCommands();

                var outgoing = new OutGoingGeneralSettings(_generalSettingsRepository.SettingsConfig);
                _ipcSendMethod(outgoing.ToString());
            }
        }
    }

    public bool CanToggle => !IsEnabledGpoConfigured;

    public int ActiveTabIndex
    {
        get => _activeTabIndex;
        set
        {
            // Selector initialization can temporarily report no selection. It is not
            // a tab choice and must never replace or persist the current valid tab.
            if (value is < 0 or > 2)
            {
                return;
            }

            if (Set(ref _activeTabIndex, value))
            {
                EnsureInitialAuditHistory();
                if (value == 1 && !_optimizationHistoryLoaded)
                {
                    _ = RefreshOptimizationHistoryAsync();
                }
                OnPropertyChanged(nameof(StatusMessage));
                OnPropertyChanged(nameof(StatusSeverity));
                OnPropertyChanged(nameof(IsStatusOpen));
                RefreshHistoryRetry();
                try
                {
                    _moduleSettingsRepository.SettingsConfig.Properties.ActiveTabIndex.Value = value;
                    var snd = new SndAIHubSettings(_moduleSettingsRepository.SettingsConfig);
                    _ipcSendMethod(snd.ToModuleJsonString());
                }
                catch (Exception ex)
                {
                    Logger.LogError("Failed to persist the AI Hub tab selection", ex);
                }
            }
        }
    }

    // Security Audit Properties
    public int HealthScore
    {
        get => _healthScore;
        private set
        {
            if (Set(ref _healthScore, value))
            {
                OnPropertyChanged(nameof(HealthScoreText));
                OnPropertyChanged(nameof(IsCriticalScore));
            }
        }
    }

    public string HealthScoreGrade
    {
        get => _healthScoreGrade;
        private set => Set(ref _healthScoreGrade, value);
    }

    public string HealthScoreLabel => "AIHub_HealthScoreLabel".GetLocalizedOrFallback("Health");
    public bool HasCurrentAuditRisk => HasAuditData && (_auditOverviewSnapshot is null || HasCurrentRiskAssessment(_auditOverviewSnapshot));
    public string HealthScoreText => HasCurrentAuditRisk ? HealthScore.ToString(CultureInfo.CurrentCulture) : "—";

    public bool IsCriticalScore => HasCurrentAuditRisk && HealthScore < 60 && HighCount > 0;
    public string FilterHighQuickActionLabel => "AIHub_FilterHighQuickActionLabel".GetLocalizedOrFallback("Filter High findings");
    public string FilterHighQuickActionHint => "AIHub_FilterHighQuickActionHint".GetLocalizedOrFallback("Filter high-severity security and reliability events");

    public string ViewAiReportLabel => "AIHub_ViewAiReportLabel".GetLocalizedOrFallback("View AI report");
    public string JumpToAiReportHint => "AIHub_JumpToAiReportHint".GetLocalizedOrFallback("Jump directly to the AI diagnostic report below");
    public string CopyReportLabel => "AIHub_CopyReportLabel".GetLocalizedOrFallback("Copy report");
    public string CopyAiReportHint => "AIHub_CopyAiReportHint".GetLocalizedOrFallback("Copy AI diagnostic findings and recommendations to clipboard");

    public event EventHandler RequestJumpToAiReport;
    public ICommand FilterHighSeverityCommand { get; }
    public ICommand JumpToAiReportCommand { get; }

    public string HealthVerdict
    {
        get => _healthVerdict;
        private set => Set(ref _healthVerdict, value);
    }

    public string HealthSummaryText
    {
        get => _healthSummaryText;
        private set => Set(ref _healthSummaryText, value);
    }

    public string SelectedAuditLabel
    {
        get => _selectedAuditLabel;
        private set => Set(ref _selectedAuditLabel, value);
    }

    public DateTimeOffset? SelectedAuditDate
    {
        get => _selectedAuditDate;
        set
        {
            if (_suppressAuditDateLoad)
            {
                Set(ref _selectedAuditDate, value);
                return;
            }

            if (CanConfigureAudit && value is { } date
                && date.Date != (_pendingAuditDate ?? _selectedAuditDate?.Date))
            {
                CancelAuditForNavigation();
                _ = LoadAuditSelectionAsync(date.Date);
            }
        }
    }

    public DateTimeOffset LatestSelectableAuditDate => DateTimeOffset.Now;

    internal async Task<WeeklyAuditReport> LoadWeeklyReportAsync()
    {
        var endDate = DateOnly.FromDateTime(SelectedAuditDate?.Date ?? DateTime.Today);
        var storage = await GetAuditHistoryStorageAsync().ConfigureAwait(false);
        return await storage.LoadWeeklyReportAsync(endDate, TimeZoneInfo.Local).ConfigureAwait(false);
    }

    public int HighCount
    {
        get => _highCount;
        private set
        {
            if (Set(ref _highCount, value))
            {
                OnPropertyChanged(nameof(IsCriticalScore));
            }
        }
    }

    public int MediumCount
    {
        get => _mediumCount;
        private set => Set(ref _mediumCount, value);
    }

    public int LowCount
    {
        get => _lowCount;
        private set => Set(ref _lowCount, value);
    }

    public int TotalFindings => AllIssues.Count;

    public string AuditTimestampText
    {
        get => _auditTimestampText;
        private set => Set(ref _auditTimestampText, value);
    }

    /// <summary>
    /// Display and next full scan range: 0 = 2 days, 1 = 1 week, 2 = 30 days.
    /// </summary>
    public int FullScanRangeIndex
    {
        get => _selectedScopeIndex;
        set
        {
            if (value is >= 0 and <= 2 && Set(ref _selectedScopeIndex, value))
            {
                OnPropertyChanged(nameof(ScanRangeDescription));
                OnPropertyChanged(nameof(SelectedScanRangeText));
                OnPropertyChanged(nameof(SelectedScanHint));
                ApplySelectedAuditRange();
            }
        }
    }

    /// <summary>Selected range as a bilingual label for the status text.</summary>
    public string ScanRangeDescription => _selectedScopeIndex switch
    {
        1 => "AIHub_ScanRange_1w".GetLocalizedOrFallback("Past 1 week"),
        2 => "AIHub_ScanRange_1mo".GetLocalizedOrFallback("Past 1 month"),
        _ => "AIHub_ScanRange_2d".GetLocalizedOrFallback("Past 2 days"),
    };

    /// <summary>
    /// Audit scan mode: 0 = extended (standard privileges), 1 = full (elevated; also
    /// reads the Security and Windows Firewall channels).
    /// </summary>
    public int AuditModeIndex
    {
        get => _moduleSettingsRepository.SettingsConfig.Properties.AuditMode.Value;
        set
        {
            if (_moduleSettingsRepository.SettingsConfig.Properties.AuditMode.Value != value)
            {
                _moduleSettingsRepository.SettingsConfig.Properties.AuditMode.Value = value;
                OnPropertyChanged(nameof(AuditModeIndex));
                OnPropertyChanged(nameof(IsFullAuditMode));
                OnPropertyChanged(nameof(ScopeHint));
                OnPropertyChanged(nameof(AuditModeHint));

                try
                {
                    var snd = new SndAIHubSettings(_moduleSettingsRepository.SettingsConfig);
                    _ipcSendMethod(snd.ToModuleJsonString());
                }
                catch
                {
                    // Persisting the mode is best-effort; the next scan picks up the change.
                }

                if (_auditOverviewSnapshot is not null)
                {
                    ApplySelectedAuditRange();
                }
            }
        }
    }

    public bool IsFullAuditMode => AuditModeIndex == 1;

    /// <summary>
    /// Full mode is only useful when elevated; without elevation the Security channel
    /// cannot be read, so the toggle stays disabled rather than silently degrading.
    /// </summary>
    public bool CanUseFullAuditMode => App.IsElevated;

    public string AuditModeLabel => "AIHub_AuditModeLabel".GetLocalizedOrFallback("Audit mode");

    public string AuditModeHint
    {
        get
        {
            if (!IsFullAuditMode)
            {
                return "AIHub_AuditModeHint_Extended".GetLocalizedOrFallback("Extended: standard privileges, reads System/Application/Setup/ForwardedEvents");
            }

            return App.IsElevated
                ? "AIHub_AuditModeHint_FullElevated".GetLocalizedOrFallback("Full: additionally reads the Security and Firewall channels")
                : "AIHub_AuditModeHint_FullNotElevated".GetLocalizedOrFallback("Full mode needs elevation; the Security channel is unreadable without it");
        }
    }

    public string FullScanRangeHint => "AIHub_FullScanRangeHint".GetLocalizedOrFallback("Select a period to load its findings automatically");

    public string RangeOption1DayLabel => "AIHub_RangeOption1DayLabel".GetLocalizedOrFallback("2d");

    public string RangeOption2DaysLabel => "AIHub_RangeOption2DaysLabel".GetLocalizedOrFallback("7d");

    public string RangeOption1WeekLabel => "AIHub_RangeOption1WeekLabel".GetLocalizedOrFallback("30d");

    public string ScanOptionsLabel => "AIHub_ScanOptionsLabel".GetLocalizedOrFallback("Scan options");

    /// <summary>Summarizes the active scan mode; reflects the real setting, not a fixed claim.</summary>
    public string ScopeHint => IsFullAuditMode
        ? "AIHub_ScopeHint_Full".GetLocalizedOrFallback("Full mode · Elevation required · Includes Security and Firewall")
        : "AIHub_ScopeHint_Extended".GetLocalizedOrFallback("Extended mode · No elevation · Skips Security");

    public string FindingsHeading => "AIHub_FindingsHeading".GetLocalizedOrFallback("Findings");

    public string FindingsSummaryText => "AIHub_FindingsSummaryFormat".FormatLocalized("{0} findings recorded under current filter", FindingSections.Sum(s => s.Count));

    public string AllFindingsLabel => "AIHub_AllFindingsLabelFormat".FormatLocalized("All findings ({0})", AllIssues.Count);

    public string PriorityPreviewLabel => "AIHub_PriorityPreviewLabelFormat".FormatLocalized("Top {0} priority action items", PriorityFindings.Count);

    public string OverviewLabel => "AIHub_OverviewLabelFormat".FormatLocalized("All ({0})", AllIssues.Count);
    public string ApplicationLabel => GetSourceFilterLabel("Application", "AIHub_SourceFilter_Application".GetLocalizedOrFallback("Application"));
    public string SecurityLabel => GetSourceFilterLabel("Security", "AIHub_SourceFilter_Security".GetLocalizedOrFallback("Security"));
    public string SystemLabel => GetSourceFilterLabel("System", "AIHub_SourceFilter_System".GetLocalizedOrFallback("System"));
    public string SetupLabel => GetSourceFilterLabel("Setup", "AIHub_SourceFilter_Setup".GetLocalizedOrFallback("Setup"));
    public string ForwardedLabel => GetSourceFilterLabel("ForwardedEvents", "AIHub_SourceFilter_Forwarded".GetLocalizedOrFallback("Forwarded"));

    private string GetSourceFilterLabel(string channel, string displayName)
    {
        int count = AllIssues.Count(i => string.Equals(i.LogName, channel, StringComparison.OrdinalIgnoreCase));
        return $"{displayName} ({count})";
    }

    public string ActivityScansText { get => _activityScansText; private set => Set(ref _activityScansText, value); }
    public string ActivityFindingsText { get => _activityFindingsText; private set => Set(ref _activityFindingsText, value); }
    public string ActiveDaysText { get => _activeDaysText; private set => Set(ref _activeDaysText, value); }
    public string HealthAverageText { get => _healthAverageText; private set => Set(ref _healthAverageText, value); }
    public string ScanTypeText { get => _scanTypeText; private set => Set(ref _scanTypeText, value); }
    public string FinishedText { get => _finishedText; private set => Set(ref _finishedText, value); }
    public string WindowText { get => _windowText; private set => Set(ref _windowText, value); }
    public string EventCountText { get => _eventCountText; private set => Set(ref _eventCountText, value); }

    public bool HasAuditData => _hasAuditResult || AllIssues.Count > 0;
    public bool ShowNoAudit => !HasAuditData && !IsAuditing;
    public bool ShowEmptyIssues => HasAuditData && TotalFindings == 0 && !IsAuditing;
    public bool ShowNoFilterMatches => HasAuditData && FindingSections.Count == 0 && TotalFindings > 0;
    public string EmptyFindingsTitle => "AIHub_EmptyFindingsTitle".GetLocalizedOrFallback("No security or reliability anomalies detected");
    public string EmptyFindingsDescription => "AIHub_EmptyFindingsDescription".GetLocalizedOrFallback("No anomalies were found in the selected period and the logs read. You can scan a different period.");

    // Pipeline Labels
    public string PipelineTitle => "AIHub_PipelineTitle".GetLocalizedOrFallback("AI Hub Pipeline");
    public string PipelinePolicyText => "AIHub_PipelinePolicyText".GetLocalizedOrFallback("Security policy + AGENTS.md");
    public string PipelineSummaryText => "AIHub_PipelineSummaryText".GetLocalizedOrFallback("Analysis summary");
    public string PipelineActionText => "AIHub_PipelineActionText".GetLocalizedOrFallback("Suggested action");

    // Tab Labels
    public string SecurityAuditTabLabel => "AIHub_SecurityAuditTabLabel".GetLocalizedOrFallback("Security Audit");
    public string OptimizationTabLabel => "AIHub_OptimizationTabLabel".GetLocalizedOrFallback("Optimization");

    // Audit Header & Action Labels
    public string SecurityAuditTitle => "AIHub_SecurityAuditTitle".GetLocalizedOrFallback("Windows Event Security Audit");
    public string FastScanLabel => "AIHub_FastScanLabel".GetLocalizedOrFallback("Quick refresh");
    public string FullScanLabel => "AIHub_FullScanLabel".GetLocalizedOrFallback("Full scan");

    /// <summary>Label for the AI deep-analysis action (runs the configured kernel).</summary>
    public string DeepAnalyzeLabel => PreferChinese() ? "更新 AI 报告" : "Update AI report";

    /// <summary>Explains what the deep-analysis action does and when it is unavailable.</summary>
    public string DeepAnalyzeHint
    {
        get
        {
            if (!IsEnabled)
            {
                return "AIHub_DeepAnalyzeHint_ModuleDisabled".GetLocalizedOrFallback("Enable AI Hub to run AI deep analysis.");
            }

            if (IsAuditing || IsAiAnalyzing)
            {
                return "AIHub_DeepAnalyzeHint_Running".GetLocalizedOrFallback("An audit or AI deep analysis is already in progress.");
            }

            if (!IsAiUsable)
            {
                return "AIHub_DeepAnalyzeHint_ServiceUnavailable".GetLocalizedOrFallback("Enable and configure the AI service in AI service settings before running deep analysis.");
            }

            if (!HasAuditData && GetCachedAuditEventCount() == 0)
            {
                return "AIHub_DeepAnalyzeHint_ScanFirst".GetLocalizedOrFallback("Run a scan first to collect events for AI deep analysis.");
            }

            return PreferChinese() ? "分析已收集的事件，复用未变化的结果。最多审阅 400 条；不会执行修复。"
                : "Analyze collected evidence, reusing unchanged results. Up to 400 events are reviewed; no repairs are executed.";
        }
    }

    // Overview Card
    public string HealthOverviewLabel => "AIHub_HealthOverviewLabel".GetLocalizedOrFallback("Health overview");
    public string LatestAuditLabel => "AIHub_LatestAuditLabel".GetLocalizedOrFallback("Latest audit");
    public string FindingsInAuditLabel => "AIHub_FindingsInAuditLabel".GetLocalizedOrFallback("Findings in this audit");
    public string HighLabel => "AIHub_HighLabel".GetLocalizedOrFallback("High");
    public string MediumLabel => "AIHub_MediumLabel".GetLocalizedOrFallback("Medium");
    public string LowLabel => "AIHub_LowLabel".GetLocalizedOrFallback("Low");

    // Activity Stats
    public string AuditActivityLabel => "AIHub_AuditActivityLabel".GetLocalizedOrFallback("Audit activity");
    public string AuditsLabel => "AIHub_AuditsLabel".GetLocalizedOrFallback("Audits");
    public string RecordedFindingsLabel => "AIHub_RecordedFindingsLabel".GetLocalizedOrFallback("Recorded findings");
    public string ActiveDaysLabel => "AIHub_ActiveDaysLabel".GetLocalizedOrFallback("Active days");
    public string HealthAverageLabel => "AIHub_HealthAverageLabel".GetLocalizedOrFallback("Health average");

    // Details Grid
    public string ScanLabel => "AIHub_ScanLabel".GetLocalizedOrFallback("Scan");
    public string FinishedLabel => "AIHub_FinishedLabel".GetLocalizedOrFallback("Finished");
    public string WindowLabel => "AIHub_WindowLabel".GetLocalizedOrFallback("Window");
    public string EventsReadLabel => "AIHub_EventsReadLabel".GetLocalizedOrFallback("Events read");

    // Filters & Search
    public string FilterAllLabel => "AIHub_FilterAllLabel".GetLocalizedOrFallback("All");
    public string PriorityViewLabel => "AIHub_PriorityViewLabel".GetLocalizedOrFallback("Priority view");
    public string SearchPlaceholder => "AIHub_SearchPlaceholder".GetLocalizedOrFallback("Search event ID, provider or title...");
    public string NoMatchingFindingsTitle => "AIHub_NoMatchingFindingsTitle".GetLocalizedOrFallback("No matching findings");
    public string NoMatchingFindingsDescription => "AIHub_NoMatchingFindingsDescription".GetLocalizedOrFallback("Try a different search keyword, channel, or severity filter.");
    public string ResetFindingFiltersLabel => "AIHub_ResetFindingFiltersLabel".GetLocalizedOrFallback("Clear filters");
    public bool HasFindingFilters => _findingCategory != null || _severityFilter != "All" || _sourceFilter != "All" || !string.IsNullOrWhiteSpace(_findingSearchText);
    public ICommand ResetFindingFiltersCommand { get; }

    // Optimization Tab Labels
    public string OptimizationDescription => "AIHub_OptimizationDescription".GetLocalizedOrFallback("Organize loose downloads into five categories and review old temporary/cache files.");
    public string ScanAllLabel => "AIHub_ScanAllLabel".GetLocalizedOrFallback("Rescan");
    public string OptimizationWorkflowTitle => "AIHub_OptimizationWorkflowTitle".GetLocalizedOrFallback("Optimization workflow");
    public string OptimizationWorkflowDescription => "AIHub_OptimizationWorkflowDescription".GetLocalizedOrFallback("Scan, review and confirm before any write action.");
    public string CandidatesLabel => "AIHub_CandidatesLabel".GetLocalizedOrFallback("Candidates");
    public string DetectedObjectsLabel => "AIHub_DetectedObjectsLabel".GetLocalizedOrFallback("Detected objects");
    public string SelectedItemsLabel => "AIHub_SelectedItemsLabel".GetLocalizedOrFallback("Selected items");
    public string StagedForExecutionLabel => "AIHub_StagedForExecutionLabel".GetLocalizedOrFallback("Staged for execution");
    public string SafetyBoundaryLabel => "AIHub_SafetyBoundaryLabel".GetLocalizedOrFallback("Safety boundary");
    public string DownloadsLabel => "AIHub_DownloadsLabel".GetLocalizedOrFallback("Downloads");
    public string DownloadsRootOnlyLabel => "AIHub_DownloadsRootOnlyLabel".GetLocalizedOrFallback("Downloads root only");
    public string DownloadsDescription => "AIHub_DownloadsDescription".GetLocalizedOrFallback("Move loose files unchanged for 10 minutes into Documents, Compressed, Programs, Music, Video, Pictures, or Others (AI fallback) within Downloads. Incomplete downloads stay in place.");
    public string TemporaryFilesLabel => "AIHub_TemporaryFilesLabel".GetLocalizedOrFallback("Caches & temporary files");
    public string WhitelistOnlyLabel => "AIHub_WhitelistOnlyLabel".GetLocalizedOrFallback("Whitelist only");
    public string CacheDescription => "AIHub_CacheDescription".GetLocalizedOrFallback("Review whitelisted cache files and Temp .tmp/.temp files unchanged for 7 days. Skip files in use and links; delete confirmed files individually.");
    public string ScanButtonLabel => "AIHub_ScanButtonLabel".GetLocalizedOrFallback("Scan");
    public string SelectAllLabel => "AIHub_SelectAllLabel".GetLocalizedOrFallback("Select visible");
    public string DeselectAllLabel => "AIHub_DeselectAllLabel".GetLocalizedOrFallback("Deselect visible");
    public string ConfirmAndExecuteLabel => "AIHub_ConfirmAndExecuteLabel".GetLocalizedOrFallback("Confirm and execute");
    public string ReadOnlyScanTitle => "AIHub_ReadOnlyScanTitle".GetLocalizedOrFallback("Read-only scan");
    public string ReadOnlyScanDescription => "AIHub_ReadOnlyScanDescription".GetLocalizedOrFallback("Only file metadata is read before confirmation.");
    public string PathBoundariesTitle => "AIHub_PathBoundariesTitle".GetLocalizedOrFallback("Path boundaries");
    public string PathBoundariesDescription => "AIHub_PathBoundariesDescription".GetLocalizedOrFallback("Downloads and cache whitelists are validated again.");
    public string RecoverableCleanupTitle => "AIHub_RecoverableCleanupTitle".GetLocalizedOrFallback("Reviewed snapshot only");
    public string RecoverableCleanupDescription => "AIHub_RecoverableCleanupDescription".GetLocalizedOrFallback("Scope, age and changes are rechecked per file before deletion; new, changed, locked or inaccessible files are skipped.");

    public AuditIssueEnhanced AuditPriorityFinding => OrderedAuditIssues.Count > 0 ? OrderedAuditIssues[0] : null;
    public bool HasAuditPriority => AuditPriorityFinding != null;
    public string PriorityCalloutBadgeText => "AIHub_PriorityCalloutBadgeText".GetLocalizedOrFallback("Review first");
    public string AuditPriorityTitle => AuditPriorityFinding?.DisplayTitle ?? string.Empty;
    public string AuditPriorityAction => AuditPriorityFinding?.PriorityActionText ?? string.Empty;
    public string AuditSummaryEmptyTitle => HasAuditData ? EmptyFindingsTitle : "AIHub_AuditSummaryEmptyTitle_Ready".GetLocalizedOrFallback("Ready for your first scan");
    public string AuditSummaryEmptyText => HasAuditData ? EmptyFindingsDescription : "AIHub_AuditSummaryEmptyText_Ready".GetLocalizedOrFallback("Scan to see findings and suggested actions here.");
    public bool ShowPriorityFindings => IsPriorityView && PriorityFindings.Count > 0;

    // Filters
    public bool IsFilterAll => _severityFilter == "All";
    public bool IsFilterHigh => _severityFilter == "High";
    public bool IsFilterMedium => _severityFilter == "Medium";
    public bool IsFilterLow => _severityFilter == "Low";

    public bool IsSourceAll => _sourceFilter == "All";
    public bool IsSourceApplication => _sourceFilter == "Application";
    public bool IsSourceSecurity => _sourceFilter == "Security";
    public bool IsSourceSystem => _sourceFilter == "System";
    public bool IsSourceSetup => _sourceFilter == "Setup";
    public bool IsSourceForwarded => _sourceFilter == "ForwardedEvents";

    public bool IsPriorityView
    {
        get => _isPriorityView;
        set
        {
            if (Set(ref _isPriorityView, value))
            {
                OnPropertyChanged(nameof(ShowPriorityFindings));
                RebuildSections();
            }
        }
    }

    public bool ShowAllFindings
    {
        get => _showAllFindings;
        set
        {
            if (Set(ref _showAllFindings, value))
            {
                RebuildSections();
            }
        }
    }

    public string FindingSearchText
    {
        get => _findingSearchText;
        set
        {
            if (Set(ref _findingSearchText, value))
            {
                RebuildSections();
            }
        }
    }

    public string SearchQuery
    {
        get => _findingSearchText;
        set
        {
            if (Set(ref _findingSearchText, value))
            {
                RebuildSections();
            }
        }
    }

    public void SetSeverityFilter(string tag)
    {
        _severityFilter = tag;
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterHigh));
        OnPropertyChanged(nameof(IsFilterMedium));
        OnPropertyChanged(nameof(IsFilterLow));
        RebuildSections(expandMatches: true);
    }

    public void ResetFindingFilters()
    {
        _findingCategory = null;
        _severityFilter = "All";
        _sourceFilter = "All";
        _findingSearchText = string.Empty;
        foreach (string property in new[]
        {
            nameof(IsFilterAll), nameof(IsFilterHigh), nameof(IsFilterMedium), nameof(IsFilterLow),
            nameof(IsSourceAll), nameof(IsSourceApplication), nameof(IsSourceSecurity), nameof(IsSourceSystem),
            nameof(IsSourceSetup), nameof(IsSourceForwarded), nameof(FindingSearchText), nameof(SearchQuery),
        })
        {
            OnPropertyChanged(property);
        }

        RebuildSections(expandMatches: true);
    }

    public void SetSourceFilter(string tag)
    {
        _sourceFilter = tag;
        OnPropertyChanged(nameof(IsSourceAll));
        OnPropertyChanged(nameof(IsSourceApplication));
        OnPropertyChanged(nameof(IsSourceSecurity));
        OnPropertyChanged(nameof(IsSourceSystem));
        OnPropertyChanged(nameof(IsSourceSetup));
        OnPropertyChanged(nameof(IsSourceForwarded));
        RebuildSections(expandMatches: true);
    }

    public void SetViewMode(string tag)
    {
        if (tag == "Priority")
        {
            _isPriorityView = true;
            _showAllFindings = false;
        }
        else
        {
            _isPriorityView = false;
            _showAllFindings = true;
        }

        OnPropertyChanged(nameof(IsPriorityView));
        OnPropertyChanged(nameof(ShowAllFindings));
        OnPropertyChanged(nameof(ShowPriorityFindings));
        RebuildSections();
    }

    public bool IsAuditing
    {
        get => _isAuditing;
        private set
        {
            if (Set(ref _isAuditing, value))
            {
                RefreshCommands();
                OnPropertyChanged(nameof(CanRunDeepAnalysis));
                OnPropertyChanged(nameof(ShowNoAudit));
                OnPropertyChanged(nameof(ShowEmptyIssues));
                PublishScanProgress();
                ResumePendingReadinessRefresh();
            }
        }
    }

    public string AuditStatusText
    {
        get => _auditStatusText;
        private set => Set(ref _auditStatusText, value);
    }

    public ObservableCollection<AuditIssueEnhanced> AllIssues => _allIssues;

    public ObservableCollection<AuditIssueEnhanced> FilteredIssues { get; } = new();

    public ObservableCollection<FindingSection> FindingSections { get; } = new();

    public ObservableCollection<AuditIssueEnhanced> PriorityFindings { get; } = new();

    public ICommand FastScanCommand { get; }

    public ICommand FullScanCommand { get; }

    public ICommand SelectLatestCommand { get; }

    public ICommand RetryAuditHistoryCommand { get; }

    public bool CanRetryAuditHistory => ActiveTabIndex == 0 && _historyReadFailed && !IsAuditing && !IsAiAnalyzing;

    private void RefreshHistoryRetry()
    {
        OnPropertyChanged(nameof(CanRetryAuditHistory));
        ((RelayCommand)RetryAuditHistoryCommand).OnCanExecuteChanged();
    }

    /// <summary>Runs the configured AI kernel over the highest-severity findings.</summary>
    public ICommand DeepAnalyzeCommand { get; }

    public ICommand CancelAuditCommand { get; }

    public string CancelTaskLabel => "AIHub_CancelTaskLabel".GetLocalizedOrFallback("Cancel task");

    // Optimization Properties (1:1 with Screenshot)
    public bool IsOptimizing
    {
        get => _isOptimizing;
        private set
        {
            if (Set(ref _isOptimizing, value))
            {
                if (value)
                {
                    _optimizationClock.Start();
                }
                else
                {
                    _optimizationClock.Stop();
                }
                OnPropertyChanged(nameof(OptimizationElapsedText));

                foreach (var group in OptimizationCategories)
                {
                    group.IsEnabled = IsEnabled && !value && group.ApprovedCount > 0;
                }

                if (!value)
                {
                    IsExecutingOptimization = false;
                    IsInventoryScanning = false;
                }

                RefreshCommands();
            }
        }
    }

    public string OptimizationWorkflowStatus
    {
        get => _optimizationWorkflowStatus;
        private set => Set(ref _optimizationWorkflowStatus, value);
    }

    /// <summary>Current lifecycle stage of the optimization scan.</summary>
    public ScanPhase ScanPhase
    {
        get => _scanPhase;
        private set
        {
            if (Set(ref _scanPhase, value))
            {
                OnPropertyChanged(nameof(IsScanning));
                OnPropertyChanged(nameof(IsWorkflowVisible));
                OnPropertyChanged(nameof(ScanPhaseText));
                PublishScanProgress();
            }
        }
    }

    /// <summary>True while a scan runs, so the UI can show a progress bar.</summary>
    public bool IsScanning => ScanPhase == ScanPhase.Scanning;

    /// <summary>True once a scan produced results worth showing.</summary>
    public bool IsWorkflowVisible => ScanPhase is ScanPhase.Scanning or ScanPhase.SelectingTargets or ScanPhase.ExecutionPending or ScanPhase.Failed;

    /// <summary>Bilingual phase label shown beside the progress bar.</summary>
    public string ScanPhaseText => ScanPhase switch
    {
        ScanPhase.Scanning => "AIHub_ScanPhase_Scanning".GetLocalizedOrFallback("Scanning"),
        ScanPhase.SelectingTargets => "AIHub_ScanPhase_ReviewResults".GetLocalizedOrFallback("Review scan results"),
        ScanPhase.ExecutionPending => "AIHub_ScanPhase_Applying".GetLocalizedOrFallback("Applying changes"),
        ScanPhase.Failed => "AIHub_ScanPhase_Failed".GetLocalizedOrFallback("Scan failed"),
        _ => "AIHub_OptimizationWorkflow_Ready".GetLocalizedOrFallback("Ready to scan"),
    };

    /// <summary>Weighted 0-100 scan completion.</summary>
    public double ScanProgressPercent => _scanProgress.Percent;

    public string ScanProgressPercentText => _scanProgress.PercentText;

    public string ScanStageCountText => _scanProgress.StageCountText;

    public string OptimizationElapsedText => _optimizationClock.HasStarted
        ? AiTaskProgressText.Elapsed(_optimizationClock.ElapsedMilliseconds, PreferChinese()) : string.Empty;

    public double OptimizationWorkflowPercent => ScanPhase == ScanPhase.ExecutionPending ? OptimizationProgress : ScanProgressPercent;

    public string OptimizationWorkflowPercentText => IsScanning ? string.Empty : OptimizationWorkflowPercent.ToString("0'%'", CultureInfo.InvariantCulture);

    /// <summary>
    /// Current usability of the shared AI service, shown beside the scan actions so the
    /// operator knows before starting whether the AI pass will participate.
    /// </summary>
    public AiReadinessLevel AiReadinessLevel
    {
        get => _aiReadinessLevel;
        private set
        {
            if (Set(ref _aiReadinessLevel, value))
            {
                OnPropertyChanged(nameof(IsAiReady));
                OnPropertyChanged(nameof(IsAiUsable));
                OnPropertyChanged(nameof(AiReadinessGlyph));
                OnPropertyChanged(nameof(CanRunDeepAnalysis));
                OnPropertyChanged(nameof(DeepAnalyzeHint));
                ((RelayCommand)DeepAnalyzeCommand)?.OnCanExecuteChanged();
            }
        }
    }

    /// <summary>Bilingual one-line explanation of the current readiness.</summary>
    public string AiReadinessText
    {
        get => _aiReadinessText;
        private set => Set(ref _aiReadinessText, value);
    }

    /// <summary>Tab label for the per-chain policy editor.</summary>
    public string TaskPoliciesTabLabel => "AIHub_TaskPoliciesTabLabel".GetLocalizedOrFallback("Task policies");

    /// <summary>Heading for the per-chain policy editor.</summary>
    public string TaskPolicyTitle => "AIHub_TaskPolicyTitle".GetLocalizedOrFallback("Task instructions");

    /// <summary>Explains what the per-chain policies govern and where the global one lives.</summary>
    public string TaskPolicyDescription => "AIHub_TaskPolicyDescription".GetLocalizedOrFallback("Customize independent instructions for audits, optimization and weekly reports. Global safety rules are in AI service settings.");

    /// <summary>Label for the manual readiness re-check action.</summary>
    public string RecheckAiLabel => IsCheckingAiReadiness
        ? "AIHub_RecheckAi_Checking".GetLocalizedOrFallback("Checking…")
        : "AIHub_RecheckAi_Action".GetLocalizedOrFallback("Re-check");

    public string AiServiceSettingsLabel => "AIHub_AiServiceSettingsLabel".GetLocalizedOrFallback("AI service settings");

    public bool IsCheckingAiReadiness
    {
        get => _isCheckingAiReadiness;
        private set
        {
            if (Set(ref _isCheckingAiReadiness, value))
            {
                OnPropertyChanged(nameof(RecheckAiLabel));
                OnPropertyChanged(nameof(CanRecheckAiReadiness));
            }
        }
    }

    public bool CanRecheckAiReadiness => IsEnabled && _aiEngine is not null && !IsCheckingAiReadiness && !_disposed;

    /// <summary>True only once a probe has confirmed the route.</summary>
    public bool IsAiReady => AiReadinessLevel == AiReadinessLevel.Ready;

    /// <summary>True when an AI call will be attempted, including the unverified case.</summary>
    public bool IsAiUsable => AiReadinessLevel
        is AiReadinessLevel.Ready or AiReadinessLevel.Degraded or AiReadinessLevel.Unverified;

    /// <summary>Segoe Fluent glyph matching the readiness level.</summary>
    public string AiReadinessGlyph => AiReadinessLevel switch
    {
        AiReadinessLevel.Ready => "\uE73E",
        AiReadinessLevel.Degraded => "\uE7BA",
        AiReadinessLevel.Unverified => "\uE9CE",
        AiReadinessLevel.NotConfigured => "\uEA39",
        _ => "\uE7BA",
    };

    /// <summary>Re-checks the AI route and refreshes the indicator.</summary>
    public async Task RefreshAiReadinessAsync()
    {
        if (!CanRecheckAiReadiness)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _readinessCts = cancellation;
        IsCheckingAiReadiness = true;
        try
        {
            AiReadiness readiness = await AiHubEngine.Current
                .ProbeReadinessAsync(cancellation.Token)
                .ConfigureAwait(true);

            cancellation.Token.ThrowIfCancellationRequested();

            EnqueueOnUI(() =>
            {
                _auditAiCanAttempt = readiness.CanAttempt;
                AiReadinessLevel = readiness.Level;
                AiReadinessText = DescribeReadiness(readiness);
                UpdateEngineAndModelInfo(readiness);
                RefreshCommands();
            });
        }
        catch (OperationCanceledException)
        {
            // A cancelled probe leaves the previous verdict in place.
        }
        catch (Exception ex)
        {
            Logger.LogError("AI readiness probe failed", ex);
            ShowStatus("AIHub_RecheckFailed".GetLocalizedOrFallback("Check failed. Retry or review AI service settings."), InfoBarSeverity.Error);
        }
        finally
        {
            _readinessCts = null;
            EnqueueOnUI(() => IsCheckingAiReadiness = false);
        }
    }

    /// <summary>
    /// Re-reads the cached readiness verdict. Cheap (no probe, no kernel process), so it is
    /// safe to run on page load and on engine state-change notifications.
    /// </summary>
    private void RefreshAiReadinessFromCache() => _ = RefreshAiReadinessFromCacheAsync();

    private long _readinessRefreshGeneration;
    private Func<Task> _pendingReadinessRefresh;

    private Task RefreshAiReadinessFromCacheAsync()
    {
        var engine = _aiEngine;
        if (_disposed || engine is null)
        {
            return Task.CompletedTask;
        }

        return RefreshAiReadinessSnapshotAsync(() => Task.Run(engine.GetReadiness),
            () => AiHubAuditAnalysisService.ReadAnalysisScopeAsync(CancellationToken.None));
    }

    private async Task RefreshAiReadinessSnapshotAsync(Func<Task<AiReadiness>> readReadiness, Func<Task<string>> readScope)
    {
        long generation = ++_readinessRefreshGeneration;
        _pendingReadinessRefresh = null;
        bool IsCurrent() => !_disposed && generation == _readinessRefreshGeneration;
        if (!IsCurrent())
        {
            return;
        }
        try
        {
            AiReadiness readiness = await readReadiness().ConfigureAwait(true);
            if (!IsCurrent())
            {
                return;
            }
            _auditAiCanAttempt = readiness.CanAttempt;
            AiReadinessLevel = readiness.Level;
            AiReadinessText = DescribeReadiness(readiness);
            UpdateEngineAndModelInfo(readiness);
            while (HasAiReport && IsCurrent())
            {
                if (IsAuditing || IsAiAnalyzing)
                {
                    _pendingReadinessRefresh = () => IsCurrent()
                        ? RefreshAiReadinessSnapshotAsync(readReadiness, readScope) : Task.CompletedTask;
                    break;
                }
                var snapshot = _auditOverviewSnapshot;
                string reportScope = snapshot?.AiAnalysisScope;
                var auditOperation = _auditCts;
                long identityGeneration = _auditIdentityGeneration;
                string scope = await readScope().ConfigureAwait(true);
                if (!IsCurrent())
                {
                    return;
                }
                if (IsAuditing || IsAiAnalyzing)
                {
                    _pendingReadinessRefresh = () => IsCurrent()
                        ? RefreshAiReadinessSnapshotAsync(readReadiness, readScope) : Task.CompletedTask;
                    break;
                }
                if (!ReferenceEquals(snapshot, _auditOverviewSnapshot) || reportScope != snapshot?.AiAnalysisScope
                    || !ReferenceEquals(auditOperation, _auditCts) || identityGeneration != _auditIdentityGeneration)
                {
                    continue;
                }
                if (HasAiReport)
                {
                    RefreshAuditReportIdentity(scope);
                }
                break;
            }
            if (IsCurrent())
            {
                RefreshCommands();
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Could not read AI readiness state", ex);
        }
    }

    private void ResumePendingReadinessRefresh()
    {
        if (_disposed || IsAuditing || IsAiAnalyzing || _pendingReadinessRefresh is null)
        {
            return;
        }
        var pending = _pendingReadinessRefresh;
        _pendingReadinessRefresh = null;
        _ = pending();
    }

    private string _currentEngineAndModelLabel = string.Empty;

    public string CurrentEngineAndModelLabel
    {
        get => _currentEngineAndModelLabel;
        private set
        {
            if (Set(ref _currentEngineAndModelLabel, value))
            {
                OnPropertyChanged(nameof(HasActiveModelInfo));
            }
        }
    }

    public bool HasActiveModelInfo => !string.IsNullOrWhiteSpace(CurrentEngineAndModelLabel);

    private void UpdateEngineAndModelInfo(AiReadiness readiness)
    {
        if (_aiEngine?.IsEnabled != true || string.IsNullOrWhiteSpace(readiness.ActiveKernel))
        {
            CurrentEngineAndModelLabel = string.Empty;
            return;
        }

        string kernelDisplay = readiness.ActiveKernel.Equals("codex", StringComparison.OrdinalIgnoreCase)
            ? "Codex CLI"
            : (readiness.ActiveKernel.Equals("pi", StringComparison.OrdinalIgnoreCase) ? "Pi Engine" : readiness.ActiveKernel);

        CurrentEngineAndModelLabel = string.IsNullOrWhiteSpace(readiness.ActiveModel)
            ? kernelDisplay
            : $"{kernelDisplay} / {readiness.ActiveModel}";
    }

    /// <summary>
    /// The engine raises this whenever the service configuration or enable state changes
    /// (settings saved here or on General, IPC updates, file watcher), so the page keeps
    /// its enabled/status indication in step with the service.
    /// </summary>
    private void OnEngineStateChanged(object sender, AiHubStateChangedEventArgs args)
    {
        EnqueueOnUI(() =>
        {
            RefreshAiReadinessFromCache();
        });
    }

    /// <summary>Renders a readiness verdict as a short bilingual line.</summary>
    private string DescribeReadiness(AiReadiness readiness)
    {
        string kernelModel = string.IsNullOrWhiteSpace(readiness.ActiveModel)
            ? readiness.ActiveKernel
            : $"{readiness.ActiveKernel} / {readiness.ActiveModel}";

        return readiness.Level switch
        {
            AiReadinessLevel.Ready => "AIHub_Readiness_ReadyFormat".FormatLocalized("AI service enabled · ready · {0}", kernelModel),
            AiReadinessLevel.Degraded => "AIHub_Readiness_DegradedFormat".FormatLocalized("AI service enabled · main route unavailable; fallback will be used · {0}", readiness.Detail),
            AiReadinessLevel.Unverified => "AIHub_Readiness_UnverifiedFormat".FormatLocalized("AI service enabled · configured (unverified) · {0}", kernelModel),
            AiReadinessLevel.NotConfigured => "AIHub_Readiness_NotConfiguredFormat".FormatLocalized("AI service not configured: {0}", readiness.Detail),
            _ => "AIHub_Readiness_Disabled".GetLocalizedOrFallback("AI service disabled · rule-based detection only"),
        };
    }

    /// <summary>True when the AI step should run for this scan.</summary>
    public bool CanUseAi => IsAiUsable;

    /// <summary>
    /// What the AI step did during the last scan. The scan previously never reached the
    /// kernel, and nothing in the UI said so; this makes that visible either way.
    /// </summary>
    public string AiAnalysisRanText
    {
        get => _aiAnalysisRanText;
        private set => Set(ref _aiAnalysisRanText, value);
    }

    /// <summary>Name of the stage currently running.</summary>
    public ScanPhase AuditPhase
    {
        get => _auditPhase;
        private set
        {
            if (Set(ref _auditPhase, value))
            {
                if (value == ScanPhase.Scanning)
                {
                    _auditClock.Start();
                }
                else
                {
                    _auditClock.Stop();
                }
                OnPropertyChanged(nameof(AuditElapsedText));
                PublishScanProgress();
            }
        }
    }

    public string CurrentStageText => _auditProgress.CurrentStage switch
    {
        "Collect event logs" => "AIHub_CurrentStage_CollectLogs".GetLocalizedOrFallback("Collect event logs"),
        "Analyze findings" => "AIHub_CurrentStage_AnalyzeFindings".GetLocalizedOrFallback("Analyze findings"),
        "Finish" => "AIHub_CurrentStage_FinalizeResults".GetLocalizedOrFallback("Finalize results"),
        _ => string.Empty,
    };

    public string AuditElapsedText => _auditClock.HasStarted && AuditPhase != ScanPhase.Idle
        ? _auditClock.ElapsedMilliseconds < 1000
            ? "AIHub_AuditElapsed_UnderSecond".GetLocalizedOrFallback("< 1 s")
            : AiTaskProgressText.Elapsed(_auditClock.ElapsedMilliseconds, PreferChinese())
        : string.Empty;

    private void RefreshAuditElapsed()
    {
        OnPropertyChanged(nameof(AuditElapsedText));
        if (_auditClock.HasProgress && AuditPhase == ScanPhase.Scanning)
        {
            AuditStatusText = AiTaskProgressText.Summary(_auditClock.Progress, PreferChinese());
            if (_auditWasDeepAnalysis)
            {
                AiStatusText = AuditStatusText;
            }
        }
        PublishScanProgress();
    }

    private void BeginStage(string title, bool audit = false)
    {
        (audit ? _auditProgress : _scanProgress).StartStage(title);
        if (audit)
        {
            _auditDetailedPercent = title == "Collect event logs" ? 0 : null;
        }

        PublishScanProgress();
    }

    /// <summary>Completes a stage, which also completes every earlier stage.</summary>
    private void EndStage(string title, bool audit = false)
    {
        (audit ? _auditProgress : _scanProgress).CompleteStage(title);
        if (audit && title == "Finish")
        {
            _auditDetailedPercent = 100;
        }

        PublishScanProgress();
    }

    private void ApplyAuditCollectionProgress(EventCollectionProgress progress)
    {
        if (progress.TotalChannels > 0)
        {
            _auditDetailedPercent = Math.Max(_auditDetailedPercent ?? 0, 30.0 * progress.CompletedChannels / progress.TotalChannels);
        }
        string state = progress.Skipped ? "AIHub_CollectionProgress_Unavailable".GetLocalizedOrFallback("Unavailable")
            : progress.IsComplete ? "AIHub_CollectionProgress_Read".GetLocalizedOrFallback("Read") : "AIHub_CollectionProgress_Reading".GetLocalizedOrFallback("Reading");
        AuditStatusText = "AIHub_CollectionProgress_StatusFormat".FormatLocalized(
            "{0} {1} · {2}/{3} log channels · {4} events in channel · {5} events collected",
            state, progress.Channel, progress.CompletedChannels, progress.TotalChannels, progress.ChannelEvents, progress.TotalEvents);
        PublishScanProgress();
    }

    private void ApplyAuditAiProgress(AiTaskProgress progress)
    {
        _auditClock.Report(progress);
        if (progress.TotalBatches > 0)
        {
            bool analysisOnly = _auditWasDeepAnalysis && _fullScanLogContext is null;
            double percent = (analysisOnly ? 0 : 30) + (analysisOnly ? 95.0 : 65.0) * Math.Clamp((double)progress.CompletedBatches / progress.TotalBatches, 0, 1);
            _auditDetailedPercent = Math.Max(_auditDetailedPercent ?? 0, percent);
        }
        AuditStatusText = AiTaskProgressText.Summary(_auditClock.Progress, PreferChinese());
        if (_auditWasDeepAnalysis)
        {
            AiStatusText = AuditStatusText;
        }

        PublishScanProgress();
    }

    private void ResetScanProgress()
    {
        _scanProgress.Reset();
        PublishScanProgress();
    }

    private void PublishScanProgress()
    {
        RefreshAuditDetailText();
        OnPropertyChanged(nameof(CurrentStageText));
        OnPropertyChanged(nameof(ScanProgressPercent));
        OnPropertyChanged(nameof(ScanProgressPercentText));
        OnPropertyChanged(nameof(ScanStageCountText));
        OnPropertyChanged(nameof(OptimizationWorkflowPercent));
        OnPropertyChanged(nameof(OptimizationWorkflowPercentText));

        // The shell mirrors this progress in the navigation pane, so it needs the same
        // notifications under the sidebar names.
        OnPropertyChanged(nameof(SidebarWorkflowVisible));
        OnPropertyChanged(nameof(SidebarWorkflowTitle));
        OnPropertyChanged(nameof(SidebarWorkflowGlyph));
        OnPropertyChanged(nameof(SidebarWorkflowPercent));
        OnPropertyChanged(nameof(SidebarWorkflowPercentText));
        OnPropertyChanged(nameof(IsAuditProgressIndeterminate));
        OnPropertyChanged(nameof(SidebarWorkflowCountText));
        OnPropertyChanged(nameof(SidebarWorkflowTooltip));

        // Mirror into the shared state the navigation pane binds to. The pane outlives this
        // page, so it cannot bind to the view model directly.
        AuditProgressState.Current.Update(
            SidebarWorkflowVisible,
            SidebarWorkflowPercent,
            SidebarWorkflowTitle,
            SidebarWorkflowGlyph,
            SidebarWorkflowPercentText,
            SidebarWorkflowCountText,
            SidebarWorkflowTooltip);
    }

    /// <summary>
    /// True while the navigation pane should show audit progress: during a scan or once a
    /// result exists. Mirrors the original app, whose sidebar hosts the workflow progress.
    /// </summary>
    public bool SidebarWorkflowVisible => AuditPhase is ScanPhase.Scanning or ScanPhase.SelectingTargets or ScanPhase.Failed;

    /// <summary>Sidebar progress bar value (0-100).</summary>
    public double SidebarWorkflowPercent => _auditDetailedPercent ?? (_auditIncomplete ? 0 : _auditProgress.Percent);

    public bool IsAuditProgressIndeterminate => (IsAuditing || IsAiAnalyzing) && !_auditDetailedPercent.HasValue;

    public string SidebarWorkflowPercentText => IsAuditProgressIndeterminate
        ? "AIHub_Sidebar_Analyzing".GetLocalizedOrFallback("Analyzing")
        : SidebarWorkflowPercent.ToString("0'%'", CultureInfo.InvariantCulture);

    public string SidebarWorkflowCountText => string.IsNullOrEmpty(AuditElapsedText)
        ? _auditProgress.StageCountText : $"{_auditProgress.StageCountText} · {AuditElapsedText}";

    public string SidebarWorkflowTitle => AuditPhase switch
    {
        ScanPhase.Scanning => _auditWasDeepAnalysis ? "AIHub_Sidebar_DeepAnalysis".GetLocalizedOrFallback("AI deep analysis")
            : _auditIsRangeNavigation ? "AIHub_AuditPeriod_Loading".GetLocalizedOrFallback("Loading selected period")
            : "AIHub_Sidebar_Scanning".GetLocalizedOrFallback("Scanning"),
        ScanPhase.SelectingTargets when _auditIncomplete => "AIHub_Sidebar_PartiallyCompleted".GetLocalizedOrFallback("Partially completed"),
        ScanPhase.SelectingTargets => _auditWasDeepAnalysis ? "AIHub_Sidebar_DeepAnalysisComplete".GetLocalizedOrFallback("AI analysis complete") : "AIHub_Sidebar_ScanComplete".GetLocalizedOrFallback("Scan complete"),
        ScanPhase.Failed => _auditWasDeepAnalysis ? "AIHub_Sidebar_DeepAnalysisIncomplete".GetLocalizedOrFallback("AI analysis incomplete") : "AIHub_Sidebar_ScanFailed".GetLocalizedOrFallback("Scan failed"),
        _ => "AIHub_Sidebar_AuditWorkflow".GetLocalizedOrFallback("Audit workflow"),
    };

    /// <summary>Segoe Fluent icon matching the current workflow state.</summary>
    public string SidebarWorkflowGlyph => AuditPhase switch
    {
        ScanPhase.Scanning => "\uE895",
        ScanPhase.SelectingTargets => _auditIncomplete ? "\uE7BA" : "\uE73E",
        ScanPhase.Failed => "\uEA39",
        _ => "\uEA3A",
    };

    public string SidebarWorkflowTooltip => $"{SidebarWorkflowTitle} · {SidebarWorkflowPercentText} · {AuditStatusText}";

    public int CandidatesCount
    {
        get => _candidatesCount;
        private set => Set(ref _candidatesCount, value);
    }

    public long CandidatesBytes
    {
        get => _candidatesBytes;
        private set => Set(ref _candidatesBytes, value);
    }

    public string CandidatesSummary => $"{CandidatesCount} / {FormatBytes(CandidatesBytes)}";

    public int SelectedCandidatesCount
    {
        get => _selectedCandidatesCount;
        private set => Set(ref _selectedCandidatesCount, value);
    }

    public long SelectedCandidatesBytes
    {
        get => _selectedCandidatesBytes;
        private set => Set(ref _selectedCandidatesBytes, value);
    }

    public string SelectedCandidatesSummary => $"{SelectedCandidatesCount} / {FormatBytes(SelectedCandidatesBytes)}";

    public string ScannedCandidatesLabel => "AIHub_ScannedCandidatesLabel".GetLocalizedOrFallback("Files scanned");
    public string ApprovedCandidatesLabel => "AIHub_ApprovedCandidatesLabel".GetLocalizedOrFallback("AI approved");
    public string CleanableCapacityLabel => "AIHub_CleanableCapacityLabel".GetLocalizedOrFallback("Cleanable space");
    public string ScannedCandidatesText => _observedOptimizationItems.Count.ToString("N0", CultureInfo.CurrentCulture);
    public string ApprovedCandidatesText => OptimizationCandidates.Count.ToString("N0", CultureInfo.CurrentCulture);
    public string CleanableCapacityText => FormatBytes(OptimizationCandidates.Where(item => item.Action == "delete").Sum(item => item.SizeInBytes));

    public string DownloadsStatusText
    {
        get => _downloadsStatusText;
        private set => Set(ref _downloadsStatusText, value);
    }

    public int DownloadsItemCount
    {
        get => _downloadsItemCount;
        private set => Set(ref _downloadsItemCount, value);
    }

    public long DownloadsBytes
    {
        get => _downloadsBytes;
        private set => Set(ref _downloadsBytes, value);
    }

    public string TemporaryFilesStatusText
    {
        get => _temporaryFilesStatusText;
        private set => Set(ref _temporaryFilesStatusText, value);
    }

    public int TemporaryFilesItemCount
    {
        get => _temporaryFilesItemCount;
        private set => Set(ref _temporaryFilesItemCount, value);
    }

    public long TemporaryFilesBytes
    {
        get => _temporaryFilesBytes;
        private set => Set(ref _temporaryFilesBytes, value);
    }

    public ObservableCollection<TempFileInfo> OptimizationCandidates => _optimizationCandidates;
    public ObservableCollection<OptimizationCategoryViewModel> OptimizationCategories { get; } = new();
    public ObservableCollection<OptimizationCategoryViewModel> DownloadCategories { get; } = new();
    public ObservableCollection<OptimizationCategoryViewModel> CacheCategories { get; } = new();
    public string UserDirectoryLabel => "AIHub_UserDirectoryLabel".GetLocalizedOrFallback("User directory space analysis");
    public bool HasUserDirectorySummaries => UserDirectorySummaries.Count > 0;

    public ObservableCollection<string> UserDirectorySummaries { get; } = new();

    public ObservableCollection<OptimizationGroupViewModel> CacheGroups { get; } = new();
    private readonly List<TempFileInfo> _observedOptimizationItems = new();
    private bool _updatingSelection;
    private string _optimizationSearchText = string.Empty;
    private int _optimizationFilterIndex;
    private bool _isConfirmingOptimization;
    public event Func<IReadOnlyList<TempFileInfo>, Task<bool>> RequestOptimizationConfirmation;
    public ObservableCollection<OptimizationRunViewModel> OptimizationHistory { get; } = new();
    private OptimizationRunViewModel _selectedOptimizationRun;
    private bool _loadingOptimizationHistory;
    private bool _optimizationHistoryLoaded;
    private long _optimizationHistoryGeneration;
    public OptimizationRunViewModel SelectedOptimizationRun
    {
        get => _selectedOptimizationRun;
        set => Set(ref _selectedOptimizationRun, value);
    }
    public bool HasOptimizationHistory => OptimizationHistory.Count > 0;
    public ICommand RefreshOptimizationHistoryCommand { get; }

    private async Task RefreshOptimizationHistoryAsync()
    {
        if (_loadingOptimizationHistory || IsOptimizing)
        {
            return;
        }
        _loadingOptimizationHistory = true;
        long generation = _optimizationHistoryGeneration;
        try
        {
            var history = await _optimizationHistoryStorage.LoadAsync().ConfigureAwait(false);
            EnqueueOnUI(() =>
            {
                if (IsOptimizing || generation != _optimizationHistoryGeneration)
                {
                    return;
                }
                _optimizationHistorySnapshot = history;
                _optimizationHistoryLoaded = true;
                PresentOptimizationHistory();
            });
        }
        catch (Exception ex)
        {
            Logger.LogError($"Optimization history load failed: type={ex.GetType().Name}, hresult=0x{ex.HResult:X8}");
            EnqueueOnUI(() => ShowStatus("AIHub_Optimization_HistoryLoadFailed".GetLocalizedOrFallback("Execution history could not be read. Try refreshing."), InfoBarSeverity.Warning, optimization: true));
        }
        finally
        {
            EnqueueOnUI(() => _loadingOptimizationHistory = false);
        }
    }
    public bool CanSelectOptimizationItems => IsEnabled && !IsOptimizing && !_isConfirmingOptimization;
    public bool HasOptimizationResults => OptimizationCategories.Count > 0;
    public bool HasFilteredOptimizationResults => OptimizationCategories.Any(category => category.HasVisibleItems);
    public string FilteredCandidatesSummary => "AIHub_Optimization_FilteredSummary".FormatLocalized(
        "{0:N0} shown · {1:N0} selected overall", OptimizationCategories.Sum(category => category.VisibleItems.Count), SelectedCandidatesCount);
    public IReadOnlyList<string> OptimizationFilterOptions => new[]
    {
        "AIHub_FilterAllLabel".GetLocalizedOrFallback("All"),
        "AIHub_Status_AiApproved".GetLocalizedOrFallback("AI approved"),
        "AIHub_Status_AiSkipped".GetLocalizedOrFallback("AI skipped"),
        "AIHub_Optimization_FilterFailed".GetLocalizedOrFallback("Needs attention"),
        "AIHub_Optimization_FilterSelected".GetLocalizedOrFallback("Selected"),
    };
    public string OptimizationSearchText
    {
        get => _optimizationSearchText;
        set
        {
            if (Set(ref _optimizationSearchText, value ?? string.Empty))
            {
                ApplyOptimizationFilters();
            }
        }
    }
    public int OptimizationFilterIndex
    {
        get => _optimizationFilterIndex;
        set
        {
            if (Set(ref _optimizationFilterIndex, Math.Clamp(value, 0, 4)))
            {
                ApplyOptimizationFilters();
            }
        }
    }
    private bool _downloadsScanned;
    private bool _cachesScanned;
    public ICommand OrganizeDownloadsCommand { get; }
    public string OrganizeDownloadsLabel => "AIHub_OrganizeDownloadsLabel".GetLocalizedOrFallback("Organize downloads");
    private string _downloadsPath;

    public string DownloadsPath => _downloadsPath ?? "AIHub_DownloadsUnavailable".GetLocalizedOrFallback("Downloads folder unavailable");

    private async Task LoadDownloadsPathAsync()
    {
        try
        {
            string path = await Task.Run(_downloadOrganizerService.GetDownloadsPath).ConfigureAwait(false);
            EnqueueOnUI(() =>
            {
                _downloadsPath = path;
                OnPropertyChanged(nameof(DownloadsPath));
            });
        }
        catch (Exception exception)
        {
            Logger.LogError("Failed to resolve the downloads folder", exception);
        }
    }
    public bool HasDownloadResults => DownloadCategories.Count > 0;
    public bool HasCacheResults => CacheCategories.Count > 0;
    public string DownloadsResultSummary => DescribeOptimizationScope("move", _downloadsScanned);
    public string CacheResultSummary => DescribeOptimizationScope("delete", _cachesScanned);
    public string OptimizationResultsSummary => "AIHub_OptimizationResultsSummaryFormat".FormatLocalized(
        "{0:N0} candidates scanned · {1:N0} AI approved · {2} cleanable",
        _observedOptimizationItems.Count, OptimizationCandidates.Count, FormatBytes(OptimizationCandidates.Where(item => item.Action == "delete").Sum(item => item.SizeInBytes)));
    public ICommand CleanAllCommand { get; }
    public string CleanAllLabel => "AIHub_CleanAllLabel".GetLocalizedOrFallback("Clean all");
    private double _optimizationProgress;
    private bool _isExecutingOptimization;
    public double OptimizationProgress
    {
        get => _optimizationProgress;
        private set
        {
            if (Set(ref _optimizationProgress, value))
            {
                OnPropertyChanged(nameof(OptimizationWorkflowPercent));
                OnPropertyChanged(nameof(OptimizationWorkflowPercentText));
            }
        }
    }
    public bool IsExecutingOptimization { get => _isExecutingOptimization; private set => Set(ref _isExecutingOptimization, value); }

    public bool HasCandidates => OptimizationCandidates.Count > 0;

    public bool CanExecuteOptimization => CanSelectOptimizationItems && SelectedCandidatesCount > 0;

    public bool CanCleanAll => CanSelectOptimizationItems && OptimizationCandidates.Any(item => item.Action == "delete" && item.IsSelected);

    public ICommand ScanAllCommand { get; }

    public ICommand ScanDownloadsCommand { get; }

    public ICommand ScanTemporaryFilesCommand { get; }

    public ICommand SelectAllCandidatesCommand { get; }

    public ICommand DeselectAllCandidatesCommand { get; }

    public ICommand ExecuteOptimizationCommand { get; }

    public ICommand CancelOptimizationCommand { get; }

    // Status Bar Properties
    public string StatusMessage => ActiveTabIndex == 1 ? _optimizationStatusMessage : ActiveTabIndex == 0 ? _statusMessage : string.Empty;

    public InfoBarSeverity StatusSeverity => ActiveTabIndex == 1 ? _optimizationStatusSeverity : _statusSeverity;

    public bool IsStatusOpen
    {
        get => ActiveTabIndex == 1 ? _isOptimizationStatusOpen : ActiveTabIndex == 0 && _isStatusOpen;
        set
        {
            if (ActiveTabIndex == 1)
            {
                Set(ref _isOptimizationStatusOpen, value);
            }
            else if (ActiveTabIndex == 0)
            {
                Set(ref _isStatusOpen, value);
            }
        }
    }

    // Methods & Execution Logic
    public void RefreshEnabledState()
    {
        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(IsEnabledGpoConfigured));
        OnPropertyChanged(nameof(CanRecheckAiReadiness));
        if (!IsEnabled)
        {
            _readinessCts?.Cancel();
            _auditCts?.Cancel();
            _optimizationCts?.Cancel();
        }
        RefreshCommands();
        RefreshAiReadinessFromCache();
    }

    private void RefreshCommands()
    {
        RefreshInventoryCommands();
        RefreshFluentCommands();
        ((RelayCommand)FastScanCommand).OnCanExecuteChanged();
        ((RelayCommand)FullScanCommand).OnCanExecuteChanged();
        ((RelayCommand)SelectLatestCommand).OnCanExecuteChanged();
        RefreshHistoryRetry();
        ((RelayCommand)DeepAnalyzeCommand).OnCanExecuteChanged();
        OnPropertyChanged(nameof(DeepAnalyzeHint));
        RefreshAuditActions();
        ((RelayCommand)CancelAuditCommand).OnCanExecuteChanged();
        ((RelayCommand)ScanAllCommand).OnCanExecuteChanged();
        ((RelayCommand)ScanDownloadsCommand).OnCanExecuteChanged();
        ((RelayCommand)ScanTemporaryFilesCommand).OnCanExecuteChanged();
        ((RelayCommand)SelectAllCandidatesCommand).OnCanExecuteChanged();
        ((RelayCommand)DeselectAllCandidatesCommand).OnCanExecuteChanged();
        ((RelayCommand)ExecuteOptimizationCommand).OnCanExecuteChanged();
        ((RelayCommand)CleanAllCommand).OnCanExecuteChanged();
        OnPropertyChanged(nameof(CanCleanAll));
        ((RelayCommand)OrganizeDownloadsCommand).OnCanExecuteChanged();
        OnPropertyChanged(nameof(CanSelectOptimizationItems));
        foreach (var group in OptimizationCategories)
        {
            group.IsEnabled = CanSelectOptimizationItems && group.SelectedCount > 0;
        }
        foreach (var group in CacheGroups.Concat(CacheGroups.SelectMany(group => group.Projects)))
        {
            group.IsEnabled = CanSelectOptimizationItems && group.SelectedCount > 0;
        }
        ((RelayCommand)CancelOptimizationCommand).OnCanExecuteChanged();
    }

    private void ShowStatus(string message, InfoBarSeverity severity, bool optimization = false)
    {
        if (optimization)
        {
            _optimizationStatusMessage = message;
            _optimizationStatusSeverity = severity;
            _isOptimizationStatusOpen = true;
        }
        else
        {
            _historyReadFailed = false;
            RefreshHistoryRetry();
            _statusMessage = message;
            _statusSeverity = severity;
            _isStatusOpen = true;
        }

        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(StatusSeverity));
        OnPropertyChanged(nameof(IsStatusOpen));
    }

    public void PostStatusNotification(string message, InfoBarSeverity severity, bool optimization = false) => ShowStatus(message, severity, optimization);

    public bool IsAiAnalyzing
    {
        get => _isAiAnalyzing;
        private set
        {
            if (Set(ref _isAiAnalyzing, value))
            {
                OnPropertyChanged(nameof(CanRunDeepAnalysis));
                RefreshAuditCoverage();
                RefreshCommands();
                PublishScanProgress();
                ResumePendingReadinessRefresh();
            }
        }
    }

    private int GetCachedAuditEventCount()
    {
        lock (_lastAuditEvents)
        {
            return _lastAuditEvents.Count;
        }
    }

    /// <summary>Enables the deep-analysis action when AI Hub and the shared AI service are available and an audit snapshot or collected events exist.</summary>
    public bool CanRunDeepAnalysis
    {
        get
        {
            lock (_lastAuditEvents)
            {
                return IsEnabled && !_isAuditing && !_isAiAnalyzing && !_checkingAuditIdentity
                    && (_lastAuditEvents.Count > 0 || HasAuditData) && _auditAiAvailable();
            }
        }
    }

    private bool CanStartDeepAnalysis => IsEnabled && !_isAuditing && !_isAiAnalyzing && !_checkingAuditIdentity
        && (GetCachedAuditEventCount() > 0 || HasAuditData) && _auditAiAvailable();

    public string AiStatusText
    {
        get => _aiStatusText;
        private set => Set(ref _aiStatusText, value);
    }

    public bool HasAiReport
    {
        get => _hasAiReport;
        private set => Set(ref _hasAiReport, value);
    }

    public string AiReportSummaryText
    {
        get => _aiReportSummaryText;
        private set => Set(ref _aiReportSummaryText, value);
    }

    public string AiReportMetaText
    {
        get => _aiReportMetaText;
        private set => Set(ref _aiReportMetaText, value);
    }

    public System.Collections.ObjectModel.ObservableCollection<AiReportFinding> AiReportFindings => _aiReportFindings;

    /// <summary>
    /// Scheduled audit interval in hours. 0 disables scheduling.
    /// </summary>
    public int ScanIntervalHours
    {
        get => _moduleSettingsRepository.SettingsConfig.Properties.ScanIntervalHours.Value;
        set
        {
            int normalized = AuditSchedule.NormalizeIntervalHours(value);
            if (_moduleSettingsRepository.SettingsConfig.Properties.ScanIntervalHours.Value == normalized)
            {
                return;
            }

            _moduleSettingsRepository.SettingsConfig.Properties.ScanIntervalHours.Value = normalized;
            OnPropertyChanged(nameof(ScanIntervalHours));
            OnPropertyChanged(nameof(IsSchedulingEnabled));
            OnPropertyChanged(nameof(ScheduleSummaryText));

            try
            {
                var snd = new SndAIHubSettings(_moduleSettingsRepository.SettingsConfig);
                _ipcSendMethod(snd.ToModuleJsonString());
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to persist the AI Hub scan interval", ex);
            }
        }
    }

    public bool IsSchedulingEnabled => AuditSchedule.IsSchedulingEnabled(ScanIntervalHours);

    /// <summary>Explains the current schedule state for the settings UI.</summary>
    public string ScheduleSummaryText
    {
        get
        {
            if (!IsSchedulingEnabled)
            {
                return "AIHub_ScheduleSummary_Off".GetLocalizedOrFallback("Off: audits run only when triggered manually");
            }

            DateTime now = DateTime.UtcNow;
            DateTime? next = AuditSchedule.NextRunUtc(_lastCompletedAuditUtc, now, ScanIntervalHours);
            string cadence = "AIHub_ScheduleSummary_CadenceFormat".FormatLocalized("Every {0} h", ScanIntervalHours);

            return next is null
                ? cadence
                : "AIHub_ScheduleSummary_NextFormat".FormatLocalized("{0} · next around {1:MM-dd HH:mm}", cadence, next.Value.ToLocalTime());
        }
    }

    /// <summary>
    /// Persists an audit result and refreshes the dashboard activity counters from the
    /// stored history (never from hardcoded values).
    /// </summary>
    private async Task SaveHistoryAndRefreshStatisticsAsync(AuditResult result)
    {
        try
        {
            int retentionDays = _moduleSettingsRepository.SettingsConfig.Properties.RetentionDays.Value;
            var storage = await GetAuditHistoryStorageAsync().ConfigureAwait(false);
            AuditHistoryStatistics statistics = await storage.SaveHistoryAndGetStatisticsAsync(result, retentionDays).ConfigureAwait(false);
            EnqueueOnUI(() => ApplyStatistics(statistics));
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to persist AI Hub audit history", ex);
        }
    }

    /// <summary>Projects stored history statistics onto the activity counters.</summary>
    private void ApplyStatistics(AuditHistoryStatistics statistics)
    {
        ActivityScansText = statistics.AuditCountText;
        ActiveDaysText = statistics.ActiveDayCountText;
        HealthAverageText = statistics.AverageHealthScoreText;
    }

    /// <summary>
    /// Sends the audited events to the sandboxed "security-audit" AI chain and
    /// surfaces the advisory issues in the Security Audit tab.
    /// </summary>
    // Optimization Execution (1:1 with Screenshot)
    private void ClearOptimizationCandidates(string action)
    {
        _observedOptimizationItems.RemoveAll(item => action is null || item.Action == action);
        foreach (var item in OptimizationCandidates.Where(item => action is null || item.Action == action).ToList())
        {
            item.PropertyChanged -= Candidate_PropertyChanged;
            OptimizationCandidates.Remove(item);
        }

        RecalculateCandidateMetrics();
    }

    private async Task<OptimizationAnalysisResult> AnalyzeOptimizationCandidatesAsync(List<TempFileInfo> items, CancellationToken token, string action = null)
    {
        var cache = action is null or "delete"
            ? await Task.Run(() => _cacheCleanupService.Value, token).ConfigureAwait(false)
            : null;
        EnqueueOnUI(() =>
        {
            if (action is null || action == "move")
            {
                _downloadsScanned = true;
            }

            if (action is null || action == "delete")
            {
                _cachesScanned = true;
                ApplyInventoryReport(cache.InventoryReport);
                PresentUserDirectorySummaries(cache.UserDirectorySummaries.ToArray());
            }

            _observedOptimizationItems.AddRange(items);
            RecalculateCandidateMetrics();
            OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_LocalCompleteReviewing".GetLocalizedOrFallback("Local scan complete. Reviewing with AI…");
        }, token);
        int finished = 0;
        var progress = new Progress<AiTaskProgress>(update =>
        {
            if (update.Stage == "Route")
            {
                Logger.LogInfo($"Optimization route: {update.StatusMessage}");
                return;
            }

            EnqueueOnUI(() =>
            {
                if (Volatile.Read(ref finished) != 0)
                {
                    return;
                }
                OptimizationWorkflowStatus = update.Stage == "Failover"
                    ? "AIHub_OptimizationWorkflow_Failover".GetLocalizedOrFallback("Main route did not complete. Reviewing with Fallback…")
                    : update.TotalBatches > 0
                    ? "AIHub_OptimizationWorkflow_BatchesFormat".FormatLocalized("AI analysis ({0}/{1} batches)", update.CompletedBatches, update.TotalBatches)
                    : "AIHub_OptimizationWorkflow_Analyzing".GetLocalizedOrFallback("Analyzing with AI...");
            }, token);
        });
        try
        {
            await Initialization.WaitAsync(token).ConfigureAwait(false);

            // A failed shared configuration load can be retried from General.
            // Resolve again on the worker if this page predates that successful retry.
            var service = _optimizationAnalysisService ??= await Task.Run(() => new OptimizationAnalysisService(), token).ConfigureAwait(false);
            var result = await service.AnalyzeAsync(items, PreferChinese() ? "zh-CN" : "en-US", progress, token).ConfigureAwait(false);
            Logger.LogInfo($"Optimization review finished: code={result.ErrorCode}, approved={result.Items.Count}, unreviewed={result.UnreviewedCount}, skipped={result.SkippedCount}");
            token.ThrowIfCancellationRequested();
            return result;
        }
        catch
        {
            foreach (var item in items)
            {
                item.ReviewState = "failed";
            }

            EnqueueOnUI(RecalculateCandidateMetrics);
            throw;
        }
        finally
        {
            Interlocked.Exchange(ref finished, 1);
        }
    }

    private void RunScanAll()
    {
        if (!CanSelectOptimizationItems)
        {
            return;
        }

        ClearOptimizationCandidates(null);

        _optimizationCts?.Dispose();
        _optimizationCts = new CancellationTokenSource();
        var token = _optimizationCts.Token;

        IsOptimizing = true;
        BeginInventoryScan();
        ResetScanProgress();
        ScanPhase = ScanPhase.Scanning;
        OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_Scanning".GetLocalizedOrFallback("Scanning...");
        BeginStage("Preparing scan");

        Task.Run(async () =>
        {
            try
            {
                EnqueueOnUI(() =>
                {
                    EndStage("Preparing scan");
                    BeginStage("Scan cache locations");
                    BeginStage("Scan Downloads");
                }, token);

                var downloadsTask = _downloadOrganizerService.ScanAsync(token);
                var cacheTask = _cacheCleanupService.Value.ScanAsync(token);

                await Task.WhenAll(downloadsTask, cacheTask);

                var downloads = await downloadsTask;
                var caches = await cacheTask;
                var analysis = await AnalyzeOptimizationCandidatesAsync(downloads.Concat(caches).ToList(), token);
                downloads = analysis.Items.Where(item => item.Action == "move").ToList();
                caches = analysis.Items.Where(item => item.Action == "delete").ToList();

                long dlBytes = downloads.Sum(d => d.SizeInBytes);
                long cacheBytes = caches.Sum(c => c.SizeInBytes);

                var allCandidates = new List<TempFileInfo>();
                allCandidates.AddRange(downloads);
                allCandidates.AddRange(caches);

                EnqueueOnUI(() =>
                {
                    EndStage("Scan cache locations");
                    EndStage("Scan Downloads");
                    EndStage("Finish");
                    ScanPhase = ScanPhase.SelectingTargets;

                    DownloadsItemCount = downloads.Count;
                    DownloadsBytes = dlBytes;
                    DownloadsStatusText = "AIHub_DownloadsStatus_FoundFormat".FormatLocalized("{0} item(s) found ({1})", downloads.Count, FormatBytes(dlBytes));

                    TemporaryFilesItemCount = caches.Count;
                    TemporaryFilesBytes = cacheBytes;
                    TemporaryFilesStatusText = "AIHub_TemporaryFilesStatus_FoundFormat".FormatLocalized("{0} item(s) found ({1})", caches.Count, FormatBytes(cacheBytes));

                    OptimizationCandidates.Clear();
                    foreach (var item in allCandidates)
                    {
                        item.PropertyChanged += Candidate_PropertyChanged;
                        OptimizationCandidates.Add(item);
                    }

                    RecalculateCandidateMetrics();
                    OptimizationWorkflowStatus = analysis.Describe(PreferChinese());
                    if (_cacheCleanupService.Value.ScanTruncated)
                    {
                        OptimizationWorkflowStatus += "AIHub_Optimization_ScanLimitReached".GetLocalizedOrFallback(" · Scan limit reached; showing reviewed subset");
                    }

                    ShowStatus(analysis.Describe(PreferChinese()), analysis.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning, optimization: true);
                }, token);
            }
            catch (OperationCanceledException)
            {
                EnqueueOnUI(() => StopOptimization(cancelled: true));
            }
            catch (Exception ex)
            {
                Logger.LogError($"Optimization scan failed: type={ex.GetType().Name}, hresult=0x{ex.HResult:X8}");
                EnqueueOnUI(() => StopOptimization(cancelled: false));
            }
            finally
            {
                EnqueueOnUI(() =>
                {
                    if (token.IsCancellationRequested)
                    {
                        StopOptimization(cancelled: true);
                    }

                    IsOptimizing = false;
                });
            }
        });
    }

    private void RunScanDownloads()
    {
        if (!CanSelectOptimizationItems)
        {
            return;
        }

        ClearOptimizationCandidates("move");

        _optimizationCts?.Dispose();
        _optimizationCts = new CancellationTokenSource();
        var token = _optimizationCts.Token;

        IsOptimizing = true;
        ResetScanProgress();
        ScanPhase = ScanPhase.Scanning;
        OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_ScanningDownloads".GetLocalizedOrFallback("Scanning Downloads root...");
        BeginStage("Scan Downloads");

        Task.Run(async () =>
        {
            try
            {
                var downloads = await _downloadOrganizerService.ScanAsync(token);
                var analysis = await AnalyzeOptimizationCandidatesAsync(downloads, token, "move");
                downloads = analysis.Items.ToList();
                long dlBytes = downloads.Sum(d => d.SizeInBytes);

                EnqueueOnUI(() =>
                {
                    EndStage("Scan Downloads");
                    EndStage("Finish");
                    ScanPhase = ScanPhase.SelectingTargets;

                    DownloadsItemCount = downloads.Count;
                    DownloadsBytes = dlBytes;
                    DownloadsStatusText = "AIHub_DownloadsStatus_FoundFormat".FormatLocalized("{0} item(s) found ({1})", downloads.Count, FormatBytes(dlBytes));

                    // Remove previous download items
                    var toRemove = OptimizationCandidates.Where(c => c.Action == "move").ToList();
                    foreach (var r in toRemove)
                    {
                        OptimizationCandidates.Remove(r);
                    }

                    foreach (var item in downloads)
                    {
                        item.PropertyChanged += Candidate_PropertyChanged;
                        OptimizationCandidates.Add(item);
                    }

                    RecalculateCandidateMetrics();
                    OptimizationWorkflowStatus = analysis.Describe(PreferChinese());
                    ShowStatus(analysis.Describe(PreferChinese()), analysis.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning, optimization: true);
                }, token);
            }
            catch (OperationCanceledException)
            {
                EnqueueOnUI(() => StopOptimization(cancelled: true));
            }
            catch (Exception ex)
            {
                Logger.LogError($"Optimization scan failed: type={ex.GetType().Name}, hresult=0x{ex.HResult:X8}");
                EnqueueOnUI(() => StopOptimization(cancelled: false));
            }
            finally
            {
                EnqueueOnUI(() =>
                {
                    if (token.IsCancellationRequested)
                    {
                        StopOptimization(cancelled: true);
                    }

                    IsOptimizing = false;
                });
            }
        });
    }

    private void RunScanTemporaryFiles()
    {
        if (!CanSelectOptimizationItems)
        {
            return;
        }

        ClearOptimizationCandidates("delete");

        _optimizationCts?.Dispose();
        _optimizationCts = new CancellationTokenSource();
        var token = _optimizationCts.Token;

        IsOptimizing = true;
        BeginInventoryScan();
        ResetScanProgress();
        ScanPhase = ScanPhase.Scanning;
        OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_ScanningTempFiles".GetLocalizedOrFallback("Scanning Temporary files...");
        BeginStage("Scan cache locations");

        Task.Run(async () =>
        {
            try
            {
                var caches = await _cacheCleanupService.Value.ScanAsync(token);
                var analysis = await AnalyzeOptimizationCandidatesAsync(caches, token, "delete");
                caches = analysis.Items.ToList();
                long cacheBytes = caches.Sum(c => c.SizeInBytes);

                EnqueueOnUI(() =>
                {
                    EndStage("Scan cache locations");
                    EndStage("Finish");
                    ScanPhase = ScanPhase.SelectingTargets;

                    TemporaryFilesItemCount = caches.Count;
                    TemporaryFilesBytes = cacheBytes;
                    TemporaryFilesStatusText = "AIHub_TemporaryFilesStatus_FoundFormat".FormatLocalized("{0} item(s) found ({1})", caches.Count, FormatBytes(cacheBytes));

                    // Remove previous cache items
                    var toRemove = OptimizationCandidates.Where(c => c.Action == "delete").ToList();
                    foreach (var r in toRemove)
                    {
                        OptimizationCandidates.Remove(r);
                    }

                    foreach (var item in caches)
                    {
                        item.PropertyChanged += Candidate_PropertyChanged;
                        OptimizationCandidates.Add(item);
                    }

                    RecalculateCandidateMetrics();
                    OptimizationWorkflowStatus = analysis.Describe(PreferChinese());
                    if (_cacheCleanupService.Value.ScanTruncated)
                    {
                        OptimizationWorkflowStatus += "AIHub_Optimization_ScanLimitReached".GetLocalizedOrFallback(" · Scan limit reached; showing reviewed subset");
                    }

                    ShowStatus(analysis.Describe(PreferChinese()), analysis.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning, optimization: true);
                }, token);
            }
            catch (OperationCanceledException)
            {
                EnqueueOnUI(() => StopOptimization(cancelled: true));
            }
            catch (Exception ex)
            {
                Logger.LogError($"Optimization scan failed: type={ex.GetType().Name}, hresult=0x{ex.HResult:X8}");
                EnqueueOnUI(() => StopOptimization(cancelled: false));
            }
            finally
            {
                EnqueueOnUI(() =>
                {
                    if (token.IsCancellationRequested)
                    {
                        StopOptimization(cancelled: true);
                    }

                    IsOptimizing = false;
                });
            }
        });
    }

    private void SelectAllCandidates()
    {
        SetVisibleSelection(true);
    }

    private void StopOptimization(bool cancelled)
    {
        if (IsInventoryScanning)
        {
            InventoryStatusText = cancelled
                ? "AIHub_Inventory_StatusCancelled".GetLocalizedOrFallback("Analysis cancelled. The previous inventory is retained.")
                : "AIHub_Inventory_StatusFailed".GetLocalizedOrFallback("Analysis could not finish. The previous inventory is retained.");
            IsInventoryScanning = false;
        }

        _scanProgress.Reset();
        ScanPhase = cancelled ? ScanPhase.Idle : ScanPhase.Failed;
        OptimizationWorkflowStatus = cancelled ? "AIHub_OptimizationWorkflow_ScanCancelled".GetLocalizedOrFallback("Scan cancelled") : "AIHub_OptimizationWorkflow_ScanFailed".GetLocalizedOrFallback("Scan failed");
        PublishScanProgress();
        ShowStatus(OptimizationWorkflowStatus, cancelled ? InfoBarSeverity.Informational : InfoBarSeverity.Error, optimization: true);
    }

    private void DeselectAllCandidates()
    {
        SetVisibleSelection(false);
    }

    private void SetVisibleSelection(bool selected)
    {
        if (!CanSelectOptimizationItems)
        {
            return;
        }

        // Snapshot before editing: the selected-only filter changes as selections change.
        var visible = OptimizationCategories.SelectMany(category => category.VisibleItems).ToHashSet();
        _updatingSelection = true;
        try
        {
            foreach (var item in OptimizationCandidates.Where(visible.Contains))
            {
                item.IsSelected = selected;
            }
        }
        finally
        {
            _updatingSelection = false;
            UpdateSelectionMetrics();
        }
    }

    private void Candidate_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TempFileInfo.IsSelected) && !_updatingSelection)
        {
            UpdateSelectionMetrics();
        }
    }

    private string DescribeOptimizationScope(string action, bool scanned)
    {
        var items = _observedOptimizationItems.Concat(OptimizationCandidates).Distinct().Where(item => item.Action == action).ToList();
        if (items.Count == 0)
        {
            return scanned ? "AIHub_DescribeScope_NoEligible".GetLocalizedOrFallback("No eligible files found") : "AIHub_DescribeScope_NotScanned".GetLocalizedOrFallback("Not scanned yet");
        }

        int approved = OptimizationCandidates.Count(item => item.Action == action);
        return "AIHub_DescribeScope_FoundFormat".FormatLocalized(
            "{0:N0} files found · {1} · {2:N0} actionable",
            items.Count, FormatBytes(items.Sum(item => item.SizeInBytes)), approved);
    }

    private void RecalculateCandidateMetrics()
    {
        CandidatesCount = OptimizationCandidates.Count;
        CandidatesBytes = OptimizationCandidates.Sum(c => c.SizeInBytes);
        if (_presentation.Defer(AIHubPresentationPart.Optimization, RecalculateCandidateMetrics))
        {
            UpdateSelectionMetrics();
            return;
        }

        var expandedCategories = OptimizationCategories.Where(category => category.IsExpanded)
            .Select(category => (category.Items[0].Action, category.Name, category.Path)).ToHashSet();
        var expandedGroups = CacheGroups.Concat(CacheGroups.SelectMany(group => group.Projects))
            .Where(group => group.IsExpanded).Select(group => (group.Family, group.Location)).ToHashSet();
        OptimizationCategories.Clear();
        DownloadCategories.Clear();
        CacheCategories.Clear();
        CacheGroups.Clear();
        var approved = OptimizationCandidates.ToHashSet();
        foreach (var items in _observedOptimizationItems.Concat(OptimizationCandidates).Distinct().GroupBy(item => (item.Action, item.Category, Root: string.IsNullOrEmpty(item.CacheRoot) ? Path.GetDirectoryName(item.FilePath) : item.CacheRoot))
            .OrderBy(group => group.Key.Action == "move" ? 0 : 1).ThenByDescending(group => group.Sum(item => item.SizeInBytes)))
        {
            var snapshot = items.ToList();
            var actionable = snapshot.Where(approved.Contains).ToList();
            var group = new OptimizationCategoryViewModel(snapshot, actionable.Count, () => RunExecuteOptimization(actionable)) { IsEnabled = IsEnabled && !IsOptimizing && actionable.Count > 0 };
            group.IsExpanded = expandedCategories.Contains((snapshot[0].Action, group.Name, group.Path));
            OptimizationCategories.Add(group);
            (items.Key.Action == "move" ? DownloadCategories : CacheCategories).Add(group);
        }

        foreach (string family in new[] { "development", "packages", "editors", "browsers", "system" })
        {
            var categories = CacheCategories.Where(category => category.Family == family).ToList();
            if (categories.Count == 0)
            {
                continue;
            }

            var actionable = categories.SelectMany(category => category.Items).Where(approved.Contains).ToList();
            var projects = new List<OptimizationGroupViewModel>();
            if (family == "development")
            {
                foreach (var project in categories.GroupBy(category => category.Items[0].DevelopmentRepository, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(project => project.Sum(category => category.Items.Sum(item => item.SizeInBytes))))
                {
                    var projectItems = project.SelectMany(category => category.Items).Where(approved.Contains).ToList();
                    projects.Add(new OptimizationGroupViewModel("project", project.ToList(), () => RunExecuteOptimization(projectItems))
                    {
                        Name = Path.GetFileName(project.Key),
                        Location = project.Key,
                        IsExpanded = expandedGroups.Contains(("project", project.Key)),
                    });
                }
            }

            CacheGroups.Add(new OptimizationGroupViewModel(family, categories, () => RunExecuteOptimization(actionable))
            {
                Projects = projects,
                IsExpanded = expandedGroups.Contains((family, string.Empty)),
            });
        }

        OnPropertyChanged(nameof(DownloadsResultSummary));
        OnPropertyChanged(nameof(CacheResultSummary));
        OnPropertyChanged(nameof(OptimizationResultsSummary));
        OnPropertyChanged(nameof(ScannedCandidatesText));
        OnPropertyChanged(nameof(ApprovedCandidatesText));
        OnPropertyChanged(nameof(CleanableCapacityText));
        OnPropertyChanged(nameof(HasDownloadResults));
        OnPropertyChanged(nameof(HasCacheResults));
        OnPropertyChanged(nameof(HasOptimizationResults));
        UpdateSelectionMetrics();
    }

    private void UpdateSelectionMetrics()
    {
        var selected = OptimizationCandidates.Where(c => c.IsSelected).ToList();
        SelectedCandidatesCount = selected.Count;
        SelectedCandidatesBytes = selected.Sum(c => c.SizeInBytes);
        if (!_presentation.IsActive)
        {
            _presentation.Defer(AIHubPresentationPart.Optimization, RecalculateCandidateMetrics);
            RefreshCommands();
            return;
        }

        RefreshFluentSelection();
        foreach (var category in OptimizationCategories)
        {
            category.RefreshSelection();
        }
        ApplyOptimizationFilters();
        OnPropertyChanged(nameof(CandidatesSummary));
        OnPropertyChanged(nameof(SelectedCandidatesSummary));
        OnPropertyChanged(nameof(HasCandidates));
        OnPropertyChanged(nameof(CanExecuteOptimization));
        RefreshCommands();
    }

    private void ApplyOptimizationFilters()
    {
        if (_presentation.Defer(AIHubPresentationPart.Optimization, RecalculateCandidateMetrics))
        {
            return;
        }

        var terms = _optimizationSearchText.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        bool Matches(TempFileInfo item) => _optimizationFilterIndex switch
        {
            1 => item.ReviewState == "approved",
            2 => item.ReviewState == "skipped",
            3 => item.ReviewState == "failed" || !string.IsNullOrEmpty(item.ExecutionError),
            4 => item.ReviewState == "approved" && item.IsSelected,
            _ => true,
        } && terms.All(term => item.FileName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.FilePath.Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.Category.Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.DisplayReason.Contains(term, StringComparison.OrdinalIgnoreCase));
        foreach (var category in OptimizationCategories)
        {
            category.ApplyFilter(Matches);
        }
        foreach (var group in CacheGroups.Concat(CacheGroups.SelectMany(group => group.Projects)))
        {
            group.RefreshSelection();
        }
        OnPropertyChanged(nameof(FilteredCandidatesSummary));
        OnPropertyChanged(nameof(HasFilteredOptimizationResults));
    }

    private void RunExecuteOptimization(List<TempFileInfo> requestedItems = null)
    {
        // Native command callbacks can arrive without a managed synchronization context.
        var previousContext = SynchronizationContext.Current;
        try
        {
            if (_dispatcherQueue?.HasThreadAccess == true)
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(_dispatcherQueue));
            }

            _ = ExecuteOptimizationAsync(requestedItems);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    private async Task ExecuteOptimizationAsync(List<TempFileInfo> requestedItems)
    {
        if (!CanSelectOptimizationItems)
        {
            return;
        }
        var available = OptimizationCandidates.ToHashSet();
        var selectedItems = (requestedItems ?? OptimizationCandidates.ToList())
            .Where(item => available.Contains(item) && item.IsSelected && item.IsActionable).Distinct().ToList();
        if (selectedItems.Count == 0 || RequestOptimizationConfirmation == null)
        {
            return;
        }

        _isConfirmingOptimization = true;
        RefreshCommands();
        try
        {
            bool confirmed = await RequestOptimizationConfirmation.Invoke(selectedItems.AsReadOnly());
            if (!confirmed || _disposed || !IsEnabled || IsOptimizing)
            {
                return;
            }
            available = OptimizationCandidates.ToHashSet();
            if (selectedItems.Any(item => !available.Contains(item) || !item.IsSelected || !item.IsActionable))
            {
                ShowStatus("AIHub_Optimization_PlanChanged".GetLocalizedOrFallback("The reviewed selection changed. Review it again before executing."), InfoBarSeverity.Warning, optimization: true);
                return;
            }

            _optimizationCts?.Dispose();
            _optimizationCts = new CancellationTokenSource();
            var token = _optimizationCts.Token;
            Interlocked.Increment(ref _optimizationHistoryGeneration);
            IsOptimizing = true;
            IsExecutingOptimization = true;
            OptimizationProgress = 0;
            foreach (var group in OptimizationCategories)
            {
                group.Processed = 0;
            }
            ScanPhase = ScanPhase.ExecutionPending;
            OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_ExecutingConfirmed".GetLocalizedOrFallback("Executing confirmed actions...");
            long lastProgressTicks = 0;
            var progress = new Progress<OptimizationExecutionProgress>(update =>
            {
                long now = Environment.TickCount64;
                if (update.ProcessedCount != update.TotalCount && now - lastProgressTicks < 100)
                {
                    return;
                }
                lastProgressTicks = now;
                EnqueueOnUI(() =>
                {
                    if (!IsExecutingOptimization || _optimizationCts?.Token != token)
                    {
                        return;
                    }
                    OptimizationProgress = update.TotalCount == 0 ? 0 : 100.0 * update.ProcessedCount / update.TotalCount;
                    OptimizationWorkflowStatus = "AIHub_OptimizationWorkflow_ExecutingProgressFormat".FormatLocalized(
                        "Executing confirmed actions... ({0}/{1})", update.ProcessedCount, update.TotalCount);
                });
            });
            var executor = await Task.Run(() => OptimizationExecutor, token);
            var result = await executor.ExecuteAsync(selectedItems, progress, token);
            if (_disposed)
            {
                return;
            }
            var removed = result.SucceededItems.ToHashSet();
            _observedOptimizationItems.RemoveAll(removed.Contains);
            var remaining = OptimizationCandidates.Where(item => !removed.Contains(item)).ToList();
            foreach (var item in result.SucceededItems)
            {
                item.PropertyChanged -= Candidate_PropertyChanged;
            }
            OptimizationCandidates.Clear();
            foreach (var item in remaining)
            {
                OptimizationCandidates.Add(item);
            }
            foreach (var skippedItem in result.Skipped)
            {
                skippedItem.Item.IsSelected = false;
                skippedItem.Item.ReviewState = "skipped";
                skippedItem.Item.ReasonEn = "Skipped because the file is currently in use.";
                skippedItem.Item.ReasonZh = "文件正在被占用，已跳过。";
            }
            foreach (var failure in result.FailedItems)
            {
                failure.Item.ExecutionError = failure.Reason;
            }
            RecalculateCandidateMetrics();
            var record = result.Record;
            var run = new OptimizationRunViewModel(record);
            _optimizationHistorySnapshot = new[] { record }.Concat(_optimizationHistorySnapshot).Take(20).ToArray();
            PresentOptimizationHistory(record.RunId);
            ScanPhase = ScanPhase.SelectingTargets;
            OptimizationProgress = record.TotalCount == 0 ? 0 : 100.0 * record.ProcessedCount / record.TotalCount;
            OptimizationWorkflowStatus = run.Summary;
            string detail = record.HistoryError ?? record.FailureReason;
            ShowStatus(string.IsNullOrWhiteSpace(detail) ? run.Summary : $"{run.Summary} — {detail}",
                record.State == "completed" && string.IsNullOrEmpty(record.HistoryError) ? InfoBarSeverity.Success : InfoBarSeverity.Warning, optimization: true);
        }
        catch (Exception ex)
        {
            Logger.LogError($"Optimization execution failed: type={ex.GetType().Name}, hresult=0x{ex.HResult:X8}");
            if (!_disposed)
            {
                ShowStatus("AIHub_Optimization_ExecutionFailed".GetLocalizedOrFallback("The operation could not finish. Review the execution history before trying again."), InfoBarSeverity.Error, optimization: true);
            }
        }
        finally
        {
            _isConfirmingOptimization = false;
            IsOptimizing = false;
            RefreshCommands();
        }
    }

    private void EnqueueOnUI(Action action)
    {
        if (_disposed)
        {
            return;
        }

        if (_dispatcherQueue != null)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                if (!_disposed)
                {
                    action();
                }
            });
        }
        else
        {
            action();
        }
    }

    private void EnqueueOnUI(Action action, CancellationToken token) => EnqueueOnUI(() =>
    {
        if (!token.IsCancellationRequested)
        {
            action();
        }
    });

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024 * 1024 * 1024)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F1} GB", bytes / (1024.0 * 1024 * 1024));
        }

        if (bytes >= 1024 * 1024)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F1} MB", bytes / (1024.0 * 1024));
        }

        if (bytes >= 1024)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F1} KB", bytes / 1024.0);
        }

        return string.Format(CultureInfo.InvariantCulture, "{0} B", bytes);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            SetPresentationActive(false);
            _presentation.Dispose();
            if (IsAiAnalyzing)
            {
                CompleteAiInterruption(_auditOverviewSnapshot, cancelled: true);
            }
            _disposed = true;
            _readinessRefreshGeneration++;
            _pendingReadinessRefresh = null;
            _auditClock.Dispose();
            _optimizationClock.Dispose();
            DisposeFluentView();
            Inventory.PropertyChanged -= OnInventoryChanged;
            _readinessCts?.Cancel();
            AiHubViewModel.ReleaseShared(AiHub);
            if (_aiEngine is not null)
            {
                _aiEngine.StateChanged -= OnEngineStateChanged;
            }
            _auditCts?.Cancel();
            _auditCts?.Dispose();
            _auditEvidenceSession.Dispose();
            _weeklyReportService?.Dispose();
            _optimizationCts?.Cancel();
            _optimizationCts?.Dispose();
        }
    }
}
