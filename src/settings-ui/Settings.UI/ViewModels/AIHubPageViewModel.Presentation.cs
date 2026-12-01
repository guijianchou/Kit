// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;

namespace Kit.Settings.UI.ViewModels;

// These slots contain presentation work only. Task state and persistence must never
// wait for a visible page. A hidden page retains at most one update per slot.
internal enum AIHubPresentationPart
{
    Report,
    Audit,
    RelatedEvidence,
    Optimization,
    Inventory,
    Directories,
    History,
}

internal sealed class AIHubPresentationState
{
    private readonly Dictionary<AIHubPresentationPart, Action> _pending = new();
    private bool _disposed;
    private bool _flushing;
    private AIHubPresentationPart? _applyingPart;
    private long _generation;

    internal bool IsActive { get; private set; }

    internal bool Defer(AIHubPresentationPart part, Action update)
    {
        if (IsActive && !_disposed && (!_flushing || _applyingPart == part))
        {
            return false;
        }

        if (!_disposed)
        {
            _pending[part] = update;
        }

        return true;
    }

    internal bool HasPending(AIHubPresentationPart part) => _pending.ContainsKey(part);

    internal void SetActive(bool active, Action<Action> enqueue = null, Action activate = null)
    {
        if (_disposed || IsActive == active)
        {
            return;
        }

        IsActive = active;
        long generation = ++_generation;
        _flushing = active;
        if (active)
        {
            enqueue ??= action => action();
            QueueNext();

            void QueueNext() => enqueue(() =>
            {
                if (_disposed || !IsActive || generation != _generation)
                {
                    return;
                }

                if (activate != null)
                {
                    var activation = activate;
                    activate = null;
                    activation();
                }
                else if (_pending.Count > 0)
                {
                    var entry = _pending.OrderBy(item => item.Key).First();
                    _pending.Remove(entry.Key);
                    _applyingPart = entry.Key;
                    try
                    {
                        entry.Value();
                    }
                    finally
                    {
                        _applyingPart = null;
                    }
                }

                if (generation != _generation || !IsActive || _disposed)
                {
                    return;
                }

                if (_pending.Count > 0)
                {
                    QueueNext();
                }
                else
                {
                    _flushing = false;
                }
            });
        }
    }

    internal void Dispose()
    {
        _disposed = true;
        _generation++;
        IsActive = false;
        _pending.Clear();
    }
}

// The source data stays current while detached, but WinUI receives one reset on
// reactivation instead of one notification per item in every background batch.
internal sealed class AIHubPresentationCollection<T> : ObservableCollection<T>
{
    private bool _active;
    private bool _dirty;

    internal long Version { get; private set; }

    internal void SetActive(bool active, bool publishPending = true)
    {
        _active = active;
        if (active && _dirty)
        {
            _dirty = false;
            if (!publishPending)
            {
                return;
            }

            // This publishes existing data; it must not invalidate its cached order.
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            base.OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            base.OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    internal void ReplaceWith(IEnumerable<T> items)
    {
        var snapshot = items.ToArray();
        CheckReentrancy();
        Items.Clear();
        foreach (var item in snapshot)
        {
            Items.Add(item);
        }

        NotifyReset();
    }

    private void NotifyReset()
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (_active)
        {
            base.OnPropertyChanged(e);
        }
        else
        {
            _dirty = true;
        }
    }

    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        Version++;
        if (_active)
        {
            base.OnCollectionChanged(e);
        }
        else
        {
            _dirty = true;
        }
    }
}

// Serializes pure background projection and coalesces partial snapshots. Drain is
// awaited before final/cancel publication so an older batch cannot replace it.
internal sealed class AIHubLatestProgress<T> : IProgress<T>
{
    private readonly object _gate = new();
    private readonly Action<T> _consume;
    private readonly Func<T, int> _version;
    private int _latestVersion = -1;
    private Task _worker = Task.CompletedTask;
    private T _latest;
    private bool _hasPending;
    private bool _running;
    private bool _completed;

    internal AIHubLatestProgress(Action<T> consume, Func<T, int> version)
    {
        _consume = consume;
        _version = version;
    }

    public void Report(T value)
    {
        lock (_gate)
        {
            int version = _version(value);
            if (_completed || version <= _latestVersion)
            {
                return;
            }

            _latestVersion = version;
            _latest = value;
            _hasPending = true;
            if (!_running)
            {
                _running = true;
                _worker = Task.Run(Process);
            }
        }
    }

    internal Task DrainAsync()
    {
        lock (_gate)
        {
            _completed = true;
            return _worker;
        }
    }

    private void Process()
    {
        try
        {
            while (true)
            {
                T value;
                lock (_gate)
                {
                    if (!_hasPending)
                    {
                        _running = false;
                        return;
                    }

                    value = _latest;
                    _latest = default;
                    _hasPending = false;
                }

                _consume(value);
            }
        }
        catch
        {
            lock (_gate)
            {
                _completed = true;
                _running = false;
                _hasPending = false;
                _latest = default;
            }

            throw;
        }
    }
}

internal sealed class AIHubLatestDispatch<T>
{
    private readonly object _gate = new();
    private readonly Action<Action> _enqueue;
    private readonly Action<T> _apply;
    private T _latest;
    private bool _queued;

    internal AIHubLatestDispatch(Action<Action> enqueue, Action<T> apply)
    {
        _enqueue = enqueue;
        _apply = apply;
    }

    internal void Publish(T value)
    {
        lock (_gate)
        {
            _latest = value;
            if (_queued)
            {
                return;
            }

            _queued = true;
        }

        _enqueue(() =>
        {
            T latest;
            lock (_gate)
            {
                latest = _latest;
                _latest = default;
                _queued = false;
            }

            _apply(latest);
        });
    }
}

public sealed partial class AIHubPageViewModel
{
    private readonly AIHubPresentationState _presentation = new();
    private readonly AIHubPresentationCollection<Kit.AIHubLib.Models.AuditIssueEnhanced> _allIssues = new();
    private readonly AIHubPresentationCollection<Kit.AIHubLib.Models.TempFileInfo> _optimizationCandidates = new();
    private IReadOnlyList<Kit.AIHubLib.Models.AuditIssueEnhanced> _orderedAuditIssues = [];
    private long _orderedAuditIssuesVersion = -1;

    private IReadOnlyList<Kit.AIHubLib.Models.AuditIssueEnhanced> OrderedAuditIssues
    {
        get
        {
            if (_orderedAuditIssuesVersion != _allIssues.Version)
            {
                _orderedAuditIssues = Kit.AIHubLib.Services.AuditRiskPolicy.OrderFindings(AllIssues).ToArray();
                _orderedAuditIssuesVersion = _allIssues.Version;
            }

            return _orderedAuditIssues;
        }
    }

    public bool IsPresentationActive => _presentation.IsActive;

    public void SetPresentationActive(bool active)
    {
        if (_disposed)
        {
            return;
        }

        if (!active)
        {
            _allIssues.SetActive(false);
            _overviewFindings.SetActive(false);
            _optimizationCandidates.SetActive(false);
            _aiReportFindings.SetActive(false);
            _presentation.SetActive(false);
            return;
        }

        // Loaded/Activated only schedules work. Each presentation part gets a
        // separate low-priority turn and a quick departure invalidates the queue.
        _presentation.SetActive(true, action =>
        {
            if (_dispatcherQueue is null)
            {
                action();
            }
            else
            {
                _dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => action());
            }
        }, () =>
        {
            _allIssues.SetActive(true);
            _overviewFindings.SetActive(true, publishPending: !_presentation.HasPending(AIHubPresentationPart.Audit));
            _optimizationCandidates.SetActive(true);
            _aiReportFindings.SetActive(true, publishPending: !_presentation.HasPending(AIHubPresentationPart.Report));
        });
    }

    private void ReplaceAiReportFindings(Func<IEnumerable<AiReportFinding>> create)
    {
        if (!_presentation.Defer(AIHubPresentationPart.Report, () => ReplaceAiReportFindings(create)))
        {
            _aiReportFindings.ReplaceWith(create());
        }
    }

    private void PresentUserDirectorySummaries(IReadOnlyList<string> summaries)
    {
        if (_presentation.Defer(AIHubPresentationPart.Directories, () => PresentUserDirectorySummaries(summaries)))
        {
            return;
        }

        UserDirectorySummaries.Clear();
        foreach (string summary in summaries)
        {
            UserDirectorySummaries.Add(summary);
        }

        OnPropertyChanged(nameof(HasUserDirectorySummaries));
    }

    private IReadOnlyList<Kit.AIHubLib.Models.OptimizationExecutionRecord> _optimizationHistorySnapshot = [];

    private void PresentOptimizationHistory(Guid? selectedId = null)
    {
        if (_presentation.Defer(AIHubPresentationPart.History, () => PresentOptimizationHistory(selectedId)))
        {
            return;
        }

        selectedId ??= SelectedOptimizationRun?.Record.RunId;
        OptimizationHistory.Clear();
        foreach (var record in _optimizationHistorySnapshot)
        {
            OptimizationHistory.Add(new OptimizationRunViewModel(record));
        }

        SelectedOptimizationRun = OptimizationHistory.FirstOrDefault(run => run.Record.RunId == selectedId) ?? OptimizationHistory.FirstOrDefault();
        OnPropertyChanged(nameof(HasOptimizationHistory));
    }
}
