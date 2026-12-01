// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Kit.Settings.UI.Helpers;
using LocalServerHub.Core.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NetMapLib;

namespace ViewModelTests;

[TestClass]
public class NavigationDataRetentionTests
{
    [TestMethod]
    public async Task LeavingHomeCancelsOnlyTheWaitAndReturnSharesTheRequest()
    {
        int calls = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<IdentityResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var observations = new DashboardNetworkObservations(
            async (_, _, token) =>
            {
                Interlocked.Increment(ref calls);
                started.TrySetResult();
                return await release.Task.WaitAsync(token);
            },
            Stopwatch.GetTimestamp,
            () => "route-1");
        using var visit = new CancellationTokenSource();
        var first = observations.ReadAsync(false, new(), visit.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        visit.Cancel();
        try
        {
            await first;
            Assert.Fail("The departed page must stop waiting.");
        }
        catch (OperationCanceledException)
        {
        }

        var second = observations.ReadAsync(false, new(), CancellationToken.None);
        var result = Success("203.0.113.1");
        release.SetResult(result);
        Assert.AreSame(result, await second.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(1, calls, "Returning Home must reuse the in-flight request.");
        Assert.AreSame(result, await observations.ReadAsync(false, new(), CancellationToken.None));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task DirectFreshnessDoesNotWaitForTheProxyAndChangedInputsInvalidate()
    {
        int directCalls = 0;
        int proxyCalls = 0;
        long now = Stopwatch.GetTimestamp();
        string route = "route-1";
        var proxyStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proxyResult = new TaskCompletionSource<IdentityResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var observations = new DashboardNetworkObservations(
            async (proxy, _, token) =>
            {
                if (proxy)
                {
                    Interlocked.Increment(ref proxyCalls);
                    proxyStarted.TrySetResult();
                    return await proxyResult.Task.WaitAsync(token);
                }

                Interlocked.Increment(ref directCalls);
                return Success("203.0.113.2");
            },
            () => Interlocked.Read(ref now),
            () => route);
        var pendingProxy = observations.ReadAsync(true, new(), CancellationToken.None);
        await proxyStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await observations.ReadAsync(false, new(), CancellationToken.None);
        await observations.ReadAsync(false, new(), CancellationToken.None);
        Assert.AreEqual(1, directCalls);
        Assert.IsFalse(pendingProxy.IsCompleted);

        Interlocked.Add(ref now, 11 * Stopwatch.Frequency);
        await observations.ReadAsync(false, new(), CancellationToken.None);
        Assert.AreEqual(2, directCalls, "Direct TTL starts at its own completion.");
        Assert.AreEqual(1, proxyCalls, "A slow request must not be duplicated when its sibling expires.");
        route = "route-2";
        await observations.ReadAsync(false, new(), CancellationToken.None);
        Assert.AreEqual(3, directCalls);
        await observations.ReadAsync(false, new(OnlineLookup: false), CancellationToken.None);
        Assert.AreEqual(4, directCalls, "Changed settings must not reuse a different configuration.");
        proxyResult.SetResult(Success("203.0.113.3"));
        await pendingProxy;
    }

    [TestMethod]
    public async Task DisposingTheOwnerCancelsOutstandingObservations()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observations = new DashboardNetworkObservations(
            async (_, _, token) =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return Success("203.0.113.4");
            },
            Stopwatch.GetTimestamp,
            () => "route");
        var request = observations.ReadAsync(false, new(), CancellationToken.None);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        observations.Dispose();
        try
        {
            await request.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Fail("True application shutdown must cancel the request.");
        }
        catch (OperationCanceledException)
        {
        }
    }

    [TestMethod]
    public void LogTailRemainsBoundedAndResumesAfterTheLastPresentedSequence()
    {
        var buffer = new LogRingBuffer(5000);
        for (int index = 0; index < 6000; index++)
        {
            buffer.Append(LogStream.StdOut, index.ToString(CultureInfo.InvariantCulture));
        }

        var tail = buffer.SnapshotTail(0, 2000);
        Assert.AreEqual(2000, tail.Count);
        Assert.AreEqual(4001L, tail[0].Sequence);
        Assert.AreEqual(6000L, tail[^1].Sequence);
        var incremental = buffer.SnapshotTail(5990, 2000);
        Assert.AreEqual(10, incremental.Count);
        Assert.AreEqual(5991L, incremental[0].Sequence);
        buffer.Clear();
        var next = buffer.Append(LogStream.StdErr, "after clear");
        Assert.AreSame(next, buffer.SnapshotTail(6000, 2000)[0]);
    }

    private static IdentityResult Success(string ip) => new(new(ip, string.Empty, string.Empty), ProbeError.None, DateTimeOffset.Now, "Direct");
}
