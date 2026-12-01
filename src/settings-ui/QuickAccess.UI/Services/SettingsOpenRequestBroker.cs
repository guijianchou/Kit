// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace Kit.QuickAccess.Services;

// A pipe Send only enqueues locally. Wait for Runner to accept the request before
// treating that path as successful; the latest user intent owns any fallback.
internal sealed class SettingsOpenRequestBroker(
    Func<string, bool> send,
    Action<string> fallback,
    TimeSpan acknowledgementTimeout) : IDisposable
{
    private readonly object gate = new();
    private PendingRequest? pending;
    private bool disposed;

    public async Task OpenAsync(string page)
    {
        var request = new PendingRequest(Guid.NewGuid().ToString("N"), page);
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            pending?.Completion.TrySetResult(false);
            pending = request;
        }

        bool accepted = false;
        try
        {
            string payload = JsonSerializer.Serialize(new { open_settings = new { page, request_id = request.Id } });
            if (send(payload))
            {
                accepted = await request.Completion.Task.WaitAsync(acknowledgementTimeout);
            }
        }
        catch (TimeoutException)
        {
            // A missing/broken pipe cannot leave a click silently unhandled.
        }
        finally
        {
            bool useFallback;
            lock (gate)
            {
                useFallback = !disposed && ReferenceEquals(pending, request) && !accepted;
                if (ReferenceEquals(pending, request))
                {
                    pending = null;
                }
            }

            if (useFallback)
            {
                fallback(request.Page);
            }
        }
    }

    public void Acknowledge(string id)
    {
        lock (gate)
        {
            if (!disposed && pending?.Id == id)
            {
                pending.Completion.TrySetResult(true);
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            pending?.Completion.TrySetResult(false);
            pending = null;
        }
    }

    private sealed record PendingRequest(string Id, string Page)
    {
        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
