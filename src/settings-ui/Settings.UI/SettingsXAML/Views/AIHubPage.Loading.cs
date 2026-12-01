// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Kit.Settings.UI.Views;

public sealed partial class AIHubPage
{
    private int _tabRealizationVersion;
    private bool _tabWarmupPending;
    private DispatcherTimer _tabWarmupTimer;
    private int _tabWarmupVersion;
    private bool _tabWarmupQueued;
    private bool _scrollRestorePending;
    private int _scrollRestoreFrameVersion;

    private FrameworkElement MaterializedTab(int index) => index switch
    {
        0 => AuditPanel,
        1 => OptimizationPanel,
        _ => TaskPolicyPanel,
    };

    private FrameworkElement RealizeTab(int index, string reason = "selected")
    {
        long started = Stopwatch.GetTimestamp();
        var panel = (FrameworkElement)FindName(index switch
        {
            0 => nameof(AuditPanel),
            1 => nameof(OptimizationPanel),
            _ => nameof(TaskPolicyPanel),
        });
        if (index == 0)
        {
            RealizeSelectedAuditView();
        }

        string timing = $"AIHUB_LOADING: stage=tab-created; tab={index}; reason={reason}; elapsedMs={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1}";
        _ = Task.Run(() => ManagedCommon.Logger.LogInfo(timing));
        return panel;
    }

    private void RealizeSelectedAuditView()
    {
        if (AuditPanel != null && ViewModel.ShowAuditFindings && AuditFindingsCard == null)
        {
            FindName(nameof(AuditFindingsCard));
        }
    }

    private void OnAuditReportExpanding(Expander sender, ExpanderExpandingEventArgs args) => FindName(nameof(AuditReportContent));

    private void OnOptimizationHistoryExpanding(Expander sender, ExpanderExpandingEventArgs args) => FindName(nameof(OptimizationHistoryContent));

    private void OnInventoryExpanding(Expander sender, ExpanderExpandingEventArgs args) => FindName(nameof(InventoryPanel));

    private void OnDirectorySummariesExpanding(Expander sender, ExpanderExpandingEventArgs args) => FindName(nameof(OptimizationDirectorySummaryContent));

    private void OnAuditHistoryOpening(object sender, object args) => FindName(nameof(AuditHistoryContent));

    private void OnScrollRestoreFrame(object sender, object args)
    {
        CompositionTarget.Rendering -= OnScrollRestoreFrame;
        _scrollRestorePending = false;
        int version = _scrollRestoreFrameVersion;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (_disposed || !_currentPage || !IsLoaded || version != _scrollRestoreVersion)
            {
                return;
            }

            double offset = _tabOffsets[_visibleTab];
            if (Math.Abs(AiHubContentScroll.VerticalOffset - offset) >= 1)
            {
                AiHubContentScroll.ChangeView(null, offset, null, disableAnimation: true);
            }
        });
    }

    private void QueueTabRealization(int index)
    {
        int version = ++_tabRealizationVersion;
        if (_disposed || !ViewModel.IsPresentationActive || !IsLoaded)
        {
            return;
        }

        if (MaterializedTab(index) != null)
        {
            QueueTabWarmup();
            return;
        }

        // The shell and selected segment respond before the first heavy subtree
        // is constructed. A later selection invalidates this request.
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (_disposed || !ViewModel.IsPresentationActive || !IsLoaded
                || version != _tabRealizationVersion || ViewModel.ActiveTabIndex != index)
            {
                return;
            }

            RealizeTab(index).Visibility = Visibility.Visible;
            RestoreTabScroll();
            CompletePendingReportJump();
            QueueTabWarmup();
        });
    }

    private void QueueTabWarmup()
    {
        if (_tabWarmupPending || _tabWarmupQueued || _tabWarmupTimer?.IsEnabled == true || (AuditPanel != null && OptimizationPanel != null))
        {
            return;
        }

        // Do not construct the unused analysis tab in the selected tab's first
        // frame. Retain it after an input-idle interval instead.
        _tabWarmupPending = true;
        CompositionTarget.Rendering += OnTabWarmupFrame;
    }

    private void OnTabWarmupFrame(object sender, object args)
    {
        CompositionTarget.Rendering -= OnTabWarmupFrame;
        _tabWarmupPending = false;
        RestartTabWarmup();
    }

    private void RestartTabWarmup()
    {
        if (_tabWarmupTimer == null)
        {
            _tabWarmupTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _tabWarmupTimer.Tick += OnTabWarmupIdle;
        }

        _tabWarmupVersion++;
        _tabWarmupQueued = false;
        _tabWarmupTimer.Stop();
        _tabWarmupTimer.Start();
    }

    private void OnTabWarmupInput(object sender, RoutedEventArgs args)
    {
        if (!_disposed && ViewModel.IsPresentationActive && (_tabWarmupQueued || _tabWarmupTimer?.IsEnabled == true))
        {
            RestartTabWarmup();
        }
    }

    private void OnTabWarmupIdle(object sender, object args)
    {
        _tabWarmupTimer.Stop();
        _tabWarmupQueued = true;
        int version = _tabRealizationVersion;
        int warmupVersion = _tabWarmupVersion;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (warmupVersion != _tabWarmupVersion)
            {
                return;
            }

            _tabWarmupQueued = false;
            if (_disposed || !ViewModel.IsPresentationActive || !IsLoaded)
            {
                return;
            }

            if (version != _tabRealizationVersion)
            {
                QueueTabWarmup();
                return;
            }

            int index = AuditPanel == null ? 0 : OptimizationPanel == null ? 1 : -1;
            if (index >= 0)
            {
                RealizeTab(index, "idle-warmup").Visibility = ViewModel.ActiveTabIndex == index ? Visibility.Visible : Visibility.Collapsed;
                QueueTabWarmup();
            }
        });
    }

    private void CancelTabRealization()
    {
        _tabRealizationVersion++;
        _tabWarmupVersion++;
        _tabWarmupQueued = false;
        _tabWarmupTimer?.Stop();
        _scrollRestoreVersion++;
        if (_scrollRestorePending)
        {
            CompositionTarget.Rendering -= OnScrollRestoreFrame;
            _scrollRestorePending = false;
        }

        if (_tabWarmupPending)
        {
            CompositionTarget.Rendering -= OnTabWarmupFrame;
            _tabWarmupPending = false;
        }
    }
}
