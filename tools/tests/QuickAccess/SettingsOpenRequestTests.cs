using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Kit.QuickAccess.Services;

internal static class SettingsOpenRequestTests
{
    private static async Task Main()
    {
        var sent = new List<string>();
        var fallback = new List<string>();
        using var broker = new SettingsOpenRequestBroker(payload => { sent.Add(payload); return true; }, fallback.Add, TimeSpan.FromMilliseconds(100));
        string Id(int index)
        {
            using var request = JsonDocument.Parse(sent[index]);
            return request.RootElement.GetProperty("open_settings").GetProperty("request_id").GetString()!;
        }
        var accepted = broker.OpenAsync("Dashboard");
        broker.Acknowledge(Id(0));
        await accepted;
        Require(fallback.Count == 0, "An accepted request must not launch a fallback Runner.");

        var timeout = broker.OpenAsync("NetMap");
        broker.Acknowledge("not-the-pending-id");
        await timeout;
        Require(fallback.Count == 1 && fallback[0] == "NetMap", "A missing ack must fall back once to the requested page.");
        broker.Acknowledge(Id(1));
        Require(fallback.Count == 1, "A late ack must not repeat activation.");

        var replaced = broker.OpenAsync("AIHub");
        var latest = broker.OpenAsync("Winget");
        broker.Acknowledge(Id(2));
        await Task.WhenAll(replaced, latest);
        Require(fallback.Count == 2 && fallback[1] == "Winget", "Only the latest pending user intent may time out into a fallback.");

        var disposed = broker.OpenAsync("Awake");
        broker.Dispose();
        await disposed;
        await broker.OpenAsync("Dashboard");
        Require(fallback.Count == 2 && sent.Count == 5, "Shutdown cancels pending/future activation without starting a process.");

        using var unavailable = new SettingsOpenRequestBroker(_ => false, fallback.Add, TimeSpan.FromSeconds(30));
        await unavailable.OpenAsync("Overview").WaitAsync(TimeSpan.FromSeconds(1));
        Require(fallback.Count == 3 && fallback[2] == "Overview", "Unavailable IPC must fall back immediately.");

        SettingsOpenRequestBroker? synchronous = null;
        synchronous = new SettingsOpenRequestBroker(payload =>
        {
            using var document = JsonDocument.Parse(payload);
            synchronous!.Acknowledge(document.RootElement.GetProperty("open_settings").GetProperty("request_id").GetString()!);
            return true;
        }, fallback.Add, TimeSpan.FromMilliseconds(100));
        using (synchronous) await synchronous.OpenAsync("LightSwitch");
        Require(fallback.Count == 3, "An ack racing ahead of Send completion must still be recognized.");
        Console.WriteLine("PASS settings activation: ack, wrong/late ack, bounded timeout, unavailable IPC, latest intent, shutdown, synchronous acknowledgement.");
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
