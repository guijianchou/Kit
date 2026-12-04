namespace Kit.AiHub.Engine;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Kit.AiHub.Contract;
using Kit.AiHub.Models;

public sealed partial class TaskAiEngine
{
    private const int MinimumRecordsPerParallelWorker = 8;

    private static List<List<PreparedItem>> PlanBatches(List<PreparedItem> items, int batchSize,
        int workerLimit, bool balance, IReadOnlySet<int>? safeBoundaries)
    {
        const int maximumBytes = 96_000;
        var batches = DynamicBatcher.CreateBatches(items, batchSize, item => item.Size, maximumBytes).ToList();
        int usefulWorkers = Math.Min(workerLimit, items.Count / MinimumRecordsPerParallelWorker);
        if (!balance || usefulWorkers < 2)
        {
            return batches;
        }

        // A packed scan frequently fits in one 64-record batch, leaving the other
        // enabled workers idle. Also avoid a long 64-record worker beside a 6-record
        // worker. Spread the records across complete worker waves where practical.
        // Keep complete packed records and their original order: changing an envelope
        // or reordering by provider would break occurrence references or time context.
        int plannedBatches = ((batches.Count + usefulWorkers - 1) / usefulWorkers) * usefulWorkers;
        plannedBatches = Math.Min(plannedBatches, Math.Max(batches.Count, items.Count / MinimumRecordsPerParallelWorker));
        int balancedSize = Math.Min(batchSize, (items.Count + plannedBatches - 1) / plannedBatches);
        if (safeBoundaries is null)
        {
            return DynamicBatcher.CreateBatches(items, balancedSize, item => item.Size, maximumBytes).ToList();
        }

        // Preserve all original hard-limit cuts. Every extra or moved cut must be
        // approved by the task's evidence relationships, so balancing cannot separate
        // context that previously fitted together in one request.
        var allowed = new HashSet<int>(safeBoundaries.Where(index => index > 0 && index < items.Count));
        int originalEnd = 0;
        foreach (var batch in batches)
        {
            originalEnd += batch.Count;
            allowed.Add(originalEnd);
        }

        var balanced = new List<List<PreparedItem>>();
        int start = 0;
        while (start < items.Count)
        {
            int end = start;
            int bytes = 0;
            int selected = -1;
            int target = Math.Min(items.Count, start + balancedSize);
            while (end < items.Count && end - start < batchSize && bytes + items[end].Size <= maximumBytes)
            {
                bytes += items[end++].Size;
                if (allowed.Contains(end) && (selected < 0 || Math.Abs(end - target) <= Math.Abs(selected - target)))
                {
                    selected = end;
                }
            }

            if (selected < 0)
            {
                return batches;
            }

            balanced.Add(items.GetRange(start, selected - start));
            start = selected;
        }

        // Do not add a short worker or another wave merely to show parallel activity.
        return balanced.Count <= plannedBatches && balanced.All(batch => batch.Count >= MinimumRecordsPerParallelWorker)
            ? balanced : batches;
    }

    private sealed record BatchWaiter(Guid RequestId, bool AllowSubagents);

    private sealed class AnalysisRun(Guid runId)
    {
        public Guid RunId { get; } = runId;
        public Guid CoordinatorId { get; } = Guid.NewGuid();
        public AiAgentResult[] Agents { get; set; } = [];
    }

    private void RefreshAdmissionBudget()
    {
        long version = Interlocked.Read(ref _stateVersion);
        AiHubConfig current = ReadState();
        ApplyAdmissionBudget(current, version);
    }

    private void ApplyAdmissionBudget(AiHubConfig config, long version)
    {
        lock (_schedulerLock)
        {
            // Never let a request's older read overwrite a more recent settings event.
            if (version != Interlocked.Read(ref _stateVersion))
            {
                return;
            }

            _concurrencyLimit = Math.Clamp(config.MaxConcurrentAnalysis, 1, 4);
            _subagentsEnabled = config.EnableSubagents;
            _maxAgentsPerTask = Math.Clamp(config.MaxAgentsPerTask, 1, 4);
            SignalCapacity();
        }
    }

    // Called under _schedulerLock. Prefer a task with fewer active workers; within
    // the same share, preserve admission order. An idle service lends all available
    // slots to one task, while newly waiting tasks receive the next released slots.
    // The host coordinator never acquires a slot while it waits for its workers.
    private LinkedListNode<BatchWaiter>? NextBatchWaiter()
    {
        LinkedListNode<BatchWaiter>? selected = null;
        int smallestShare = int.MaxValue;
        for (LinkedListNode<BatchWaiter>? node = _waitingBatches.First; node is not null; node = node.Next)
        {
            int running = _runningByRequest.GetValueOrDefault(node.Value.RequestId);
            int taskLimit = _subagentsEnabled && node.Value.AllowSubagents ? _maxAgentsPerTask : 1;
            if (running >= taskLimit)
            {
                continue;
            }
            if (running < smallestShare)
            {
                selected = node;
                smallestShare = running;
                if (running == 0)
                {
                    break;
                }
            }
        }

        return selected;
    }

    private static AiTaskResult<TOutput> WithRunMetadata<TOutput>(AiTaskResult<TOutput> result, AnalysisRun run)
        where TOutput : class => new()
        {
            RunId = run.RunId,
            CoordinatorId = run.CoordinatorId,
            Agents = Array.AsReadOnly(run.Agents.Select(agent => agent.State == "queued"
                ? agent with { State = "not-started", ErrorCode = result.ErrorCode } : agent).ToArray()),
            IsSuccess = result.IsSuccess,
            ErrorCode = result.ErrorCode,
            ErrorMessage = result.ErrorMessage,
            Diagnostics = result.Diagnostics,
            FailureRoute = result.FailureRoute,
            Payload = result.Payload,
            CompletedBatches = result.CompletedBatches,
            TotalBatches = result.TotalBatches,
            UsedModel = result.UsedModel,
            UsedRoute = result.UsedRoute,
            Elapsed = result.Elapsed,
        };
}
