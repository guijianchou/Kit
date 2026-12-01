// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Kit.Settings.UI.Views;

public sealed partial class AIHubPage
{
    private int _tabRealizationVersion;
    private bool _tabWarmupPending;
    private bool _scrollRestorePending;
    private int _scrollRestoreFrameVersion;

    private FrameworkElement MaterializedTab(int index) => index switch
    {
        0 => AuditPanel,
        1 => OptimizationPanel,
        _ => TaskPolicyPanel,
    };

    private FrameworkElement RealizeTab(int index)
    {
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
        if (_tabWarmupPending || (AuditPanel != null && OptimizationPanel != null))
        {
            return;
        }

        // Retain both analysis tabs once created. Warm one unused subtree only
        // after a rendered frame, keeping the editor and Markdown demand-loaded.
        _tabWarmupPending = true;
        CompositionTarget.Rendering += OnTabWarmupFrame;
    }

    private void OnTabWarmupFrame(object sender, object args)
    {
        CompositionTarget.Rendering -= OnTabWarmupFrame;
        _tabWarmupPending = false;
        int version = _tabRealizationVersion;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (_disposed || !ViewModel.IsPresentationActive || !IsLoaded || version != _tabRealizationVersion)
            {
                return;
            }

            int index = AuditPanel == null ? 0 : OptimizationPanel == null ? 1 : -1;
            if (index >= 0)
            {
                RealizeTab(index).Visibility = ViewModel.ActiveTabIndex == index ? Visibility.Visible : Visibility.Collapsed;
                QueueTabWarmup();
            }
        });
    }

    private void CancelTabRealization()
    {
        _tabRealizationVersion++;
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
