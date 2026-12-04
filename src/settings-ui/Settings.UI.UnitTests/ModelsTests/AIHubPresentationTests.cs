// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ModelsTests;

[TestClass]
public sealed class AIHubPresentationTests
{
    private static readonly int[] LatestPresentations = [99, 200];
    private static readonly int[] InitialActivation = [0];
    private static readonly int[] ReactivatedReport = [0, 4, 3];
    private static readonly int[] ReactivatedParts = [0, 4, 3, 2];
    private static readonly int[] LatestCollectionItems = [3, 4, 5];
    private static readonly NotifyCollectionChangedAction[] CollectionReset = [NotifyCollectionChangedAction.Reset];
    private static readonly int[] CoalescedProjections = [1, 100];
    private static readonly int[] PublishedResults = [100, 101];

    [TestMethod]
    public void HiddenPageRetainsOnlyTheLatestPresentationPerPart()
    {
        var state = new AIHubPresentationState();
        var applied = new List<int>();
        for (int version = 0; version < 100; version++)
        {
            int snapshot = version;
            Assert.IsTrue(state.Defer(AIHubPresentationPart.Audit, () => applied.Add(snapshot)));
        }

        state.Defer(AIHubPresentationPart.Inventory, () => applied.Add(200));
        Assert.AreEqual(0, applied.Count, "Hidden views must not rebuild collections.");
        state.SetActive(true);
        CollectionAssert.AreEqual(LatestPresentations, applied);
        state.SetActive(true);
        Assert.AreEqual(2, applied.Count, "Visibility notifications must not replay an already presented snapshot.");
    }

    [TestMethod]
    public void PageHiddenDuringFlushKeepsRemainingPresentationForNextVisit()
    {
        var state = new AIHubPresentationState();
        int rendered = 0;
        state.Defer(AIHubPresentationPart.Report, () => state.SetActive(false));
        state.Defer(AIHubPresentationPart.Audit, () => rendered++);
        state.SetActive(true);
        Assert.AreEqual(0, rendered);
        state.SetActive(true);
        Assert.AreEqual(1, rendered);
    }

    [TestMethod]
    public void ClosedPageCannotReplayDeferredWork()
    {
        var state = new AIHubPresentationState();
        int rendered = 0;
        state.Defer(AIHubPresentationPart.Audit, () => rendered++);
        state.Dispose();
        state.SetActive(true);
        Assert.IsTrue(state.Defer(AIHubPresentationPart.Audit, () => rendered++));
        Assert.IsFalse(state.IsActive);
        Assert.AreEqual(0, rendered);
    }

    [TestMethod]
    public void ReactivationYieldsBetweenPartsAndRejectsAnOldVisit()
    {
        var state = new AIHubPresentationState();
        var dispatcher = new Queue<Action>();
        var applied = new List<int>();
        state.Defer(AIHubPresentationPart.Report, () => applied.Add(1));
        state.Defer(AIHubPresentationPart.Audit, () => applied.Add(2));
        state.SetActive(true, dispatcher.Enqueue, () => applied.Add(0));
        Assert.AreEqual(0, applied.Count, "Loaded must not synchronously present any collection.");
        dispatcher.Dequeue()();
        CollectionAssert.AreEqual(InitialActivation, applied, "Activation and report rebuild use separate UI turns.");
        state.SetActive(false);
        state.Defer(AIHubPresentationPart.Report, () => applied.Add(3));
        state.SetActive(true, dispatcher.Enqueue, () => applied.Add(4));
        dispatcher.Dequeue()(); // The report callback belongs to the previous visit.
        CollectionAssert.AreEqual(InitialActivation, applied);
        dispatcher.Dequeue()();
        dispatcher.Dequeue()();
        CollectionAssert.AreEqual(ReactivatedReport, applied);
        dispatcher.Dequeue()();
        CollectionAssert.AreEqual(ReactivatedParts, applied);
        Assert.AreEqual(0, dispatcher.Count);
    }

    [TestMethod]
    public void HiddenCollectionKeepsAuthoritativeDataWithoutNotifications()
    {
        var items = new AIHubPresentationCollection<int>();
        var changes = new List<NotifyCollectionChangedAction>();
        items.CollectionChanged += (_, args) => changes.Add(args.Action);
        items.ReplaceWith([1, 2]);
        items.ReplaceWith([3, 4, 5]);
        CollectionAssert.AreEqual(LatestCollectionItems, items.ToArray(), "Persistence and task logic see the newest snapshot while hidden.");
        Assert.AreEqual(0, changes.Count);
        items.SetActive(true);
        CollectionAssert.AreEqual(CollectionReset, changes);
        items.SetActive(true);
        items.ReplaceWith([6, 7]);
        Assert.AreEqual(2, changes.Count, "A visible replacement also emits one collection reset.");
    }

    [TestMethod]
    public async Task PartialProjectionIsSerialCoalescedAndDrainedBeforeCompletion()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var consumed = new List<int>();
        int caller = Environment.CurrentManagedThreadId;
        int worker = caller;
        var progress = new AIHubLatestProgress<int>(
            value =>
            {
                worker = Environment.CurrentManagedThreadId;
                if (value == 1)
                {
                    started.Set();
                    Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
                }

                consumed.Add(value);
            },
            value => value);

        try
        {
            progress.Report(1);
            Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5)));
            for (int version = 2; version <= 100; version++)
            {
                progress.Report(version);
            }

            progress.Report(50); // A late older callback must not replace batch 100.
            Task drained = progress.DrainAsync();
            Assert.IsFalse(drained.IsCompleted);
            progress.Report(101); // Sealed when the operation finishes or is cancelled.
            release.Set();
            await drained.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            release.Set();
        }

        CollectionAssert.AreEqual(CoalescedProjections, consumed);
        Assert.AreNotEqual(caller, worker, "Evidence projection must not run on the reporting/UI thread.");
    }

    [TestMethod]
    public async Task ProjectionFailureIsObservedByDrain()
    {
        var progress = new AIHubLatestProgress<int>(_ => throw new InvalidOperationException("synthetic"), value => value);
        progress.Report(1);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => progress.DrainAsync());
    }

    [TestMethod]
    public void DispatcherPublishesLatestPartialBeforeTheQueuedFinalResult()
    {
        var dispatcher = new Queue<Action>();
        var applied = new List<int>();
        var publication = new AIHubLatestDispatch<int>(dispatcher.Enqueue, applied.Add);
        for (int version = 1; version <= 100; version++)
        {
            publication.Publish(version);
        }

        Assert.AreEqual(1, dispatcher.Count, "A busy UI must not accumulate one callback per AI batch.");
        dispatcher.Enqueue(() => applied.Add(101));
        while (dispatcher.TryDequeue(out var callback))
        {
            callback();
        }

        CollectionAssert.AreEqual(PublishedResults, applied);
    }

    [TestMethod]
    public void BackgroundPreparationKeepsCriticalRiskFloorAndInputSnapshot()
    {
        SecurityEvent[] events = [new(41, "System", "Microsoft-Windows-Kernel-Power", 1, DateTime.UtcNow, "Unexpected shutdown")];
        var rules = AuditRuleEngine.Analyze(events);
        var response = new AuditIssue { Title = "Reviewed shutdown", Severity = "Low", EventRef = "item-000001", RelatedEventRefs = ["item-000001"] };
        var result = new AiHubAuditAnalysisService.AuditAnalysisResult([response], false, null)
        {
            CompleteEvidenceCoverage = true,
            EvidenceFingerprint = AiHubAuditAnalysisService.CreateEvidenceFingerprint(events),
        };

        var prepared = AIHubPageViewModel.PrepareAiAnalysis(result, rules, events, interim: false, fullScan: true);
        Assert.IsTrue(prepared.ReplaceReviewedEvidence);
        Assert.IsTrue(prepared.Merged.Single().IsHigh);
        Assert.AreEqual("Low", response.Severity, "Preparing a display snapshot must not mutate a reusable AI response.");
        Assert.IsTrue(rules.Single().IsHigh);

        var stale = AIHubPageViewModel.PrepareAiAnalysis(result with { EvidenceFingerprint = "old evidence" }, rules, events, interim: false, fullScan: true);
        Assert.IsFalse(stale.ReplaceReviewedEvidence);
        Assert.IsTrue(stale.Result.IsPartial);
        Assert.IsTrue(stale.Merged.All(issue => issue.IsHigh));
    }
}
