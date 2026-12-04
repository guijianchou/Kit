// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace NetMapLib;

public static class RouteProbe
{
    private const int MaximumHops = 24;
    private const int MaximumConcurrentProbes = 8;

    public static async Task TraceAsync(string target, Action<IReadOnlyList<HopResult>> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IPAddress.TryParse(target, out var address))
        {
            throw new ArgumentException("The route target must be an IP address.", nameof(target));
        }

        byte[] payload = new byte[24];
        async Task<(string Ip, double? Elapsed, bool Reached)> SendAsync(int ttl, CancellationToken token)
        {
            try
            {
                using var ping = new Ping();
                long started = Stopwatch.GetTimestamp();
                var reply = await ping.SendPingAsync(address, TimeSpan.FromMilliseconds(1500), payload, new PingOptions(ttl, false), token).ConfigureAwait(false);
                if (reply.Status is IPStatus.Success or IPStatus.TtlExpired or IPStatus.TimeExceeded or IPStatus.TtlReassemblyTimeExceeded)
                {
                    string ipStr = reply.Address?.ToString() ?? string.Empty;
                    if (ipStr is "0.0.0.0" or "::")
                    {
                        ipStr = string.Empty;
                    }

                    return (ipStr, Stopwatch.GetElapsedTime(started).TotalMilliseconds, reply.Status == IPStatus.Success);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // An ICMP send failure is not evidence of application packet loss.
            }

            return (string.Empty, null, false);
        }

        await SampleAsync(progress, SendAsync, TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
    }

    internal static async Task SampleAsync(Action<IReadOnlyList<HopResult>> progress, Func<int, CancellationToken, Task<(string Ip, double? Elapsed, bool Reached)>> send, TimeSpan interval, CancellationToken token)
    {
        var rows = new List<HopResult>();
        int terminalTtl = MaximumHops;
        while (!token.IsCancellationRequested)
        {
            int nextTtl = 1;
            int? reachedTtl = null;
            var pending = new Dictionary<int, (CancellationTokenSource Cancellation, Task<(string Ip, double? Elapsed, bool Reached)> Completion)>();
            try
            {
                while (nextTtl <= terminalTtl || pending.Count > 0)
                {
                    token.ThrowIfCancellationRequested();
                    while (nextTtl <= terminalTtl && pending.Count < MaximumConcurrentProbes)
                    {
                        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                        var completion = SendAsync(nextTtl, cancellation.Token);
                        pending.Add(nextTtl++, (cancellation, completion));
                        if (completion.IsCompleted)
                        {
                            // Consume immediately available replies before probing beyond the destination.
                            break;
                        }
                    }

                    var completed = await Task.WhenAny(pending.Values.Select(probe => probe.Completion)).ConfigureAwait(false);
                    var attempt = pending.First(probe => ReferenceEquals(probe.Value.Completion, completed));
                    int ttl = attempt.Key;
                    pending.Remove(ttl);
                    using var completedCancellation = attempt.Value.Cancellation;
                    if (ttl > terminalTtl)
                    {
                        // A lower TTL already reached the target; discard speculative replies.
                        try
                        {
                            await completed.ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (completedCancellation.IsCancellationRequested)
                        {
                        }

                        continue;
                    }

                    var (ip, elapsed, reached) = await completed.ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    if (reached)
                    {
                        reachedTtl = ttl;
                        terminalTtl = ttl;
                        foreach (var probe in pending.Where(probe => probe.Key > ttl))
                        {
                            probe.Value.Cancellation.Cancel();
                        }
                    }
                    else if (!reachedTtl.HasValue && ttl == terminalTtl && ip.Length > 0)
                    {
                        // A router now answers at the old destination TTL: discover the longer route.
                        terminalTtl = MaximumHops;
                    }

                    // Faster downstream replies can be shown while an earlier hop is still pending.
                    // Unanswered placeholders have Sent=0 until that hop's own probe completes.
                    while (rows.Count < ttl)
                    {
                        rows.Add(new(rows.Count + 1, string.Empty, 0, 0, null, null, false));
                    }

                    var previous = rows[ttl - 1];
                    if (ip.Length > 0 && previous.Ip.Length > 0 && ip != previous.Ip)
                    {
                        // A changed router starts fresh latency statistics at this TTL.
                        previous = new(ttl, ip, 0, 0, null, null, false);
                    }

                    int received = previous.Received + (elapsed.HasValue ? 1 : 0);
                    double? average = received == 0 ? null : (((previous.AverageMs ?? 0) * previous.Received) + (elapsed ?? 0)) / received;
                    double? best = elapsed.HasValue ? Math.Min(previous.BestMs ?? elapsed.Value, elapsed.Value) : previous.BestMs;
                    double? worst = elapsed.HasValue ? Math.Max(previous.WorstMs ?? elapsed.Value, elapsed.Value) : previous.WorstMs;
                    int failures = elapsed.HasValue ? 0 : Math.Min(3, previous.ConsecutiveFailures + 1);
                    rows[ttl - 1] = new(ttl, ip.Length > 0 ? ip : previous.Ip, previous.Sent + 1, received, elapsed, average, reached, BestMs: best, WorstMs: worst, ConsecutiveFailures: failures, LastKnownMs: failures < 3 ? elapsed ?? previous.LastMs ?? previous.LastKnownMs : null);
                    if (reached && rows.Count > ttl)
                    {
                        rows.RemoveRange(ttl, rows.Count - ttl);
                    }

                    progress(rows.ToArray());
                }
            }
            finally
            {
                foreach (var probe in pending.Values)
                {
                    probe.Cancellation.Cancel();
                }

                try
                {
                    await Task.WhenAll(pending.Values.Select(probe => probe.Completion)).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Drain all siblings on cancellation or failure without replacing the original error.
                }

                foreach (var probe in pending.Values)
                {
                    probe.Cancellation.Dispose();
                }
            }

            await Task.Delay(interval, token).ConfigureAwait(false);
        }

        async Task<(string Ip, double? Elapsed, bool Reached)> SendAsync(int ttl, CancellationToken cancellationToken) =>
            await send(ttl, cancellationToken).ConfigureAwait(false);
    }
}
