// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.Concurrent;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NetMapLib;

namespace NetMap.UnitTests;

[TestClass]
public sealed class RouteProbeTests
{
    [TestMethod]
    public async Task SilentRouteUsesBoundedParallelWavesAndCountsEveryTimeoutOnce()
    {
        using var stop = new CancellationTokenSource();
        var attempts = new ConcurrentDictionary<int, int>();
        int active = 0;
        int peak = 0;
        IReadOnlyList<HopResult> latest = [];
        var serial = System.Diagnostics.Stopwatch.StartNew();
        for (int ttl = 1; ttl <= 24; ttl++)
        {
            await Task.Delay(50);
        }

        serial.Stop();
        var parallel = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAsync<OperationCanceledException>(() => RouteProbe.SampleAsync(
            rows =>
            {
                latest = rows;
                if (rows.Count == 24 && rows.All(row => row.Sent == 1))
                {
                    stop.Cancel();
                }
            },
            async (ttl, token) =>
            {
                attempts.AddOrUpdate(ttl, 1, (_, count) => count + 1);
                int inFlight = Interlocked.Increment(ref active);
                peak = Math.Max(peak, inFlight);
                try
                {
                    await Task.Delay(50, token);
                    return (string.Empty, (double?)null, false);
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            },
            TimeSpan.Zero,
            stop.Token));
        parallel.Stop();

        Assert.AreEqual(8, peak);
        Assert.AreEqual(0, active);
        Assert.AreEqual(24, attempts.Count);
        Assert.IsTrue(attempts.Values.All(count => count == 1));
        Assert.IsTrue(latest.All(row => row.Sent == 1 && row.Received == 0 && row.NoResponsePercent == 100));
        Console.WriteLine($"Synthetic 24-hop route, 50 ms per silent probe: serial={serial.ElapsedMilliseconds} ms, bounded parallel={parallel.ElapsedMilliseconds} ms, peak={peak}. This does not measure a live network.");
    }

    [TestMethod]
    public async Task FastDownstreamRepliesDoNotWaitForEarlierTimeouts()
    {
        using var stop = new CancellationTokenSource();
        var started = new ConcurrentDictionary<int, TaskCompletionSource<(string, double?, bool)>>();
        var firstWindow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var destinationShown = new TaskCompletionSource<IReadOnlyList<HopResult>>(TaskCreationOptions.RunContinuationsAsynchronously);
        int active = 0;
        IReadOnlyList<HopResult> latest = [];
        Task sampling = RouteProbe.SampleAsync(
            rows =>
            {
                latest = rows;
                if (rows.Count == 8 && rows[7].Reached)
                {
                    destinationShown.TrySetResult(rows);
                    if (rows.All(row => row.Sent == 1))
                    {
                        stop.Cancel();
                    }
                }
            },
            async (ttl, token) =>
            {
                Interlocked.Increment(ref active);
                var reply = new TaskCompletionSource<(string, double?, bool)>(TaskCreationOptions.RunContinuationsAsynchronously);
                Assert.IsTrue(started.TryAdd(ttl, reply));
                if (started.Count == 8)
                {
                    firstWindow.TrySetResult();
                }

                try
                {
                    return await reply.Task.WaitAsync(token);
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            },
            TimeSpan.Zero,
            stop.Token);

        try
        {
            await firstWindow.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.AreEqual(8, active, "Only a bounded window may be in flight.");
            Assert.IsFalse(started.ContainsKey(9));
            started[8].SetResult(("192.0.2.8", 12, true));
            var first = await destinationShown.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsTrue(first.Take(7).All(row => row.Sent == 0 && row.Received == 0), "Pending probes must not be counted as loss.");
            CollectionAssert.AreEqual(Enumerable.Range(1, 8).ToArray(), first.Select(row => row.Ttl).ToArray());
            for (int ttl = 7; ttl >= 1; ttl--)
            {
                started[ttl].SetResult(ttl == 1 ? (string.Empty, null, false) : ($"192.0.2.{ttl}", ttl, false));
            }

            await Assert.ThrowsAsync<OperationCanceledException>(() => sampling.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.AreEqual(8, latest.Count);
            Assert.AreEqual(100.0, latest[0].NoResponsePercent);
            Assert.AreEqual(0, active);
            Assert.AreEqual(8, started.Count, "Reaching the destination stops discovery beyond it.");
        }
        finally
        {
            stop.Cancel();
            await IgnoreCancellationAsync(sampling);
        }
    }

    [TestMethod]
    public async Task ShorterDestinationCancelsAndDiscardsHigherTtlProbes()
    {
        using var stop = new CancellationTokenSource();
        var started = new ConcurrentDictionary<int, TaskCompletionSource<(string, double?, bool)>>();
        var firstWindow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shorterShown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new ConcurrentBag<int>();
        IReadOnlyList<HopResult> latest = [];
        Task sampling = RouteProbe.SampleAsync(
            rows =>
            {
                latest = rows;
                if (rows.Count == 3 && rows[2].Reached)
                {
                    shorterShown.TrySetResult();
                    if (rows.All(row => row.Sent == 1))
                    {
                        stop.Cancel();
                    }
                }
            },
            async (ttl, token) =>
            {
                var reply = new TaskCompletionSource<(string, double?, bool)>(TaskCreationOptions.RunContinuationsAsynchronously);
                Assert.IsTrue(started.TryAdd(ttl, reply));
                if (started.Count == 8)
                {
                    firstWindow.TrySetResult();
                }

                try
                {
                    return await reply.Task.WaitAsync(token);
                }
                catch (OperationCanceledException)
                {
                    cancelled.Add(ttl);
                    throw;
                }
            },
            TimeSpan.Zero,
            stop.Token);

        try
        {
            await firstWindow.Task.WaitAsync(TimeSpan.FromSeconds(5));
            started[3].SetResult(("192.0.2.3", 15, true));
            await shorterShown.Task.WaitAsync(TimeSpan.FromSeconds(5));
            started[1].SetResult(("192.0.2.1", 5, false));
            started[2].SetResult(("192.0.2.2", 10, false));
            await Assert.ThrowsAsync<OperationCanceledException>(() => sampling.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.AreEqual(3, latest.Count);
            CollectionAssert.AreEquivalent(Enumerable.Range(4, 5).ToArray(), cancelled.ToArray());
            Assert.AreEqual(8, started.Count);
        }
        finally
        {
            stop.Cancel();
            await IgnoreCancellationAsync(sampling);
        }
    }

    [TestMethod]
    public async Task CancellationDrainsAllProbesWithoutPublishingLateReplies()
    {
        using var stop = new CancellationTokenSource();
        var firstWindow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int started = 0;
        int active = 0;
        Task sampling = RouteProbe.SampleAsync(
            _ => Assert.Fail("A cancelled round must not publish a late reply."),
            async (_, token) =>
            {
                Interlocked.Increment(ref active);
                if (Interlocked.Increment(ref started) == 8)
                {
                    firstWindow.TrySetResult();
                }

                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                    return (string.Empty, (double?)null, false);
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            },
            TimeSpan.Zero,
            stop.Token);

        try
        {
            await firstWindow.Task.WaitAsync(TimeSpan.FromSeconds(5));
            stop.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => sampling.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.AreEqual(0, active);
            Assert.AreEqual(8, started);
        }
        finally
        {
            stop.Cancel();
            await IgnoreCancellationAsync(sampling);
        }
    }

    [TestMethod]
    public async Task RouteGrowthAndRouterChangesResetOnlyAffectedStatistics()
    {
        using var stop = new CancellationTokenSource();
        int round = 0;
        IReadOnlyList<HopResult> latest = [];
        await Assert.ThrowsAsync<OperationCanceledException>(() => RouteProbe.SampleAsync(
            rows =>
            {
                latest = rows;
                if (round == 2 && rows.Count == 4 && rows[3].Reached)
                {
                    stop.Cancel();
                }
            },
            (ttl, _) =>
            {
                if (ttl == 1)
                {
                    round++;
                }

                return Task.FromResult<(string, double?, bool)>((round == 1 && ttl == 2 ? "192.0.2.20" : $"192.0.2.{ttl}", round * 10, ttl == (round == 1 ? 2 : 4)));
            },
            TimeSpan.Zero,
            stop.Token));

        Assert.AreEqual(4, latest.Count);
        Assert.AreEqual(2, latest[0].Sent);
        Assert.AreEqual(15.0, latest[0].AverageMs);
        Assert.AreEqual(1, latest[1].Sent);
        Assert.AreEqual("192.0.2.2", latest[1].Ip);
        Assert.AreEqual(20.0, latest[1].AverageMs);
    }

    private static async Task IgnoreCancellationAsync(Task task)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
