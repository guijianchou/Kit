// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NetMapLib;

namespace Kit.Settings.UI.Helpers;

/// <summary>
/// Retains two bounded observations across page visits. Leaving a page cancels its
/// wait, not the shared HTTP request. Each egress has its own completion time.
/// </summary>
internal sealed class DashboardNetworkObservations : IDisposable
{
    private readonly object gate = new();
    private readonly Func<bool, NetMapOptions, CancellationToken, Task<IdentityResult>> observe;
    private readonly Func<long> clock;
    private readonly Func<string> routeKey;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Entry?[] entries = new Entry?[2];
    private readonly bool watchesNetwork;
    private long networkVersion;
    private bool disposed;

    internal DashboardNetworkObservations()
        : this(ObserveAsync, Stopwatch.GetTimestamp, ReadProxyConfiguration)
    {
        watchesNetwork = true;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    internal DashboardNetworkObservations(
        Func<bool, NetMapOptions, CancellationToken, Task<IdentityResult>> observe,
        Func<long> clock,
        Func<string> routeKey)
    {
        this.observe = observe;
        this.clock = clock;
        this.routeKey = routeKey;
    }

    internal Task<IdentityResult> ReadAsync(bool proxy, NetMapOptions options, CancellationToken callerToken)
    {
        // Called from the background: proxy settings inspection must not delay navigation.
        string configuration = routeKey();
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            int index = proxy ? 1 : 0;
            var key = (options, configuration, networkVersion);
            var entry = entries[index];
            if (entry == null || entry.Key != key ||
                (entry.Task.IsCompleted && (!entry.Task.IsCompletedSuccessfully ||
                    Stopwatch.GetElapsedTime(entry.Completed, clock()) >= TimeSpan.FromSeconds(10))))
            {
                entry = new Entry(key);
                entries[index] = entry;
                var current = entry;
                var token = lifetime.Token;
                entry.Task = Task.Run(async () =>
                {
                    try
                    {
                        return await observe(proxy, options, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        lock (gate)
                        {
                            current.Completed = clock();
                        }
                    }
                }, token);
                _ = entry.Task.ContinueWith(task => _ = task.Exception, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            return entry.Task.WaitAsync(callerToken);
        }
    }

    private static async Task<IdentityResult> ObserveAsync(bool proxy, NetMapOptions options, CancellationToken token)
    {
        using var probe = new NetworkProbe();
        return await probe.ObserveAsync(proxy, options, token).ConfigureAwait(false);
    }

    private static string ReadProxyConfiguration()
    {
        using var settings = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
        return string.Join("\n", settings?.GetValue("ProxyEnable"), settings?.GetValue("ProxyServer"),
            settings?.GetValue("ProxyOverride"), settings?.GetValue("AutoConfigURL"), settings?.GetValue("AutoDetect"));
    }

    private void OnNetworkChanged(object? sender, EventArgs args)
    {
        lock (gate)
        {
            networkVersion++;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
        }

        if (watchesNetwork)
        {
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        }

        lifetime.Cancel();
        lifetime.Dispose();
    }

    private sealed class Entry((NetMapOptions Options, string Route, long NetworkVersion) key)
    {
        internal (NetMapOptions Options, string Route, long NetworkVersion) Key { get; } = key;
        internal Task<IdentityResult> Task { get; set; } = null!;
        internal long Completed { get; set; }
    }
}
