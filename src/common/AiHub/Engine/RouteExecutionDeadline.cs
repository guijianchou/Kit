namespace Kit.AiHub.Engine;

using System;
using System.Diagnostics;
using System.Threading;

/// <summary>Keeps model execution bounded while allowing a completed response to finish native teardown.</summary>
internal sealed class RouteExecutionDeadline : IDisposable
{
    internal static readonly TimeSpan CompletionGrace = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _source;
    private readonly Stopwatch _elapsed;
    private readonly TimeSpan _timeout;

    internal RouteExecutionDeadline(TimeSpan timeout, Stopwatch elapsed)
    {
        _timeout = timeout;
        _elapsed = elapsed;
        _source = new CancellationTokenSource(timeout);
    }

    internal CancellationToken Token => _source.Token;
    internal bool IsCancellationRequested => _source.IsCancellationRequested;
    internal long? CompletionElapsedMilliseconds { get; private set; }
    internal long ExtensionMilliseconds { get; private set; }

    // Called only by the serial stdout reader, after validating the native success event.
    internal void ObserveSuccessfulCompletion()
    {
        if (CompletionElapsedMilliseconds.HasValue)
        {
            return;
        }

        TimeSpan completed = _elapsed.Elapsed;
        CompletionElapsedMilliseconds = (long)completed.TotalMilliseconds;
        if (completed >= _timeout || _source.IsCancellationRequested)
        {
            return; // A late completion cannot revive an expired route.
        }

        TimeSpan remaining = _timeout - completed;
        if (remaining < CompletionGrace)
        {
            // Reset only once. Duplicate completion events can never renew this allowance.
            _source.CancelAfter(CompletionGrace);
            ExtensionMilliseconds = (long)(CompletionGrace - remaining).TotalMilliseconds;
        }
    }

    public void Dispose() => _source.Dispose();
}
