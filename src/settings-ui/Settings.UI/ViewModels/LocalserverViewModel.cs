// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Kit.GPOWrapper;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Interfaces;
using Kit.Settings.UI.Services;
using LocalServerHub.Core.Commands;
using LocalServerHub.Core.Configuration;
using LocalServerHub.Core.Logging;
using LocalServerHub.Core.Models;
using LocalServerHub.Windows;
using LocalServerHub.Windows.Native;
using LocalserverLib.Common;
using ManagedCommon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Kit.Settings.UI.ViewModels
{
    public sealed class EnvironmentCheckChipModel : INotifyPropertyChanged, ILiveLocalizable
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public EnvironmentCheckItem Item { get; }
        public string Label { get; private set; } = string.Empty;
        public Brush Brush { get; }
        public Brush BackgroundBrush { get; }
        public Brush ForegroundBrush { get; }
        public string StatusGlyph { get; }
        public string Tooltip { get; private set; } = string.Empty;
        public EnvironmentCheckFix? Fix { get; }
        public bool HasCommand => !string.IsNullOrWhiteSpace(Fix?.Command);
        public bool CanReleasePort => Fix is { Port: not null, ProcessId: not null, ProcessStartTimeUtcFileTime: not null };
        public Visibility FixVisibility => HasCommand || CanReleasePort ? Visibility.Visible : Visibility.Collapsed;
        public Visibility FixCommandVisibility => HasCommand ? Visibility.Visible : Visibility.Collapsed;
        public Visibility ReleasePortVisibility => CanReleasePort ? Visibility.Visible : Visibility.Collapsed;

        public EnvironmentCheckChipModel(EnvironmentCheckItem item, Brush brush, ElementTheme? theme = null)
        {
            ArgumentNullException.ThrowIfNull(item);
            Item = item;
            Brush = brush;
            string bgKey = item.Status switch
            {
                EnvironmentCheckStatus.Success => "BadgeSuccessBackgroundBrush",
                EnvironmentCheckStatus.Warning => "BadgeWarningBackgroundBrush",
                EnvironmentCheckStatus.Error => "BadgeCriticalBackgroundBrush",
                _ => "SubtleFillColorSecondaryBrush",
            };
            string fgKey = item.Status switch
            {
                EnvironmentCheckStatus.Success => "BadgeSuccessForegroundBrush",
                EnvironmentCheckStatus.Warning => "BadgeWarningForegroundBrush",
                EnvironmentCheckStatus.Error => "BadgeCriticalForegroundBrush",
                _ => "TextFillColorSecondaryBrush",
            };
            BackgroundBrush = ThemeBrushHelper.GetBrush(bgKey, ThemeBrushHelper.StrokeDefaultBrush, theme);
            ForegroundBrush = ThemeBrushHelper.GetBrush(fgKey, ThemeBrushHelper.SecondaryTextBrush, theme);
            StatusGlyph = item.Status switch
            {
                EnvironmentCheckStatus.Success => "\uE73E",
                EnvironmentCheckStatus.Warning => "\uE7BA",
                EnvironmentCheckStatus.Error => "\uEA39",
                _ => "\uE946",
            };
            Fix = item.Fix;
            RefreshLocalization();
        }

        public void RefreshLocalization()
        {
            string title = Item.Name switch
            {
                "Working directory" => "Localserver_CheckWorkingDirectory".GetLocalized(),
                "Executable" => "Localserver_CheckExecutable".GetLocalized(),
                "Service health" => "Localserver_CheckServiceHealth".GetLocalized(),
                "Health probe" => "Localserver_CheckHealthProbe".GetLocalized(),
                "Port" => "Localserver_CheckPort".GetLocalized(),
                _ => Item.Name,
            };
            Label = title;
            if (Item.Name.StartsWith("Runtime: ", StringComparison.Ordinal))
            {
                Label = Item.Name["Runtime: ".Length..];
                title = LocalserverViewModel.FormatMessage("Localserver_CheckRuntimeTitle", "Runtime: {0}", Label);
            }

            string tip = string.IsNullOrWhiteSpace(Item.Summary) ? title : $"{title}\n{Item.Summary.Relocalize()}";
            if (Item.Fix is { } fix)
            {
                if (!string.IsNullOrWhiteSpace(fix.Description))
                {
                    tip += $"\n\n{fix.Description.Relocalize()}";
                }
                if (!string.IsNullOrWhiteSpace(fix.Command))
                {
                    tip += $"\n{fix.Command}";
                }
            }

            Tooltip = tip;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tooltip)));
        }
    }

    public sealed class LineRowViewModel : INotifyPropertyChanged, IDisposable, ILiveLocalizable
    {
        private readonly ServiceRunner _runner;
        private readonly LocalserverViewModel _parent;
        private readonly SecretStore? _secretStore;
        private string? _selectedPresetName;
        private bool _isExpanded;
        private bool _isConfigExpanded;
        private int _recentBarCapacity = 240;
        private ProcessResourceSample? _lastResourceSample;
        private DateTimeOffset? _lastResourceSampleAtUtc;
        private long _lastResourceGeneration;
        private bool _disposed;

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<StatusBarViewModel> RecentBars { get; } = new();

        public bool IsConfigExpanded
        {
            get => _isConfigExpanded;
            set
            {
                if (_isConfigExpanded != value)
                {
                    bool wasExpanded = _isConfigExpanded;
                    _isConfigExpanded = value;
                    OnPropertyChanged(nameof(IsConfigExpanded));
                    OnPropertyChanged(nameof(ExpandGlyph));
                    OnPropertyChanged(nameof(ConfigVisibility));
                    if (wasExpanded && !value)
                    {
                        _ = _parent.FlushPendingSaveAsync();
                    }
                }
            }
        }

        public string ExpandGlyph => _isConfigExpanded ? "\uE70E" : "\uE70D";
        public Visibility ConfigVisibility => _isConfigExpanded ? Visibility.Visible : Visibility.Collapsed;
        public Visibility StatusVisibility => State.IsActive() || State.IsFaulted() ? Visibility.Visible : Visibility.Collapsed;
        public Brush UptimeBrush => ThemeBrushHelper.GetBrush(
            State.IsActive() ? "SystemFillColorSuccessBrush" : "TextFillColorSecondaryBrush",
            State.IsActive() ? ThemeBrushHelper.SuccessBrush : ThemeBrushHelper.SecondaryTextBrush);
        public string LockTooltip => "Localserver_LineLockedRunning".GetLocalized();
        public string PortHintText => PortValue > 0 ? string.Empty : "Localserver_PortNoneHint".GetLocalized();

        public void RefreshLocalization()
        {
            OnPropertyChanged(nameof(StateLabel));
            OnPropertyChanged(nameof(LockTooltip));
            OnPropertyChanged(nameof(PortHintText));
            OnPropertyChanged(nameof(AdoptedTooltip));
        }

        public void RefreshThemeBrushes()
        {
            OnPropertyChanged(nameof(StateBrush));
            OnPropertyChanged(nameof(UptimeBrush));
            OnPropertyChanged(nameof(TagBrush));
            OnPropertyChanged(nameof(TagBackgroundBrush));
        }

        public void ToggleConfigExpanded() => IsConfigExpanded = !IsConfigExpanded;

        public void SetRecentBarCapacity(int capacity)
        {
            if (capacity < 1)
            {
                return;
            }

            _recentBarCapacity = capacity;
            while (RecentBars.Count > _recentBarCapacity)
            {
                RecentBars.RemoveAt(0);
            }
        }

        public string? SelectedPresetName
        {
            get => _selectedPresetName;
            set
            {
                if (_selectedPresetName != value)
                {
                    _selectedPresetName = value;
                    OnPropertyChanged(nameof(SelectedPresetName));
                    OnPropertyChanged(nameof(ResolvedCommandText));
                }
            }
        }

        public ServiceRunner Runner => _runner;
        public ServiceDefinition Definition => _runner.Definition;
        public string Id => Definition.Id;

        public string Name
        {
            get => Definition.Name;
            set
            {
                if (Definition.Name != value)
                {
                    var updated = Definition with { Name = value };
                    _runner.UpdateDefinition(updated);
                    OnPropertyChanged(nameof(Name));
                    OnPropertyChanged(nameof(ResolvedCommandText));
                    _parent.ScheduleAutoSave();
                }
            }
        }

        public string Executable
        {
            get => Definition.Executable;
            set
            {
                if (Definition.Executable != value)
                {
                    var updated = Definition with { Executable = value };
                    _runner.UpdateDefinition(updated);
                    OnPropertyChanged(nameof(Executable));
                    OnPropertyChanged(nameof(ResolvedCommandText));
                    _parent.ScheduleAutoSave();
                }
            }
        }

        public string Cwd
        {
            get => Definition.Cwd;
            set
            {
                if (Definition.Cwd != value)
                {
                    var updated = Definition with { Cwd = value };
                    _runner.UpdateDefinition(updated);
                    OnPropertyChanged(nameof(Cwd));
                    OnPropertyChanged(nameof(ResolvedCommandText));
                    _parent.ScheduleAutoSave();
                }
            }
        }

        public string BaseArgsText
        {
            get => ArgumentText.Format(Definition.BaseArgs);
            set
            {
                var parsed = ArgumentText.Parse(value);
                var updated = Definition with { BaseArgs = parsed };
                _runner.UpdateDefinition(updated);
                OnPropertyChanged(nameof(BaseArgsText));
                OnPropertyChanged(nameof(ResolvedCommandText));
                _parent.ScheduleAutoSave();
            }
        }

        public double PortValue
        {
            get => Definition.DefaultPort ?? 0;
            set
            {
                int? port = value > 0 ? (int)value : null;
                var updated = Definition with { DefaultPort = port };
                _runner.UpdateDefinition(updated);
                OnPropertyChanged(nameof(PortValue));
                OnPropertyChanged(nameof(PortText));
                OnPropertyChanged(nameof(PortHintText));
                OnPropertyChanged(nameof(ResolvedCommandText));
                _parent.ScheduleAutoSave();
            }
        }

        public string TagLabel => Definition.Tags.Count > 0 ? Definition.Tags[0].ToUpperInvariant() : string.Empty;
        public Visibility TagVisibility => Definition.Tags.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public bool IsAdopted => _runner.IsRecovered && State.IsActive();
        public Visibility AdoptedVisibility => IsAdopted ? Visibility.Visible : Visibility.Collapsed;
        public string AdoptedTooltip => "Localserver_AdoptedTooltip".GetLocalized();

        public Brush TagBrush => ThemeBrushHelper.GetBrush(
            Definition.Tags.Count > 0
                ? Definition.Tags[0].ToLowerInvariant() switch
                {
                    "web" => "BadgeInfoForegroundBrush",
                    "ai" or "gpu" => "BadgeWarningForegroundBrush",
                    "db" or "database" => "BadgeSuccessForegroundBrush",
                    _ => "TextFillColorSecondaryBrush",
                }
                : "TextFillColorSecondaryBrush",
            ThemeBrushHelper.SecondaryTextBrush);

        public Brush TagBackgroundBrush => ThemeBrushHelper.GetBrush(
            Definition.Tags.Count > 0
                ? Definition.Tags[0].ToLowerInvariant() switch
                {
                    "web" => "BadgeInfoBackgroundBrush",
                    "ai" or "gpu" => "BadgeWarningBackgroundBrush",
                    "db" or "database" => "BadgeSuccessBackgroundBrush",
                    _ => "SubtleFillColorSecondaryBrush",
                }
                : "SubtleFillColorSecondaryBrush",
            ThemeBrushHelper.StrokeDefaultBrush);

        public string PortText => (_runner.Port ?? Definition.DefaultPort)?.ToString(CultureInfo.InvariantCulture) ?? "—";

        public ServiceState State => _runner.State;
        public string StateLabel => LocalserverViewModel.GetStateLabel(State, _runner.HealthProbePassed);

        public Brush StateBrush => State.ToSeverity(_runner.HealthProbePassed) switch
        {
            ServiceSeverity.Success => ThemeBrushHelper.SuccessBrush,
            ServiceSeverity.Caution => ThemeBrushHelper.CautionBrush,
            ServiceSeverity.Critical => ThemeBrushHelper.CriticalBrush,
            _ => ThemeBrushHelper.StrokeDefaultBrush,
        };

        public string UptimeText
        {
            get
            {
                if (_runner.StartedAtUtc is not { } startedAt || !State.IsActive())
                {
                    return "—";
                }

                TimeSpan elapsed = DateTimeOffset.UtcNow - startedAt;
                return elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
            }
        }

        public string CpuText { get; private set; } = "0.0%";
        public double CpuPercent { get; private set; }
        public string MemoryText { get; private set; } = "0 MB";
        public double MemoryPercent { get; private set; }
        public string PidText
        {
            get
            {
                if (_runner.ProcessId is not { } rootPid)
                {
                    return "—";
                }

                if (_lastResourceSample?.Members is { Count: > 1 } members)
                {
                    var payload = members.FirstOrDefault(m => m.ProcessId != rootPid
                        && !m.Name.Equals("cmd", StringComparison.OrdinalIgnoreCase)
                        && !m.Name.Equals("powershell", StringComparison.OrdinalIgnoreCase)
                        && !m.Name.Equals("pwsh", StringComparison.OrdinalIgnoreCase)
                        && !m.Name.Equals("conhost", StringComparison.OrdinalIgnoreCase));

                    if (payload is not null)
                    {
                        return $"{rootPid} ➔ {payload.ProcessId}";
                    }
                }

                return rootPid.ToString(CultureInfo.InvariantCulture);
            }
        }

        public string PidTooltip
        {
            get
            {
                if (_runner.ProcessId is not { } rootPid)
                {
                    return string.Empty;
                }

                if (_lastResourceSample?.Members is { Count: > 0 } members)
                {
                    var lines = members.Select(m => $"{m.Name} (PID {m.ProcessId}): {m.WorkingSetBytes / (1024 * 1024)} MB");
                    return string.Join(Environment.NewLine, lines);
                }

                return $"PID {rootPid}";
            }
        }

        public bool IsRunning => State.IsActive();
        public bool IsEditable => _parent.IsEnabled && !_parent.IsCatalogBusy && State.AllowsEditing();
        public Visibility LockVisibility => IsRunning ? Visibility.Visible : Visibility.Collapsed;
        public bool CanToggle => _parent.IsEnabled && !_parent.IsCatalogBusy && !State.IsTransitional() && (State.CanStop() || State.CanStart());
        public bool CanRestart => _parent.IsEnabled && !_parent.IsCatalogBusy && !State.IsTransitional() && (State.CanStart() || State.CanStop());
        public bool CanForceKill => _parent.IsEnabled && !_parent.IsCatalogBusy && State.IsActive();

        public bool IsOn
        {
            get => State is ServiceState.Running or ServiceState.Starting or ServiceState.Preflight or ServiceState.Backoff;
            set
            {
                if (!CanToggle)
                {
                    return;
                }

                if (value && State.CanStart())
                {
                    _ = _parent.StartLineAsync(this);
                }
                else if (!value && State.CanStop())
                {
                    _ = _parent.StopLineAsync(this);
                }
            }
        }

        public Visibility OpenUrlVisibility =>
            State == ServiceState.Running && OpenUrl != null
                ? Visibility.Visible
                : Visibility.Collapsed;

        public Uri? OpenUrl
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Definition.OpenUrl))
                {
                    return null;
                }

                var expander = VariableExpander.ForService(Definition, _runner.Port ?? Definition.DefaultPort, _secretStore);
                string expanded = expander.Expand(Definition.OpenUrl).Trim();
                return expander.Unresolved.Count == 0
                    && Uri.TryCreate(expanded, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    ? uri
                    : null;
            }
        }

        public string ResolvedCommandText => _runner.DescribeCommand(_selectedPresetName);

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    OnPropertyChanged(nameof(IsExpanded));
                }
            }
        }

        public ObservableCollection<ParameterSettingViewModel> Parameters { get; } = new();

        public IReadOnlyList<double> CpuHistory => _cpuHistory;
        private readonly List<double> _cpuHistory = new();

        public LineRowViewModel(ServiceRunner runner, LocalserverViewModel parent, SecretStore? secretStore = null)
        {
            ArgumentNullException.ThrowIfNull(runner);
            ArgumentNullException.ThrowIfNull(parent);

            _runner = runner;
            _parent = parent;
            _secretStore = secretStore;

            foreach (var p in runner.Definition.Parameters)
            {
                Parameters.Add(new ParameterSettingViewModel(p));
            }

            _runner.StateChanged += OnRunnerStateChanged;
        }

        private void OnRunnerStateChanged(object? sender, ServiceStateChangedEventArgs e)
        {
            _parent.Dispatcher.TryEnqueue(() =>
            {
                if (!_disposed)
                {
                    RaiseAll();
                    _parent.NotifyCatalogState();
                }
            });
        }

        public void RecordCpuSample(double? cpuPercent)
        {
            double clamped = Math.Clamp(cpuPercent ?? 0d, 0d, 100d);
            _cpuHistory.Add(clamped);
            while (_cpuHistory.Count > 60)
            {
                _cpuHistory.RemoveAt(0);
            }

            CpuPercent = clamped;
            CpuText = !cpuPercent.HasValue ? "—" : (clamped > 0d && clamped < 0.1d) ? "<0.1%" : $"{clamped:F1}%";
            OnPropertyChanged(nameof(CpuPercent));
            OnPropertyChanged(nameof(CpuText));

            if (_parent.SelectedLine == this)
            {
                _parent.Dispatcher.TryEnqueue(_parent.NotifySelectedLineCpuUpdated);
            }
        }

        public void SetMemoryText(string mem, double memoryPercent = 0d)
        {
            MemoryText = mem;
            MemoryPercent = Math.Clamp(memoryPercent, 0d, 100d);
            OnPropertyChanged(nameof(MemoryText));
            OnPropertyChanged(nameof(MemoryPercent));

            if (_parent.SelectedLine == this)
            {
                _parent.Dispatcher.TryEnqueue(_parent.NotifySelectedLineMemoryUpdated);
            }
        }

        public async Task RefreshResourceSampleAsync(ProcessTreeSnapshot? treeSnapshot = null, CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return;
            }

            int? processId = _runner.ProcessId;
            long processGeneration = _runner.ProcessGeneration;
            if (processId is null || !State.IsActive())
            {
                _cpuHistory.Clear();
                CpuPercent = 0d;
                CpuText = "0.0%";
                OnPropertyChanged(nameof(CpuPercent));
                OnPropertyChanged(nameof(CpuText));
                SetMemoryText("0 MB", 0d);
                return;
            }

            try
            {
                var sample = await Task.Run(() =>
                {
                    _runner.RefreshOwnershipSnapshot();
                    return ProcessResourceInspector.Sample(processId.Value, _runner.GetManagedProcessIds(), treeSnapshot);
                }, cancellationToken);

                if (_disposed || cancellationToken.IsCancellationRequested
                    || processId != _runner.ProcessId || processGeneration != _runner.ProcessGeneration || !State.IsActive())
                {
                    return;
                }

                if (sample.ReadableProcessCount > 0)
                {
                    DateTimeOffset now = DateTimeOffset.UtcNow;
                    double? cpuPercent = null;
                    if (_lastResourceSample is { } previous
                        && _lastResourceSampleAtUtc is { } previousAt
                        && previous.RootProcessId == sample.RootProcessId
                        && _lastResourceGeneration == processGeneration)
                    {
                        double elapsedMilliseconds = (now - previousAt).TotalMilliseconds;
                        double cpuMilliseconds = (sample.TotalProcessorTime - previous.TotalProcessorTime).TotalMilliseconds;
                        if (elapsedMilliseconds > 0 && cpuMilliseconds >= 0)
                        {
                            cpuPercent = Math.Clamp(
                                cpuMilliseconds / (elapsedMilliseconds * Environment.ProcessorCount) * 100d,
                                0d,
                                100d);
                        }
                    }
                    else if (_runner.StartedAtUtc is { } startedAt && now > startedAt && _lastResourceGeneration != processGeneration)
                    {
                        // First sample for the newly started process: capture startup CPU activity
                        double elapsedMilliseconds = (now - startedAt).TotalMilliseconds;
                        double cpuMilliseconds = sample.TotalProcessorTime.TotalMilliseconds;
                        if (elapsedMilliseconds > 50 && cpuMilliseconds >= 0)
                        {
                            cpuPercent = Math.Clamp(
                                cpuMilliseconds / (elapsedMilliseconds * Environment.ProcessorCount) * 100d,
                                0d,
                                100d);
                        }
                    }

                    _lastResourceSample = sample;
                    _lastResourceSampleAtUtc = now;
                    _lastResourceGeneration = processGeneration;

                    RecordCpuSample(cpuPercent ?? 0);
                    double memMb = sample.WorkingSetBytes / 1024d / 1024d;
                    long totalRamBytes = Math.Max(1L, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
                    double memPercent = Math.Clamp(
                        Math.Max(sample.WorkingSetBytes * 100d / totalRamBytes, memMb > 0 ? Math.Min(100d, memMb / 2048d * 100d) : 0d),
                        0d,
                        100d);
                    SetMemoryText($"{memMb:F0} MB", memPercent);
                }
            }
            catch
            {
                if (!_disposed && !cancellationToken.IsCancellationRequested
                    && processId == _runner.ProcessId && processGeneration == _runner.ProcessGeneration && State.IsActive())
                {
                    RecordCpuSample(null);
                    SetMemoryText("—", 0d);
                }
            }
        }

        public void RaiseAll()
        {
            if (_disposed)
            {
                return;
            }

            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(StateLabel));
            OnPropertyChanged(nameof(StateBrush));
            OnPropertyChanged(nameof(PortText));
            OnPropertyChanged(nameof(UptimeText));
            OnPropertyChanged(nameof(PidText));
            OnPropertyChanged(nameof(PidTooltip));
            OnPropertyChanged(nameof(IsRunning));
            OnPropertyChanged(nameof(IsEditable));
            OnPropertyChanged(nameof(LockVisibility));
            OnPropertyChanged(nameof(IsOn));
            OnPropertyChanged(nameof(CanToggle));
            OnPropertyChanged(nameof(CanRestart));
            OnPropertyChanged(nameof(CanForceKill));
            OnPropertyChanged(nameof(OpenUrlVisibility));
            OnPropertyChanged(nameof(OpenUrl));
            OnPropertyChanged(nameof(ResolvedCommandText));
            OnPropertyChanged(nameof(UptimeBrush));
            OnPropertyChanged(nameof(StatusVisibility));
            OnPropertyChanged(nameof(PortHintText));
            OnPropertyChanged(nameof(LockTooltip));
            OnPropertyChanged(nameof(IsAdopted));
            OnPropertyChanged(nameof(AdoptedVisibility));

            if (State.IsActive())
            {
                if (RecentBars.Count == 0 && _runner.StartedAtUtc is DateTimeOffset startTime)
                {
                    var uptimeSeconds = Math.Max(1, (int)(DateTimeOffset.UtcNow - startTime).TotalSeconds);
                    int initialCount = Math.Min(uptimeSeconds, _recentBarCapacity);
                    for (int k = 0; k < initialCount; k++)
                    {
                        RecentBars.Add(StatusBarViewModel.FromServiceState(State, _runner.HealthProbePassed, LocalserverViewModel.GetStateLabel(State, _runner.HealthProbePassed)));
                    }
                }
                else
                {
                    RecentBars.Add(StatusBarViewModel.FromServiceState(State, _runner.HealthProbePassed, LocalserverViewModel.GetStateLabel(State, _runner.HealthProbePassed)));
                    while (RecentBars.Count > _recentBarCapacity)
                    {
                        RecentBars.RemoveAt(0);
                    }
                }
            }
            else if (State == ServiceState.Stopped)
            {
                if (RecentBars.Count > 0)
                {
                    RecentBars.Clear();
                }
            }

            foreach (var param in Parameters)
            {
                param.IsLocked = !IsEditable;
            }
        }

        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _runner.StateChanged -= OnRunnerStateChanged;
            _runner.Dispose();
        }
    }

    public sealed class LogLineViewModel
    {
        private static readonly string[] ErrorMarkers =
            ["error", "err:", "fatal", "exception", "traceback", "failed", "panic"];

        private static readonly string[] WarningMarkers = ["warn", "deprecated"];

        public LogLineViewModel(LogLine line)
        {
            ArgumentNullException.ThrowIfNull(line);

            Sequence = line.Sequence;
            Text = line.Text;
            Timestamp = line.TimestampUtc.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
            StreamLabel = line.Stream switch
            {
                LogStream.StdOut => "out",
                LogStream.StdErr => "err",
                _ => "hub",
            };

            Brush = ResolveBrush(line);
            FontWeight = line.Stream == LogStream.Hub ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        }

        public long Sequence { get; }
        public string Timestamp { get; }
        public string StreamLabel { get; }
        public string Text { get; }
        public Brush Brush { get; }
        public global::Windows.UI.Text.FontWeight FontWeight { get; }

        private static Brush ResolveBrush(LogLine line)
        {
            string key = line.Stream switch
            {
                LogStream.StdErr => "SystemFillColorCriticalBrush",
                LogStream.Hub => "TextFillColorSecondaryBrush",
                _ => ClassifyText(line.Text),
            };

            return (Brush)Application.Current.Resources[key];
        }

        private static string ClassifyText(string text)
        {
            foreach (string marker in ErrorMarkers)
            {
                if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return "SystemFillColorCriticalBrush";
                }
            }

            foreach (string marker in WarningMarkers)
            {
                if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return "SystemFillColorCautionBrush";
                }
            }

            return "TextFillColorPrimaryBrush";
        }
    }

    public sealed partial class LocalserverViewModel : PageViewModelBase, IDisposable, ILiveLocalizable
    {
        protected override string ModuleName => LocalserverSettings.ModuleName;

        public DispatcherQueue Dispatcher { get; }

        // The environment check spawns probe processes and enumerates the port table, so
        // the per-tick card refresh only re-runs it after a selection/state change or
        // once this much time has passed.
        private static readonly TimeSpan EnvironmentCheckMinimumInterval = TimeSpan.FromSeconds(30);
        private readonly ISettingsRepository<GeneralSettings> _generalSettingsRepository;
        private readonly ISettingsRepository<LocalserverSettings> _moduleSettingsRepository;
        private readonly Func<string, int> _sendConfigMsg;

        private GeneralSettings _generalSettingsConfig;
        private LocalserverSettings _moduleSettings;
        private GpoRuleConfigured _enabledGpoRuleConfiguration;
        private bool _enabledStateIsGPOConfigured;
        private bool _isEnabled;
        private HubSettings _hubSettings = new();
        private ServiceCatalog? _loadedCatalog;
        private bool _canCreateInitialExample;
        private bool _isCatalogBusy;
        private bool _isErrorOpen;
        private bool _isPageActive;
        private bool _isInitialized;
        private bool _enabledLifecycleApplied;
        private bool _disposed;
        private int _telemetryRefreshInFlight;
        private int _environmentCheckInFlight;
        private CancellationTokenSource? _environmentCheckCancellation;
        private LineRowViewModel? _environmentCheckLine;
        private long _environmentCheckGeneration;
        private ServiceState _environmentCheckState;
        private bool? _environmentCheckHealthProbePassed;
        private DateTimeOffset _environmentCheckAtUtc;
        private double _chartWidth = 300;
        private double _chartHeight = 44;

        internal static string FormatMessage(string resourceKey, string fallback, params object?[] args)
        {
            return args.Length == 0
                ? resourceKey.GetLocalizedOrFallback(fallback)
                : resourceKey.FormatLocalized(fallback, args);
        }

        internal static string GetStateLabel(ServiceState state, bool? healthProbePassed = null)
        {
            string suffix = state == ServiceState.Running && healthProbePassed == false
                ? "Unhealthy"
                : Enum.IsDefined(state) ? state.ToString() : "Unknown";
            return $"Localserver_State{suffix}".GetLocalized();
        }

        public string ErrorMessage { get; private set; } = string.Empty;
        public InfoBarSeverity MessageSeverity { get; private set; } = InfoBarSeverity.Error;

        public bool IsErrorOpen
        {
            get => _isErrorOpen;
            set
            {
                if (_isErrorOpen != value)
                {
                    _isErrorOpen = value;
                    OnPropertyChanged(nameof(IsErrorOpen));
                }
            }
        }

        private void ShowError(string resourceKey, params object?[] args)
        {
            if (_disposed)
            {
                return;
            }

            ErrorMessage = FormatMessage(resourceKey, "The operation failed.", args);
            MessageSeverity = InfoBarSeverity.Error;
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(MessageSeverity));
            IsErrorOpen = true;
        }

        private void ShowSuccess(string resourceKey, params object?[] args)
        {
            if (_disposed)
            {
                return;
            }

            ErrorMessage = FormatMessage(resourceKey, "Service configuration saved successfully.", args);
            MessageSeverity = InfoBarSeverity.Success;
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(MessageSeverity));
            IsErrorOpen = true;
        }

        public void ReportError(string resourceKey) => ShowError(resourceKey);

        public bool IsCatalogBusy
        {
            get => _isCatalogBusy;
            private set
            {
                if (_isCatalogBusy == value)
                {
                    return;
                }

                _isCatalogBusy = value;
                if (value)
                {
                    _catalogIdle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }
                else
                {
                    _catalogIdle.TrySetResult();
                }

                NotifyCatalogState();
                foreach (var row in Lines)
                {
                    row.RaiseAll();
                }
            }
        }

        public bool CanReloadCatalog => !_disposed && !IsCatalogBusy && !Lines.Any(row => row.State.IsActive() || row.State.IsTransitional());
        public bool HasActiveServices => Lines.Any(row => row.Runner.ProcessId.HasValue || row.State.IsActive() || row.State.IsTransitional());
        public Visibility EmptyLinesVisibility => Lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public bool CanAddLine => !_disposed && _loadedCatalog is not null && IsEnabled && !IsCatalogBusy;
        public bool CanStartAll => IsEnabled && !IsCatalogBusy && Lines.Any(l => l.State.CanStart());
        public bool CanStopAll => IsEnabled && !IsCatalogBusy && Lines.Any(l => l.State.CanStop());
        public bool CanRefreshTelemetry => IsEnabled && !IsCatalogBusy;

        internal void NotifyCatalogState()
        {
            OnPropertyChanged(nameof(IsCatalogBusy));
            OnPropertyChanged(nameof(CanReloadCatalog));
            OnPropertyChanged(nameof(EmptyLinesVisibility));
            OnPropertyChanged(nameof(CanAddLine));
            OnPropertyChanged(nameof(CanStartAll));
            OnPropertyChanged(nameof(CanStopAll));
            OnPropertyChanged(nameof(CanRefreshTelemetry));
            UpdateSessionMetrics();
        }

        private void InitializeEnabledValue()
        {
            _enabledGpoRuleConfiguration = GpoRuleConfigured.Unavailable;
            _enabledStateIsGPOConfigured = false;
            _isEnabled = _generalSettingsConfig.Enabled.Localserver;
        }

        public void RefreshEnabledState()
        {
            bool previousEnabled = _isEnabled;
            _generalSettingsConfig = _generalSettingsRepository.SettingsConfig;
            InitializeEnabledValue();
            if (_enabledLifecycleApplied && previousEnabled == _isEnabled)
            {
                return;
            }

            ApplyEnabledLifecycle();
            OnPropertyChanged(nameof(IsEnabled));
            OnPropertyChanged(nameof(CanAddLine));
            OnPropertyChanged(nameof(CanStartAll));
            OnPropertyChanged(nameof(CanStopAll));
            OnPropertyChanged(nameof(CanRefreshTelemetry));
            foreach (var row in Lines)
            {
                row.RaiseAll();
            }
        }

        private void ApplyEnabledLifecycle()
        {
            _enabledLifecycleApplied = true;
            if (!_isEnabled)
            {
                _telemetryTimer.Stop();
                CancelLogPresentation();
                CancelEnvironmentCheck();

                _ = StopAllLinesAsync();

                EnvHealthText = "Localserver_HealthDisabled".GetLocalized();
                _envHealthBrushKey = "ControlStrongStrokeColorDefaultBrush";
                EnvHealthBrush = ThemeBrushHelper.GetBrush(_envHealthBrushKey, ThemeBrushHelper.StrokeDefaultBrush);
                EnvSummaryText = "Localserver_ServiceDisabled".GetLocalized();
                _envSummaryBrushKey = "TextFillColorDisabledBrush";
                EnvSummaryBrush = ThemeBrushHelper.GetBrush(_envSummaryBrushKey, ThemeBrushHelper.SecondaryTextBrush);
                EnvironmentCheckChips.Clear();
                ShellNavigationBadges.Current.RunningLocalserverCount = 0;

                OnPropertyChanged(nameof(EnvHealthText));
                OnPropertyChanged(nameof(EnvHealthBrush));
                OnPropertyChanged(nameof(EnvSummaryText));
                OnPropertyChanged(nameof(EnvSummaryBrush));
                OnPropertyChanged(nameof(HealthRingBrush));
                OnPropertyChanged(nameof(HealthStateText));
                OnPropertyChanged(nameof(HealthStatusIconVisibility));
                OnPropertyChanged(nameof(SessionRunningBrush));
                OnPropertyChanged(nameof(SessionFaultedBrush));
            }
            else
            {
                if (_isPageActive && _isInitialized)
                {
                    _telemetryTimer.Start();
                    _ = RefreshTelemetryAsync();
                    RefreshEnvironmentCard();
                    UpdateSessionMetrics();
                }
            }
        }

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_enabledStateIsGPOConfigured)
                {
                    return;
                }

                if (value != _isEnabled)
                {
                    _isEnabled = value;
                    _generalSettingsConfig = _generalSettingsRepository.SettingsConfig;
                    _generalSettingsConfig.Enabled.Localserver = value;
                    OutGoingGeneralSettings snd = new OutGoingGeneralSettings(_generalSettingsConfig);
                    _sendConfigMsg(snd.ToString());
                    OnPropertyChanged(nameof(IsEnabled));
                    OnPropertyChanged(nameof(CanAddLine));
                    OnPropertyChanged(nameof(CanStartAll));
                    OnPropertyChanged(nameof(CanStopAll));
                    OnPropertyChanged(nameof(CanRefreshTelemetry));

                    ApplyEnabledLifecycle();

                    foreach (var row in Lines)
                    {
                        row.RaiseAll();
                    }
                }
            }
        }

        public bool IsEnabledGpoConfigured => _enabledStateIsGPOConfigured;
        public GpoRuleConfigured EnabledGPOConfiguration => _enabledGpoRuleConfiguration;

        private readonly ServiceCatalogStore _catalogStore;
        private readonly HubSettingsStore _hubSettingsStore;
        private readonly Task _initializationTask;
        private readonly SecretStore _secretStore;
        private readonly DispatcherTimer _telemetryTimer = new();
        private readonly LocalserverLogSink _logSink;
        private Task _catalogRecoveryTask = Task.CompletedTask;
        private CancellationTokenSource? _autoSaveCts;
        private bool _savePending;
        private TaskCompletionSource _catalogIdle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _lastSaveSucceeded = true;
        private bool _hasUnsavedChanges;

        public async Task<bool> FlushPendingSaveAsync()
        {
            _autoSaveCts?.Cancel();
            while (IsCatalogBusy)
            {
                await _catalogIdle.Task;
            }

            if (_disposed || _loadedCatalog is null || !_hasUnsavedChanges)
            {
                return true;
            }

            await SaveLinesAsync(markDirty: false);
            while (IsCatalogBusy)
            {
                await _catalogIdle.Task;
            }

            return _lastSaveSucceeded;
        }

        public void ScheduleAutoSave(int delayMs = 600)
        {
            if (_disposed)
            {
                return;
            }

            _hasUnsavedChanges = true;
            _autoSaveCts?.Cancel();
            _autoSaveCts?.Dispose();
            _autoSaveCts = new CancellationTokenSource();
            var token = _autoSaveCts.Token;

            Dispatcher.TryEnqueue(async () =>
            {
                try
                {
                    await Task.Delay(delayMs, token);
                    if (!token.IsCancellationRequested && !_disposed)
                    {
                        await SaveLinesAsync();
                    }
                }
                catch (OperationCanceledException)
                {
                }
            });
        }

        public ObservableCollection<LineRowViewModel> Lines { get; } = new();
        public ObservableCollection<EnvironmentCheckChipModel> EnvironmentCheckChips { get; } = new();

        private LineRowViewModel? _selectedLine;
        public LineRowViewModel? SelectedLine
        {
            get => _selectedLine;
            set
            {
                if (_selectedLine != value)
                {
                    CancelEnvironmentCheck();
                    _selectedLine = value;
                    OnPropertyChanged(nameof(SelectedLine));
                    EnvironmentCheckChips.Clear();
                    EnvSummaryText = value == null
                        ? "Localserver_NoLineSelected".GetLocalized()
                        : "Localserver_EnvironmentChecking".GetLocalized();
                    OnPropertyChanged(nameof(EnvSummaryText));
                    RefreshEnvironmentCard();
                    if (_isLogPanelOpen)
                    {
                        ReplayLogsForSelectedLine();
                    }
                    else
                    {
                        UpdateLogSubtitle();
                        OnPropertyChanged(nameof(LogActionsVisibility));
                    }
                }
            }
        }

        private DateTimeOffset? _sessionStartTimeUtc;
        private bool _isLogPanelOpen;
        private bool _isLogFollowEnabled = true;
        private long _lastRenderedLogSequence;
        private const int MaximumRenderedLines = 2000;
        private const int LogBatchSize = 64;
        private IReadOnlyList<LogLine>? _pendingLogLines;
        private int _pendingLogIndex;
        private long _logPresentationGeneration;
        private bool _logRefreshQueued;

        public ObservableCollection<LogLineViewModel> LogLines { get; } = new();

        public bool IsLogPanelOpen
        {
            get => _isLogPanelOpen;
            set
            {
                if (_isLogPanelOpen != value)
                {
                    _isLogPanelOpen = value;
                    OnPropertyChanged(nameof(IsLogPanelOpen));
                    OnPropertyChanged(nameof(LogPanelVisibility));
                    OnPropertyChanged(nameof(LogToggleGlyph));
                    if (value)
                    {
                        ReplayLogsForSelectedLine();
                    }
                }
            }
        }

        public Visibility LogPanelVisibility => _isLogPanelOpen ? Visibility.Visible : Visibility.Collapsed;
        public string LogToggleGlyph => _isLogPanelOpen ? "" : "";

        public bool IsLogFollowEnabled
        {
            get => _isLogFollowEnabled;
            set
            {
                if (_isLogFollowEnabled != value)
                {
                    _isLogFollowEnabled = value;
                    OnPropertyChanged(nameof(IsLogFollowEnabled));
                }
            }
        }

        public string LogSubtitleText { get; private set; } = "Localserver_NoLineSelected".GetLocalized();
        public Visibility LogEmptyVisibility => (_isLogPanelOpen && LogLines.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        public Visibility LogActionsVisibility => SelectedLine != null ? Visibility.Visible : Visibility.Collapsed;

        public event Action? LogScrollRequested;

        public void ToggleLogPanel()
        {
            IsLogPanelOpen = !IsLogPanelOpen;
        }

        public void ClearLogs()
        {
            CancelLogPresentation();
            SelectedLine?.Runner.Log.Clear();
            LogLines.Clear();
            UpdateLogSubtitle();
            OnPropertyChanged(nameof(LogEmptyVisibility));
        }

        public void OpenSelectedLineLogFolder()
        {
            if (SelectedLine is null)
            {
                return;
            }

            string dir = Logger.CurrentVersionLogDirectoryPath;
            try
            {
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Could not open log folder: {ex.GetType().Name}");
            }
        }

        public void ReplayLogsForSelectedLine()
        {
            CancelLogPresentation();
            LogLines.Clear();
            _lastRenderedLogSequence = 0;
            RefreshLogPanel();

            UpdateLogSubtitle();
            OnPropertyChanged(nameof(LogEmptyVisibility));
            OnPropertyChanged(nameof(LogActionsVisibility));
            LogScrollRequested?.Invoke();
        }

        private void RefreshLogPanel()
        {
            if (_disposed || !_isPageActive || !_isLogPanelOpen || SelectedLine == null || _logRefreshQueued)
            {
                return;
            }

            long generation = _logPresentationGeneration;
            var selectedLine = SelectedLine;
            _logRefreshQueued = true;
            if (!Dispatcher.TryEnqueue(DispatcherQueuePriority.Low, ApplyBatch))
            {
                _logRefreshQueued = false;
            }

            void ApplyBatch()
            {
                if (generation != _logPresentationGeneration)
                {
                    return;
                }

                if (_disposed || !_isPageActive || !_isLogPanelOpen || SelectedLine != selectedLine)
                {
                    CancelLogPresentation();
                    return;
                }

                _pendingLogLines ??= selectedLine.Runner.Log.SnapshotTail(_lastRenderedLogSequence, MaximumRenderedLines);
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                int count = 0;
                while (_pendingLogIndex < _pendingLogLines.Count && count++ < LogBatchSize)
                {
                    if (LogLines.Count >= MaximumRenderedLines)
                    {
                        LogLines.RemoveAt(0);
                    }

                    var line = _pendingLogLines[_pendingLogIndex++];
                    LogLines.Add(new LogLineViewModel(line));
                    _lastRenderedLogSequence = line.Sequence;
                    if (System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 2)
                    {
                        break;
                    }
                }

                UpdateLogSubtitle();
                OnPropertyChanged(nameof(LogEmptyVisibility));
                if (IsLogFollowEnabled && count > 0)
                {
                    LogScrollRequested?.Invoke();
                }

                if (_pendingLogIndex < _pendingLogLines.Count && Dispatcher.TryEnqueue(DispatcherQueuePriority.Low, ApplyBatch))
                {
                    return;
                }

                CancelLogPresentation();
            }
        }

        private void CancelLogPresentation()
        {
            _logPresentationGeneration++;
            _logRefreshQueued = false;
            _pendingLogLines = null;
            _pendingLogIndex = 0;
        }

        private void UpdateLogSubtitle()
        {
            if (SelectedLine is null)
            {
                LogSubtitleText = "Localserver_NoLineSelected".GetLocalized();
            }
            else
            {
                LogSubtitleText = FormatMessage(
                    "Localserver_LogSubtitleFormat",
                    "{0} · {1} lines shown",
                    SelectedLine.Name,
                    LogLines.Count);
            }

            OnPropertyChanged(nameof(LogSubtitleText));
        }

        public string SessionUptimeText { get; private set; } = "—";
        public string SessionRegisteredText => Lines.Count.ToString(CultureInfo.InvariantCulture);
        public string SessionRunningText => Lines.Count(l => l.State.IsActive()).ToString(CultureInfo.InvariantCulture);
        public Brush SessionRunningBrush => ThemeBrushHelper.GetBrush(
            (_isEnabled && Lines.Any(l => l.State.IsActive())) ? "SystemFillColorSuccessBrush" : "TextFillColorPrimaryBrush",
            ThemeBrushHelper.SecondaryTextBrush);
        public string SessionFaultedText => Lines.Count(l => l.State.IsFaulted()).ToString(CultureInfo.InvariantCulture);
        public Brush SessionFaultedBrush => ThemeBrushHelper.GetBrush(
            (_isEnabled && Lines.Any(l => l.State.IsFaulted())) ? "SystemFillColorCriticalBrush" : "TextFillColorPrimaryBrush",
            ThemeBrushHelper.SecondaryTextBrush);

        public Brush HealthRingBrush => EnvHealthBrush;
        public string HealthStateText => EnvHealthText;
        public Visibility HealthStatusIconVisibility => (_isEnabled && SelectedLine?.State == ServiceState.Running && SelectedLine?.Runner.HealthProbePassed == true)
            ? Visibility.Visible
            : Visibility.Collapsed;

        private string _envHealthBrushKey = "ControlStrongStrokeColorDefaultBrush";
        private string _envSummaryBrushKey = "SystemFillColorSuccessBrush";

        public void RefreshLocalization()
        {
            foreach (var row in Lines)
            {
                row.RefreshLocalization();
            }

            foreach (var chip in EnvironmentCheckChips)
            {
                chip.RefreshLocalization();
            }

            EnvHealthText = EnvHealthText.Relocalize();
            EnvRuntimesText = EnvRuntimesText.Relocalize();
            EnvSummaryText = EnvSummaryText.Relocalize();
            ErrorMessage = ErrorMessage.Relocalize();
            StatusChartRangeText = StatusChartRangeText.Relocalize();
            UpdateLogSubtitle();
            OnPropertyChanged(nameof(EnvHealthText));
            OnPropertyChanged(nameof(HealthStateText));
            OnPropertyChanged(nameof(EnvRuntimesText));
            OnPropertyChanged(nameof(EnvSummaryText));
            OnPropertyChanged(nameof(EnvStateText));
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(StatusChartRangeText));
        }

        public void RefreshThemeBrushes(ElementTheme theme)
        {
            EnvHealthBrush = SelectedLine != null && _isEnabled
                ? SelectedLine.State.ToSeverity(SelectedLine.Runner.HealthProbePassed) switch
                {
                    ServiceSeverity.Success => ThemeBrushHelper.GetBrush("SystemFillColorSuccessBrush", ThemeBrushHelper.SuccessBrush, theme),
                    ServiceSeverity.Caution => ThemeBrushHelper.GetBrush("SystemFillColorCautionBrush", ThemeBrushHelper.CautionBrush, theme),
                    ServiceSeverity.Critical => ThemeBrushHelper.GetBrush("SystemFillColorCriticalBrush", ThemeBrushHelper.CriticalBrush, theme),
                    _ => ThemeBrushHelper.GetBrush("ControlStrongStrokeColorDefaultBrush", ThemeBrushHelper.StrokeDefaultBrush, theme),
                }
                : ThemeBrushHelper.GetBrush(_envHealthBrushKey, ThemeBrushHelper.StrokeDefaultBrush, theme);
            EnvSummaryBrush = ThemeBrushHelper.GetBrush(_envSummaryBrushKey, ThemeBrushHelper.SecondaryTextBrush, theme);

            if (EnvironmentCheckChips.Count > 0)
            {
                var items = EnvironmentCheckChips.Select(c => c.Item).ToList();
                EnvironmentCheckChips.Clear();
                foreach (var item in items)
                {
                    string brushKey = item.Status switch
                    {
                        EnvironmentCheckStatus.Success => "SystemFillColorSuccessBrush",
                        EnvironmentCheckStatus.Warning => "SystemFillColorCautionBrush",
                        EnvironmentCheckStatus.Error => "SystemFillColorCriticalBrush",
                        _ => "ControlStrongStrokeColorDefaultBrush",
                    };
                    EnvironmentCheckChips.Add(new EnvironmentCheckChipModel(item, ThemeBrushHelper.GetBrush(brushKey, ThemeBrushHelper.StrokeDefaultBrush, theme), theme));
                }
            }

            foreach (var row in Lines)
            {
                row.RefreshThemeBrushes();
            }

            OnPropertyChanged(nameof(EnvHealthBrush));
            OnPropertyChanged(nameof(HealthRingBrush));
            OnPropertyChanged(nameof(EnvStateBrush));
            OnPropertyChanged(nameof(EnvSummaryBrush));
            OnPropertyChanged(nameof(SessionRunningBrush));
            OnPropertyChanged(nameof(SessionFaultedBrush));
        }

        public void UpdateSessionMetrics()
        {
            int runningCount = Lines.Count(l => l.State.IsActive());
            ShellNavigationBadges.Current.RunningLocalserverCount = _isEnabled ? runningCount : 0;

            if (runningCount > 0)
            {
                _sessionStartTimeUtc ??= DateTimeOffset.UtcNow;
                TimeSpan elapsed = DateTimeOffset.UtcNow - _sessionStartTimeUtc.Value;
                SessionUptimeText = elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
            }
            else
            {
                SessionUptimeText = "—";
            }

            OnPropertyChanged(nameof(SessionUptimeText));
            OnPropertyChanged(nameof(SessionRegisteredText));
            OnPropertyChanged(nameof(SessionRunningText));
            OnPropertyChanged(nameof(SessionRunningBrush));
            OnPropertyChanged(nameof(SessionFaultedText));
            OnPropertyChanged(nameof(SessionFaultedBrush));
            OnPropertyChanged(nameof(HealthRingBrush));
            OnPropertyChanged(nameof(HealthStateText));
            OnPropertyChanged(nameof(HealthStatusIconVisibility));
        }

        // Zone 1: Environment card bindings
        public string EnvHealthText { get; private set; } = "Localserver_HealthIdle".GetLocalized();
        public Brush EnvHealthBrush { get; private set; } = (Brush)Application.Current.Resources["ControlStrongStrokeColorDefaultBrush"];
        public string EnvPortText => SelectedLine?.PortText ?? "—";
        public string EnvPidText => SelectedLine?.PidText ?? "—";
        public string EnvPidTooltip => SelectedLine?.PidTooltip ?? string.Empty;
        public string EnvStateText => SelectedLine?.StateLabel ?? "—";
        public Brush EnvStateBrush => SelectedLine?.StateBrush ?? ThemeBrushHelper.SecondaryTextBrush;
        public string EnvRuntimesText { get; private set; } = "—";
        public string EnvSummaryText { get; private set; } = "Localserver_NoLineSelected".GetLocalized();
        public Brush EnvSummaryBrush { get; private set; } = (Brush)Application.Current.Resources["SystemFillColorSuccessBrush"];
        public string EnvCommandText => SelectedLine?.ResolvedCommandText ?? "—";
        public string EnvCwdText => SelectedLine?.Cwd ?? "—";
        public string EnvCpuText => (!_isEnabled || SelectedLine == null) ? "—" : SelectedLine.CpuText;
        public double EnvCpuPercent => (!_isEnabled || SelectedLine == null) ? 0d : SelectedLine.CpuPercent;
        public string EnvMemoryText => (!_isEnabled || SelectedLine == null) ? "—" : SelectedLine.MemoryText;
        public double EnvMemoryPercent => (!_isEnabled || SelectedLine == null) ? 0d : SelectedLine.MemoryPercent;
        public string EnvUptimeText => (!_isEnabled || SelectedLine == null) ? "—" : SelectedLine.UptimeText;

        // Canvas CPU trend curve geometry
        public Geometry? StatusCurveGeometry { get; private set; }
        public Geometry? StatusCurveFillGeometry { get; private set; }
        public string StatusChartRangeText { get; private set; } = "Localserver_ChartRange".GetLocalized();
        public Visibility StatusChartEmptyVisibility =>
            SelectedLine == null || SelectedLine.CpuHistory.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public event Action? ChartRedrawRequested;

        public LocalserverViewModel(
            ISettingsRepository<GeneralSettings> settingsRepository,
            ISettingsRepository<LocalserverSettings> moduleSettingsRepository,
            Func<string, int>? ipcMsgCallback = null)
        {
            ArgumentNullException.ThrowIfNull(settingsRepository);
            ArgumentNullException.ThrowIfNull(moduleSettingsRepository);

            Dispatcher = DispatcherQueue.GetForCurrentThread();
            _generalSettingsRepository = settingsRepository;
            _moduleSettingsRepository = moduleSettingsRepository;
            _generalSettingsConfig = settingsRepository.SettingsConfig;
            _moduleSettings = moduleSettingsRepository.SettingsConfig;
            _sendConfigMsg = ipcMsgCallback ?? (_ => 0);

            InitializeEnabledValue();

            string dataDir = LocalserverPathHelper.RootDataDirectory;
            _canCreateInitialExample = !Directory.Exists(dataDir);
            LocalserverPathHelper.EnsureDirectoriesExist();
            _catalogStore = new ServiceCatalogStore(dataDir);
            _hubSettingsStore = new HubSettingsStore(dataDir);
            _secretStore = new SecretStore(dataDir);
            _logSink = new LocalserverLogSink();

            _telemetryTimer.Interval = TimeSpan.FromSeconds(1);
            _telemetryTimer.Tick += OnTelemetryTimerTick;
            Lines.CollectionChanged += (_, _) => NotifyCatalogState();

            _initializationTask = InitializeAsync();
        }

        public void SetPageActive(bool active)
        {
            if (_disposed || _isPageActive == active)
            {
                return;
            }

            _isPageActive = active;
            ApplyPageActivity();
        }

        private void ApplyPageActivity()
        {
            if (_isPageActive && _isInitialized && _isEnabled)
            {
                // A cached page already owns its rows and last completed checks. Publish
                // current runtime state without waiting for the next process sample.
                UpdateSessionMetrics();
                RefreshEnvironmentCard();
                RefreshLogPanel();
                _telemetryTimer.Start();
                _ = RefreshTelemetryAsync();
            }
            else
            {
                _telemetryTimer.Stop();
                CancelLogPresentation();
                CancelEnvironmentCheck(invalidateCompletedResult: false);
            }
        }

        private async Task InitializeAsync()
        {
            try
            {
                await Task.Run(_secretStore.Load);
                _hubSettings = await _hubSettingsStore.LoadAsync();
                if (_disposed)
                {
                    return;
                }

                await LoadLinesAsync();
                _isInitialized = _loadedCatalog is not null;
                ApplyPageActivity();
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Initialization error: {ex.GetType().Name}");
                ShowError("Localserver_InitializationFailed");
            }
            finally
            {
                if (!_disposed)
                {
                    NotifyCatalogState();
                }
            }
        }

        public async Task RefreshAsync()
        {
            await _initializationTask;
            if (_disposed)
            {
                return;
            }

            if (_loadedCatalog is null)
            {
                // The existing Refresh action also retries a failed first load.
                // Repeated clicks share one retry; editing stays gated until it succeeds.
                if (_catalogRecoveryTask.IsCompleted)
                {
                    _catalogRecoveryTask = InitializeAsync();
                }

                await _catalogRecoveryTask;
                return;
            }

            await RefreshTelemetryAsync();
        }

        public async Task LoadLinesAsync()
        {
            if (!CanReloadCatalog)
            {
                return;
            }

            IsCatalogBusy = true;
            string? selectedId = SelectedLine?.Id;
            try
            {
                var catalog = await _catalogStore.LoadAndMigrateSecretsAsync(_secretStore);
                if (_disposed)
                {
                    return;
                }

                var definitions = catalog.Services;

                // Preserve an existing empty catalog. The sample is only for a newly created data directory.
                if (_canCreateInitialExample && definitions.Count == 0 && !File.Exists(_catalogStore.CatalogPath))
                {
                    definitions = [
                        new ServiceDefinition
                        {
                            Id = "loopback-ping",
                            Name = "Loopback Ping",
                            Description = "Smoke test service. Long-running, prints continuously. Verifies start, stop, log streaming.",
                            Cwd = @"C:\Windows\System32",
                            Executable = @"C:\Windows\System32\cmd.exe",
                            BaseArgs = ["/d", "/s", "/c", "ping", "-t", "127.0.0.1"],
                            Tags = ["tool"],
                            Io = ServiceIoMode.Pipe,
                            Encoding = "auto",
                            Health = new HealthCheck { Kind = HealthCheckKind.None },
                            Restart = new RestartSettings { Policy = RestartPolicy.Never },
                            StopTimeoutSec = 5,
                            IsEnabled = true,
                        }
                    ];
                    catalog = await _catalogStore.UpdateAsync(current => current with { Services = definitions }, expectedCatalog: catalog);
                    definitions = catalog.Services;
                }

                _canCreateInitialExample = false;

                if (_disposed)
                {
                    return;
                }

                foreach (var oldRow in Lines)
                {
                    oldRow.Runner.LogAppended -= OnRunnerLogAppended;
                    oldRow.Dispose();
                }

                SelectedLine = null;
                Lines.Clear();
                foreach (var def in definitions)
                {
                    var runner = new ServiceRunner(def, _hubSettings.LogRingBufferLines, FormatMessage);
                    runner.SetSecretStore(_secretStore);

                    var row = new LineRowViewModel(runner, this, _secretStore);
                    runner.LogAppended += OnRunnerLogAppended;
                    Lines.Add(row);
                }

                SelectedLine = Lines.FirstOrDefault(row => row.Id == selectedId) ?? Lines.FirstOrDefault();
                _loadedCatalog = catalog;
                _hasUnsavedChanges = false;
                _lastSaveSucceeded = true;
                if (_catalogStore.RecoverySource is { } backup)
                {
                    ErrorMessage = FormatMessage(
                        "Localserver_CatalogRecovered",
                        "Loaded backup {0} because the service configuration was invalid. Review the services before saving.",
                        Path.GetFileName(backup));
                    MessageSeverity = InfoBarSeverity.Warning;
                    OnPropertyChanged(nameof(ErrorMessage));
                    OnPropertyChanged(nameof(MessageSeverity));
                    IsErrorOpen = true;
                }
                else
                {
                    IsErrorOpen = false;
                }

                // Recover already running jobs
                var rows = Lines.ToArray();
                await Task.Run(() =>
                {
                    var snapshot = new Lazy<ProcessTreeSnapshot>(ProcessTreeSnapshot.Capture);
                    foreach (var line in rows)
                    {
                        if (_disposed)
                        {
                            return;
                        }

                        try
                        {
                            line.Runner.TryRecover(snapshot);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError($"[LocalserverViewModel] Recovery failed: {ex.GetType().Name}");
                            Dispatcher.TryEnqueue(() => ShowError("Localserver_RecoveryFailed", line.Name));
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] LoadLinesAsync failed: {ex.GetType().Name}");
                ShowError("Localserver_LoadCatalogFailed");
            }
            finally
            {
                IsCatalogBusy = false;
                RefreshEnvironmentCard();
            }
        }

        public async Task SaveLinesAsync(bool markDirty = true, bool showSuccess = false)
        {
            if (_disposed)
            {
                return;
            }

            _hasUnsavedChanges |= markDirty;
            if (IsCatalogBusy)
            {
                _savePending = true;
                return;
            }

            if (_loadedCatalog == null)
            {
                ShowError("Localserver_CatalogNotLoaded");
                return;
            }

            IsCatalogBusy = true;
            try
            {
                var defs = Lines.Select(l => l.Definition).ToList();
                _loadedCatalog = await _catalogStore.UpdateAsync(
                    current => current with { Services = defs },
                    expectedCatalog: _loadedCatalog);
                Logger.LogInfo("[LocalserverViewModel] Saved lines catalog successfully.");
                _lastSaveSucceeded = true;
                _hasUnsavedChanges = false;
                if (showSuccess)
                {
                    ShowSuccess("Localserver_SaveCatalogSuccess");
                }
                else
                {
                    IsErrorOpen = false;
                }
            }
            catch (InvalidOperationException)
            {
                _lastSaveSucceeded = false;
                ShowError("Localserver_CatalogSaveConflict");
            }
            catch (Exception ex)
            {
                _lastSaveSucceeded = false;
                Logger.LogError($"[LocalserverViewModel] SaveLinesAsync failed: {ex.GetType().Name}");
                ShowError("Localserver_SaveCatalogFailed");
            }
            finally
            {
                IsCatalogBusy = false;
                if (_savePending)
                {
                    _savePending = false;
                    _ = SaveLinesAsync();
                }
            }
        }

        public async Task StartLineAsync(LineRowViewModel row)
        {
            if (_disposed || IsCatalogBusy || !row.State.CanStart())
            {
                return;
            }

            if (!IsEnabled)
            {
                IsEnabled = true;
            }

            SelectedLine = row;

            try
            {
                await row.Runner.StartAsync();
                if (row.State.IsFaulted())
                {
                    ShowError("Localserver_StartLineFailed", row.Name);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Failed to start {row.Name}: {ex.GetType().Name}");
                ShowError("Localserver_StartLineFailed", row.Name);
            }
        }

        public async Task StopLineAsync(LineRowViewModel row)
        {
            if (_disposed || IsCatalogBusy || !row.State.CanStop())
            {
                return;
            }

            try
            {
                await row.Runner.StopAsync();
                if (row.State == ServiceState.StopFailed)
                {
                    ShowError("Localserver_StopLineFailed", row.Name);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Failed to stop {row.Name}: {ex.GetType().Name}");
                ShowError("Localserver_StopLineFailed", row.Name);
            }
        }

        public async Task RestartLineAsync(LineRowViewModel row)
        {
            if (_disposed || !row.CanRestart)
            {
                return;
            }

            try
            {
                await row.Runner.RestartAsync();
                if (row.State.IsFaulted())
                {
                    ShowError("Localserver_RestartLineFailed", row.Name);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Failed to restart {row.Name}: {ex.GetType().Name}");
                ShowError("Localserver_RestartLineFailed", row.Name);
            }
        }

        public async Task ForceKillLineAsync(LineRowViewModel row)
        {
            if (_disposed || !row.CanForceKill)
            {
                return;
            }

            try
            {
                await row.Runner.ForceKillAsync();
                if (row.State == ServiceState.StopFailed)
                {
                    ShowError("Localserver_ForceKillFailed", row.Name);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Failed to force kill {row.Name}: {ex.GetType().Name}");
                ShowError("Localserver_ForceKillFailed", row.Name);
            }
        }

        public Task StartAllLinesAsync() => Task.WhenAll(Lines.Where(line => line.State.CanStart()).ToArray().Select(StartLineAsync));

        public Task StopAllLinesAsync() => Task.WhenAll(Lines.Where(line => line.State.CanStop()).ToArray().Select(StopLineAsync));

        public void AddNewLine()
        {
            if (!CanAddLine)
            {
                return;
            }

            string id = $"service-{Guid.NewGuid():N}";
            var newDef = new ServiceDefinition
            {
                Id = id,
                Name = "Localserver_NewLine".GetLocalized(),
                Cwd = ".",
                Executable = string.Empty,
                BaseArgs = [],
                Tags = ["custom"],
                DefaultPort = 8000,
                StopTimeoutSec = 5,
                IsEnabled = true,
            };

            var runner = new ServiceRunner(newDef, _hubSettings.LogRingBufferLines, FormatMessage);
            runner.SetSecretStore(_secretStore);

            var row = new LineRowViewModel(runner, this, _secretStore);
            row.IsConfigExpanded = true;
            runner.LogAppended += OnRunnerLogAppended;
            Lines.Add(row);
            SelectedLine = row;
            _ = SaveLinesAsync();
        }

        public async Task DeleteLineAsync(LineRowViewModel row)
        {
            if (_disposed || IsCatalogBusy || !row.IsEditable)
            {
                return;
            }

            row.Runner.LogAppended -= OnRunnerLogAppended;
            row.Dispose();
            Lines.Remove(row);

            if (SelectedLine == row)
            {
                SelectedLine = Lines.FirstOrDefault();
            }

            await SaveLinesAsync();
        }

        public void MoveLineUp(LineRowViewModel row)
        {
            if (_disposed || IsCatalogBusy)
            {
                return;
            }

            int index = Lines.IndexOf(row);
            if (index > 0)
            {
                Lines.Move(index, index - 1);
                _ = SaveLinesAsync();
            }
        }

        public void MoveLineDown(LineRowViewModel row)
        {
            if (_disposed || IsCatalogBusy)
            {
                return;
            }

            int index = Lines.IndexOf(row);
            if (index >= 0 && index < Lines.Count - 1)
            {
                Lines.Move(index, index + 1);
                _ = SaveLinesAsync();
            }
        }

        private async void OnTelemetryTimerTick(object? sender, object e)
        {
            if (!_isEnabled || !_isPageActive || _disposed)
            {
                _telemetryTimer.Stop();
                return;
            }

            UpdateSessionMetrics();
            RefreshLogPanel();
            await RefreshTelemetryAsync();
        }

        public async Task RefreshTelemetryAsync()
        {
            if (_disposed || !_isPageActive || !_isEnabled || IsCatalogBusy || Interlocked.CompareExchange(ref _telemetryRefreshInFlight, 1, 0) != 0)
            {
                return;
            }

            try
            {
                // One machine-wide process snapshot per tick; every line reuses it instead
                // of capturing (and walking) the process table once per service.
                ProcessTreeSnapshot? treeSnapshot = null;
                try
                {
                    treeSnapshot = await Task.Run(ProcessTreeSnapshot.Capture);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"[LocalserverViewModel] Process tree snapshot failed: {ex.GetType().Name}");
                }

                // Sample lines
                foreach (var line in Lines.ToArray())
                {
                    if (_disposed || !_isPageActive || IsCatalogBusy)
                    {
                        return;
                    }

                    await line.RefreshResourceSampleAsync(treeSnapshot);
                    if (_disposed || !_isPageActive || IsCatalogBusy)
                    {
                        return;
                    }

                    if (Lines.Contains(line))
                    {
                        line.RaiseAll();
                    }
                }

                RefreshEnvironmentCard();
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] RefreshTelemetryAsync: {ex.GetType().Name}");
                if (_isPageActive)
                {
                    ShowError("Localserver_ResourceCheckFailed");
                }
            }
            finally
            {
                Interlocked.Exchange(ref _telemetryRefreshInFlight, 0);
            }
        }

        public void RefreshEnvironmentCard()
        {
            if (_disposed)
            {
                return;
            }

            if (!Dispatcher.HasThreadAccess)
            {
                Dispatcher.TryEnqueue(RefreshEnvironmentCard);
                return;
            }

            if (!_isEnabled)
            {
                EnvHealthText = "Localserver_HealthDisabled".GetLocalized();
                _envHealthBrushKey = "ControlStrongStrokeColorDefaultBrush";
                EnvHealthBrush = ThemeBrushHelper.GetBrush(_envHealthBrushKey, ThemeBrushHelper.StrokeDefaultBrush);
                EnvRuntimesText = "—";
                EnvSummaryText = "Localserver_ServiceDisabled".GetLocalized();
                _envSummaryBrushKey = "TextFillColorDisabledBrush";
                EnvSummaryBrush = ThemeBrushHelper.GetBrush(_envSummaryBrushKey, ThemeBrushHelper.SecondaryTextBrush);
                EnvironmentCheckChips.Clear();

                OnPropertyChanged(nameof(EnvHealthText));
                OnPropertyChanged(nameof(EnvHealthBrush));
                OnPropertyChanged(nameof(EnvPortText));
                OnPropertyChanged(nameof(EnvPidText));
                OnPropertyChanged(nameof(EnvPidTooltip));
                OnPropertyChanged(nameof(EnvStateText));
                OnPropertyChanged(nameof(EnvStateBrush));
                OnPropertyChanged(nameof(EnvRuntimesText));
                OnPropertyChanged(nameof(EnvSummaryText));
                OnPropertyChanged(nameof(EnvSummaryBrush));
                OnPropertyChanged(nameof(EnvCommandText));
                OnPropertyChanged(nameof(EnvCwdText));
                OnPropertyChanged(nameof(EnvCpuText));
                OnPropertyChanged(nameof(EnvCpuPercent));
                OnPropertyChanged(nameof(EnvMemoryText));
                OnPropertyChanged(nameof(EnvMemoryPercent));
                OnPropertyChanged(nameof(EnvUptimeText));
                UpdateChartGeometry();
                return;
            }

            var line = SelectedLine;
            if (line == null)
            {
                EnvHealthText = "Localserver_HealthIdle".GetLocalized();
                _envHealthBrushKey = "ControlStrongStrokeColorDefaultBrush";
                EnvHealthBrush = ThemeBrushHelper.GetBrush(_envHealthBrushKey, ThemeBrushHelper.StrokeDefaultBrush);
                EnvRuntimesText = "—";
                EnvSummaryText = "Localserver_NoLineSelected".GetLocalized();
                _envSummaryBrushKey = "TextFillColorSecondaryBrush";
                EnvSummaryBrush = ThemeBrushHelper.GetBrush(_envSummaryBrushKey, ThemeBrushHelper.SecondaryTextBrush);
                EnvironmentCheckChips.Clear();
                _environmentCheckLine = null;
            }
            else
            {
                string healthKey = line.State switch
                {
                    ServiceState.Running => line.Runner.HealthProbePassed == false ? "Localserver_HealthIssue" : "Localserver_HealthHealthy",
                    ServiceState.Starting or ServiceState.Preflight => "Localserver_HealthChecking",
                    ServiceState.Stopping => "Localserver_StateStopping",
                    ServiceState.Backoff => "Localserver_StateBackoff",
                    ServiceState.Crashed or ServiceState.Failed or ServiceState.StopFailed => "Localserver_HealthFaulted",
                    _ => "Localserver_HealthStopped",
                };
                EnvHealthText = healthKey.GetLocalized();
                EnvHealthBrush = line.StateBrush;
                EnvRuntimesText = line.Definition.Runtimes.Count == 0
                    ? "Localserver_NoRuntimes".GetLocalized()
                    : string.Join(", ", line.Definition.Runtimes.Select(runtime => runtime.Kind));

                if (_isPageActive && !IsCatalogBusy && IsEnvironmentCheckDue(line)
                    && Interlocked.CompareExchange(ref _environmentCheckInFlight, 1, 0) == 0)
                {
                    _environmentCheckLine = line;
                    _environmentCheckGeneration = line.Runner.ProcessGeneration;
                    _environmentCheckState = line.State;
                    _environmentCheckHealthProbePassed = line.Runner.HealthProbePassed;
                    _environmentCheckAtUtc = DateTimeOffset.UtcNow;
                    _ = RefreshEnvironmentAsync(line);
                }
            }

            OnPropertyChanged(nameof(EnvHealthText));
            OnPropertyChanged(nameof(EnvHealthBrush));
            OnPropertyChanged(nameof(EnvPortText));
            OnPropertyChanged(nameof(EnvPidText));
            OnPropertyChanged(nameof(EnvPidTooltip));
            OnPropertyChanged(nameof(EnvStateText));
            OnPropertyChanged(nameof(EnvStateBrush));
            OnPropertyChanged(nameof(EnvRuntimesText));
            OnPropertyChanged(nameof(EnvSummaryText));
            OnPropertyChanged(nameof(EnvSummaryBrush));
            OnPropertyChanged(nameof(EnvCommandText));
            OnPropertyChanged(nameof(EnvCwdText));
            OnPropertyChanged(nameof(EnvCpuText));
            OnPropertyChanged(nameof(EnvCpuPercent));
            OnPropertyChanged(nameof(EnvMemoryText));
            OnPropertyChanged(nameof(EnvMemoryPercent));
            OnPropertyChanged(nameof(EnvUptimeText));
            UpdateChartGeometry();
        }

        private bool IsEnvironmentCheckDue(LineRowViewModel line)
        {
            if (!ReferenceEquals(_environmentCheckLine, line)
                || _environmentCheckGeneration != line.Runner.ProcessGeneration
                || _environmentCheckState != line.State
                || _environmentCheckHealthProbePassed != line.Runner.HealthProbePassed)
            {
                return true;
            }

            return DateTimeOffset.UtcNow - _environmentCheckAtUtc >= EnvironmentCheckMinimumInterval;
        }

        private async Task RefreshEnvironmentAsync(LineRowViewModel line)
        {
            using var source = new CancellationTokenSource();
            _environmentCheckCancellation = source;
            long generation = line.Runner.ProcessGeneration;
            ServiceState state = line.State;
            bool? healthProbePassed = line.Runner.HealthProbePassed;

            bool IsCurrent() => !source.IsCancellationRequested && !_disposed && _isPageActive && _isEnabled
                && SelectedLine == line && Lines.Contains(line)
                && generation == line.Runner.ProcessGeneration && state == line.State
                && healthProbePassed == line.Runner.HealthProbePassed;

            try
            {
                if (!IsCurrent())
                {
                    return;
                }

                var snapshot = await Task.Run(() => EnvironmentInspector.CheckAsync(
                    line.Definition,
                    line.Runner.Port,
                    line.Runner.ProcessId,
                    line.Runner.GetManagedProcessIds(),
                    state,
                    line.Runner.LastError,
                    healthProbePassed,
                    source.Token,
                    _secretStore,
                    FormatMessage), source.Token);

                if (!IsCurrent())
                {
                    return;
                }

                EnvSummaryText = string.IsNullOrWhiteSpace(snapshot.Summary)
                    ? "Localserver_EnvironmentCheckFailed".GetLocalized()
                    : snapshot.Summary;
                string summaryBrushKey = snapshot.Status switch
                {
                    EnvironmentCheckStatus.Success => "SystemFillColorSuccessBrush",
                    EnvironmentCheckStatus.Warning => "SystemFillColorCautionBrush",
                    EnvironmentCheckStatus.Error => "SystemFillColorCriticalBrush",
                    _ => "TextFillColorSecondaryBrush",
                };
                _envSummaryBrushKey = summaryBrushKey;
                EnvSummaryBrush = ThemeBrushHelper.GetBrush(summaryBrushKey, ThemeBrushHelper.SecondaryTextBrush);
                OnPropertyChanged(nameof(EnvSummaryBrush));

                EnvironmentCheckChips.Clear();
                foreach (var item in snapshot.Items)
                {
                    string brushKey = item.Status switch
                    {
                        EnvironmentCheckStatus.Success => "SystemFillColorSuccessBrush",
                        EnvironmentCheckStatus.Warning => "SystemFillColorCautionBrush",
                        EnvironmentCheckStatus.Error => "SystemFillColorCriticalBrush",
                        _ => "ControlStrongStrokeColorDefaultBrush",
                    };
                    EnvironmentCheckChips.Add(new EnvironmentCheckChipModel(item, ThemeBrushHelper.GetBrush(brushKey, ThemeBrushHelper.StrokeDefaultBrush)));
                }

                OnPropertyChanged(nameof(EnvSummaryText));
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] Environment check failed: {ex.GetType().Name}");
                if (IsCurrent())
                {
                    EnvSummaryText = "Localserver_EnvironmentCheckFailed".GetLocalized();
                    _envSummaryBrushKey = "SystemFillColorCriticalBrush";
                    EnvSummaryBrush = ThemeBrushHelper.GetBrush(_envSummaryBrushKey, ThemeBrushHelper.CriticalBrush);
                    EnvironmentCheckChips.Clear();
                    OnPropertyChanged(nameof(EnvSummaryText));
                    OnPropertyChanged(nameof(EnvSummaryBrush));
                }
            }
            finally
            {
                _environmentCheckCancellation = null;
                Interlocked.Exchange(ref _environmentCheckInFlight, 0);
            }
        }

        private void CancelEnvironmentCheck(bool invalidateCompletedResult = true)
        {
            if (_environmentCheckCancellation is { } pending)
            {
                pending.Cancel();
                _environmentCheckLine = null;
            }
            else if (invalidateCompletedResult)
            {
                _environmentCheckLine = null;
            }
        }

        public void NotifySelectedLineCpuUpdated()
        {
            if (_disposed)
            {
                return;
            }

            if (!Dispatcher.HasThreadAccess)
            {
                Dispatcher.TryEnqueue(NotifySelectedLineCpuUpdated);
                return;
            }

            OnPropertyChanged(nameof(EnvCpuText));
            OnPropertyChanged(nameof(EnvCpuPercent));
            UpdateChartGeometry();
        }

        public void NotifySelectedLineMemoryUpdated()
        {
            if (_disposed)
            {
                return;
            }

            if (!Dispatcher.HasThreadAccess)
            {
                Dispatcher.TryEnqueue(NotifySelectedLineMemoryUpdated);
                return;
            }

            OnPropertyChanged(nameof(EnvMemoryText));
            OnPropertyChanged(nameof(EnvMemoryPercent));
        }

        public void UpdateChartGeometry(double width = double.NaN, double height = double.NaN)
        {
            if (_disposed)
            {
                return;
            }

            if (!Dispatcher.HasThreadAccess)
            {
                Dispatcher.TryEnqueue(() => UpdateChartGeometry(width, height));
                return;
            }

            if (double.IsFinite(width) && width > 0)
            {
                _chartWidth = width;
            }

            if (double.IsFinite(height) && height > 0)
            {
                _chartHeight = height;
            }

            width = _chartWidth;
            height = _chartHeight;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            double plotBottom = Math.Max(4, height - 4);
            double plotTop = 4;

            if (SelectedLine == null || SelectedLine.CpuHistory.Count == 0)
            {
                StatusCurveGeometry = CreateStatusBaseline(width, plotBottom);
                StatusCurveFillGeometry = null;
                StatusChartRangeText = "PEAK 0.0%";
                OnPropertyChanged(nameof(StatusCurveGeometry));
                OnPropertyChanged(nameof(StatusCurveFillGeometry));
                OnPropertyChanged(nameof(StatusChartRangeText));
                OnPropertyChanged(nameof(StatusChartEmptyVisibility));
                return;
            }

            var samples = SelectedLine.CpuHistory;
            double peak = samples.Count > 0 ? samples.Max() : 0d;
            double scaleMaximum = Math.Max(5d, peak * 1.15d);

            List<Point> points = new(samples.Count);
            for (int i = 0; i < samples.Count; i++)
            {
                double x = samples.Count == 1
                    ? Math.Max(0, width - 2) / 2d
                    : (double)i / (samples.Count - 1) * Math.Max(0, width - 2);
                double norm = Math.Clamp(samples[i] / scaleMaximum, 0d, 1d);
                double y = plotBottom - norm * (plotBottom - plotTop);
                points.Add(new Point(x, y));
            }

            StatusChartRangeText = peak > 0d && peak < 0.1d ? "PEAK <0.1%" : $"PEAK {peak:F1}%";

            StatusCurveGeometry = CreateSmoothHealthPath(points);
            StatusCurveFillGeometry = CreateHealthFillPath(points, plotBottom);

            OnPropertyChanged(nameof(StatusCurveGeometry));
            OnPropertyChanged(nameof(StatusCurveFillGeometry));
            OnPropertyChanged(nameof(StatusChartRangeText));
            OnPropertyChanged(nameof(StatusChartEmptyVisibility));
            ChartRedrawRequested?.Invoke();
        }

        private static PathGeometry CreateStatusBaseline(double width, double y)
        {
            PathGeometry geometry = new();
            PathFigure figure = new()
            {
                StartPoint = new Point(0, y),
                IsClosed = false,
                IsFilled = false,
            };
            figure.Segments.Add(new LineSegment
            {
                Point = new Point(Math.Max(0, width), y),
            });
            geometry.Figures.Add(figure);
            return geometry;
        }

        private static PathGeometry CreateSmoothHealthPath(IReadOnlyList<Point> points)
        {
            PathGeometry geometry = new();
            if (points.Count == 0)
            {
                return geometry;
            }

            PathFigure figure = new()
            {
                StartPoint = points[0],
                IsClosed = false,
                IsFilled = false,
            };

            AddSmoothHealthSegments(figure, points);
            geometry.Figures.Add(figure);
            return geometry;
        }

        private static PathGeometry CreateHealthFillPath(IReadOnlyList<Point> points, double plotBottom)
        {
            PathGeometry geometry = new();
            if (points.Count == 0)
            {
                return geometry;
            }

            PathFigure figure = new()
            {
                StartPoint = points[0],
                IsClosed = true,
                IsFilled = true,
            };
            AddSmoothHealthSegments(figure, points);
            figure.Segments.Add(new LineSegment
            {
                Point = new Point(points[^1].X, plotBottom),
            });
            figure.Segments.Add(new LineSegment
            {
                Point = new Point(points[0].X, plotBottom),
            });
            geometry.Figures.Add(figure);
            return geometry;
        }

        private static void AddSmoothHealthSegments(PathFigure figure, IReadOnlyList<Point> points)
        {
            if (points.Count == 1)
            {
                figure.Segments.Add(new LineSegment { Point = new Point(points[0].X + 1, points[0].Y) });
            }
            else if (points.Count == 2)
            {
                figure.Segments.Add(new LineSegment { Point = points[1] });
            }
            else
            {
                for (int index = 1; index < points.Count - 1; index++)
                {
                    Point midpoint = new(
                        (points[index].X + points[index + 1].X) / 2d,
                        (points[index].Y + points[index + 1].Y) / 2d);
                    figure.Segments.Add(new QuadraticBezierSegment
                    {
                        Point1 = points[index],
                        Point2 = midpoint,
                    });
                }

                Point last = points[^1];
                figure.Segments.Add(new QuadraticBezierSegment
                {
                    Point1 = last,
                    Point2 = last,
                });
            }
        }

        private void OnRunnerLogAppended(object? sender, LogLine line)
        {
            if (!_disposed && sender is ServiceRunner runner)
            {
                _logSink.Enqueue(runner.Definition.Id, line);
            }
        }

        public async Task ReleasePortAsync(EnvironmentCheckFix fix)
        {
            if (_disposed || fix.Port is not { } port || fix.ProcessId is not { } pid || fix.ProcessStartTimeUtcFileTime is not { } startTime)
            {
                ShowError("Localserver_ReleasePortFailed");
                return;
            }

            try
            {
                var owner = new PortOwner(port, pid, fix.ProcessName ?? string.Empty, startTime);
                await Task.Run(() => PortInspector.ReleaseAsync(owner));
                IsErrorOpen = false;
                RefreshEnvironmentCard();
            }
            catch (Exception ex)
            {
                Logger.LogError($"[LocalserverViewModel] ReleasePort failed: {ex.GetType().Name}");
                ShowError("Localserver_ReleasePortFailed");
            }
        }

        private async Task DisposeSettingsStoreAsync()
        {
            try
            {
                await _initializationTask.ConfigureAwait(false);
                await _catalogRecoveryTask.ConfigureAwait(false);
            }
            finally
            {
                _hubSettingsStore.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _isPageActive = false;
            if (disposing)
            {
                CancelEnvironmentCheck();
                _autoSaveCts?.Cancel();
                _autoSaveCts?.Dispose();
                _telemetryTimer.Stop();
                _telemetryTimer.Tick -= OnTelemetryTimerTick;
                CancelLogPresentation();
                foreach (var line in Lines)
                {
                    line.Runner.LogAppended -= OnRunnerLogAppended;
                    line.Dispose();
                }

                _logSink.Dispose();
                _ = DisposeSettingsStoreAsync();
            }

            base.Dispose(disposing);
        }
    }
}
