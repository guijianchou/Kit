namespace Kit.AiHub.Contract;

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Models;

/// <summary>
/// Status codes returned by AI Hub task execution.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AiErrorCode>))]
public enum AiErrorCode
{
    None = 0,
    HubDisabled,
    KernelNotInstalled,
    EndpointFailed,
    InvalidPayload,
    PolicyViolation,
    Timeout,
    Cancelled,
    ExecutionFailed,
    InvalidConfiguration,
    HostUnavailable
}

/// <summary>
/// Event arguments fired when AI Hub configuration or master switch state changes.
/// </summary>
public sealed class AiHubStateChangedEventArgs : EventArgs
{
    public bool IsEnabled { get; init; }
    public string ActiveKernel { get; init; } = string.Empty;
    public string ActiveModel { get; init; } = string.Empty;
}

/// <summary>
/// Execution options passed by plugins to the AI Hub engine.
/// </summary>
public sealed class AiTaskOptions
{
    /// <summary>
    /// Kit UI language ("en-US" or "zh-CN") for prompt hints.
    /// </summary>
    public string Language { get; set; } = "en-US";

    /// <summary>
    /// Optional progress callback for batching and analysis stages.
    /// </summary>
    public IProgress<AiTaskProgress>? Progress { get; set; }

    /// <summary>
    /// Custom timeout override in seconds (default 600s).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 600;

    /// <summary>
    /// Maximum seconds per native route attempt. Zero uses the whole task budget.
    /// A main-route timeout may use the configured fallback within the remaining task budget.
    /// </summary>
    public int RouteTimeoutSeconds { get; set; }

    /// <summary>
    /// Allows an enabled fallback route to replace a main route that only exceeded
    /// its per-route time budget. Security-sensitive audits can disable this so a
    /// slow primary analysis is reported as incomplete instead of silently changing
    /// model and evidence provenance.
    /// </summary>
    public bool AllowTimeoutFailover { get; set; } = true;

    /// <summary>
    /// Maximum records per batch (1-100). Zero uses the effort-based default.
    /// The encoded input size limit still applies independently.
    /// </summary>
    public int BatchSize { get; set; }

    /// <summary>
    /// Allows host-managed analysis workers for this task. Null follows service settings;
    /// false serializes its workers. A caller cannot override a disabled service policy.
    /// Workers have one level, share this task's deadline, and cannot delegate further.
    /// </summary>
    public bool? EnableSubagents { get; set; }

    /// <summary>
    /// Lets a mergeable task balance its independent records across the enabled worker
    /// budget instead of filling the first batch before starting another. Small inputs
    /// stay together to avoid unnecessary kernel launches. Input order, opaque IDs and
    /// the encoded payload limit are preserved; callers must allow batch-local analysis.
    /// </summary>
    public bool BalanceBatchesForConcurrency { get; set; }

    /// <summary>
    /// Retains validated batches when an advisory task cannot complete every batch.
    /// Callers must explicitly handle a failed result containing a partial payload.
    /// </summary>
    public bool AllowPartialResults { get; set; }

    /// <summary>
    /// One-line task instruction for lightweight tasks that do not deploy a
    /// <c>Chains/&lt;taskId&gt;/AGENTS.md</c> policy file. When set, it replaces the deployed
    /// task policy for this call; host and global security policies, sanitization and
    /// output auditing are unchanged. Limited to 64 KiB UTF-8, the same cap as policy files.
    /// </summary>
    public string? InlineInstructions { get; set; }
}

/// <summary>
/// Standard execution progress reported back to the plugin.
/// </summary>
public sealed record AiTaskProgress(string Stage, string StatusMessage, int CompletedBatches, int TotalBatches)
{
    public Guid RunId { get; init; }
    public Guid AgentId { get; init; }
    public Guid ParentAgentId { get; init; }
    public Guid AttemptId { get; init; }
    public string Role { get; init; } = string.Empty;
    public int FailedBatches { get; init; }
    public int ActiveBatches { get; init; }
    public int QueuedBatches { get; init; }

    /// <summary>Worker limit at planning time; live admission also honors later service changes.</summary>
    public int WorkerConcurrencyLimit { get; init; }
    public int? BatchIndex { get; init; }
    public string Route { get; init; } = string.Empty;
    public string Activity { get; init; } = string.Empty;
    public int? RetryCount { get; init; }
    public long ElapsedMilliseconds { get; init; }
    public long? QueueElapsedMilliseconds { get; init; }
}

/// <summary>
/// Terminal metadata for a host-managed worker. Only independently validated workers
/// are marked successful; this contains neither model output nor the input records.
/// </summary>
public sealed record AiAgentResult
{
    public Guid RunId { get; init; }
    public Guid AgentId { get; init; }
    public Guid ParentAgentId { get; init; }
    public Guid AttemptId { get; init; }
    public string Role { get; init; } = "analysis-worker";
    public int BatchIndex { get; init; }
    public int InputItemCount { get; init; }
    public int AttemptCount { get; init; }
    public string State { get; init; } = "queued";
    public bool IsValidated { get; init; }
    public AiErrorCode ErrorCode { get; init; }
    public string UsedRoute { get; init; } = string.Empty;
}

/// <summary>
/// Result envelope returned by the AI Hub engine.
/// </summary>
public sealed class AiTaskResult<TOutput> where TOutput : class
{
    public Guid RunId { get; init; }
    public Guid CoordinatorId { get; init; }
    public IReadOnlyList<AiAgentResult> Agents { get; init; } = Array.Empty<AiAgentResult>();
    public bool IsSuccess { get; init; }
    public AiErrorCode ErrorCode { get; init; } = AiErrorCode.None;
    public string? ErrorMessage { get; init; }
    public AiRouteDiagnostics? Diagnostics { get; init; }
    public string FailureRoute { get; init; } = string.Empty;
    public TOutput? Payload { get; init; }
    public bool HasPartialResult => !IsSuccess && Payload is not null;
    public int CompletedBatches { get; init; }
    public int TotalBatches { get; init; }
    public string UsedModel { get; init; } = string.Empty;
    public string UsedRoute { get; init; } = string.Empty;
    public TimeSpan Elapsed { get; init; }
}

/// <summary>
/// Static factory methods for creating AiTaskResult instances.
/// </summary>
public static class AiTaskResult
{
    public static AiTaskResult<TOutput> Success<TOutput>(TOutput payload, string model, string route, TimeSpan elapsed) where TOutput : class =>
        new()
        {
            IsSuccess = true,
            Payload = payload,
            UsedModel = model,
            UsedRoute = route,
            Elapsed = elapsed
        };

    public static AiTaskResult<TOutput> Failed<TOutput>(AiErrorCode code, string message, TimeSpan elapsed = default) where TOutput : class =>
        new()
        {
            IsSuccess = false,
            ErrorCode = code,
            ErrorMessage = message,
            Elapsed = elapsed
        };
}

/// <summary>
/// Plugin-owned serialization metadata and output validation. No reflection fallback is used.
/// </summary>
public sealed class AiTaskSchema<TInput, TOutput> where TOutput : class
{
    public required JsonTypeInfo<TInput> InputTypeInfo { get; init; }

    public required JsonTypeInfo<TOutput> OutputTypeInfo { get; init; }

    /// <summary>
    /// Validates required fields and task semantics against the opaque IDs in the current batch.
    /// </summary>
    public required Func<TOutput, IReadOnlySet<string>, bool> ValidateOutput { get; init; }

    /// <summary>
    /// Combines validated batches. Required when the task exceeds one batch.
    /// </summary>
    public Func<IReadOnlyList<TOutput>, TOutput>? MergeBatches { get; init; }

    /// <summary>
    /// Observes a worker output only after contract auditing and schema validation.
    /// Callers marshal UI updates themselves and must still handle the final task
    /// outcome. Observer exceptions do not fail or invalidate the task.
    /// </summary>
    public Action<TOutput>? ReportValidatedBatch { get; init; }

    /// <summary>
    /// Optional task-owned boundaries where independent evidence may be split when
    /// balancing. A value N permits a new boundary after the first N input records.
    /// An empty set keeps existing batch boundaries; null means all are independent.
    /// Existing record/byte limits still apply even to a larger related evidence group.
    /// </summary>
    public Func<IReadOnlyList<TInput>, IReadOnlySet<int>>? GetSafeBatchBoundaries { get; init; }

    /// <summary>
    /// Permitted advisory actions. The engine never executes a suggested action.
    /// </summary>
    public IReadOnlySet<string> AllowedActions { get; init; } = new HashSet<string>(StringComparer.Ordinal) { "skip" };
}

/// <summary>
/// Core engine contract implemented by Kit.AiHub and consumed by plugins.
/// </summary>
public interface IAiTaskEngine : IDisposable
{
    /// <summary>
    /// Indicates whether the AI Hub subsystem is enabled in Kit Settings.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Gets the current normalized active kernel identifier (e.g., "codex" or "pi").
    /// </summary>
    string ActiveKernel { get; }

    /// <summary>
    /// Event raised when AI Hub is toggled on/off or when the active kernel changes.
    /// </summary>
    event EventHandler<AiHubStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Reports whether a call can be expected to succeed, without starting a kernel.
    /// </summary>
    /// <remarks>
    /// Answers from a cached probe when one is still fresh, so callers can ask cheaply on
    /// every scan. Use <see cref="ProbeReadinessAsync"/> to force a real check.
    /// </remarks>
    AiReadiness GetReadiness();

    /// <summary>
    /// Verifies the configured route by issuing a minimal probe request.
    /// </summary>
    /// <remarks>
    /// Returns <see cref="AiReadinessLevel.Disabled"/> without touching the kernel when the
    /// AI service is switched off: an unused service must not wake a CLI process or open a
    /// network connection.
    /// </remarks>
    Task<AiReadiness> ProbeReadinessAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a sandboxed AI analysis task guided by the specified task chain.
    /// </summary>
    /// <typeparam name="TInput">Type of raw input items.</typeparam>
    /// <typeparam name="TOutput">Type of validated structured output.</typeparam>
    /// <param name="pluginId">Unique identifier of the calling plugin.</param>
    /// <param name="taskId">Name of the sub-folder under Chains containing AGENTS.md, or any label when <see cref="AiTaskOptions.InlineInstructions"/> is supplied.</param>
    /// <param name="items">List of input records to analyze or organize.</param>
    /// <param name="schema">Source-generated metadata and plugin-specific validation.</param>
    /// <param name="options">Execution and language options.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Strongly typed and security-audited task result.</returns>
    Task<AiTaskResult<TOutput>> ExecuteTaskAsync<TInput, TOutput>(
        string pluginId,
        string taskId,
        IReadOnlyList<TInput> items,
        AiTaskSchema<TInput, TOutput> schema,
        AiTaskOptions? options = null,
        CancellationToken cancellationToken = default)
        where TOutput : class;
}
