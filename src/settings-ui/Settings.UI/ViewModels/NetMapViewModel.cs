// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Contract;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Library.Interfaces;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using ManagedCommon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NetMapLib;

namespace Kit.Settings.UI.ViewModels;

/// <summary>Maps a probe health state to the page's NetMapHealthStyles keys through an explicit
/// switch (no enum-name string building); the page attaches its dictionary at construction.</summary>
public static class NetMapHealthStylesStore
{
    private static ResourceDictionary? styles;

    public static void Attach(ResourceDictionary value) => styles = value;

    public static string Key(ProbeHealth health, string suffix) => health switch
    {
        ProbeHealth.Good => "Good",
        ProbeHealth.Warning => "Warning",
        ProbeHealth.Error => "Error",
        _ => "Unknown",
    } + suffix;

    public static Style? Text(ProbeHealth health) => styles?[Key(health, "Text")] as Style;

    public static Style? Dot(ProbeHealth health) => styles?[Key(health, "Dot")] as Style;

    public static Style? Box(ProbeHealth health) => styles?[Key(health, "Box")] as Style;

    public static Style? Pill(ProbeHealth health) => styles?[Key(health, "Pill")] as Style;

    public static Style? Bar(ProbeHealth health) => styles?[Key(health, "Bar")] as Style;
}

public sealed class NetMapCard
{
    private readonly string titleKey;
    private readonly ChannelState channelState;
    private readonly bool isRunning;

    public NetMapCard(string title, ChannelState state, bool running, string? aiRoute = null, string? aiRouteSummary = null, string? aiRouteDetails = null)
    {
        titleKey = title;
        channelState = state;
        isRunning = running;
        IsProxy = title == "Proxy";
        Title = NetMapViewModel.Text(title);
        var identity = state.LastSuccess?.Identity;
        Ip = state.ConsecutiveFailures >= 3 ? "N/A" : identity?.Ip ?? "—";
        Location = state.ConsecutiveFailures >= 3 ? "N/A" : NetMapViewModel.LocationText(identity, state.Geography);
        Health = !running || state.Latest == null ? ProbeHealth.Unknown : state.Latest.Success ? ProbeHealth.Good : ProbeHealth.Error;

        Asn = state.ConsecutiveFailures >= 3 ? "N/A" : state.Geography?.Asn is { } number ? $"AS{number} · {state.Geography.Organization}" : NetMapViewModel.Text("Asn_" + (string.IsNullOrEmpty(state.Geography?.LookupStatus) ? "NotFound" : state.Geography.LookupStatus));
        GeographySource = NetMapViewModel.Text("GeoSource") + " " + (string.IsNullOrEmpty(state.Geography?.Source) ? "—" : state.Geography.Source);
        Timestamp = state.LastSuccess == null ? NetMapViewModel.Text("NoSuccess") : NetMapViewModel.Text("LastSuccess") + " " + state.LastSuccess.Time.ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        Status = !running ? NetMapViewModel.Text("Stopped") : state.Latest == null ? NetMapViewModel.Text("Waiting") : state.Latest.Success ? NetMapViewModel.Text("Responded") : NetMapViewModel.ErrorText(state.Latest.Error, state.Latest.HttpStatus);
        if (state.ConsecutiveFailures > 0)
        {
            Status += $" · {state.ConsecutiveFailures}/3";
        }
        Route = state.Latest == null ? string.Empty : NetMapViewModel.Text("Route_" + state.Latest.Route);
        Source = title == "Direct" ? "api.bilibili.com/x/web-interface/zone" : "1.1.1.1/cdn-cgi/trace";
        IsStale = state.LastSuccess != null && (!running || state.Latest?.Success != true);
        Freshness = IsStale ? NetMapViewModel.Text("LastKnown") : string.Empty;
        AiRoute = aiRoute;
        AiRouteSummary = aiRouteSummary;
        AiRouteDetails = aiRouteDetails;
    }

    public NetMapCard Relocalize() => new(titleKey, channelState, isRunning, AiRoute, AiRouteSummary, AiRouteDetails);

    public bool IsProxy { get; }

    public bool IsDirect => !IsProxy;

    public string Title { get; }

    public ProbeHealth Health { get; }

    public Style? DotStyle => NetMapHealthStylesStore.Dot(Health);

    public Style? TextStyle => NetMapHealthStylesStore.Text(Health);

    public Style? PillStyle => NetMapHealthStylesStore.Pill(Health);

    public string Ip { get; }

    public string Location { get; }

    public string Asn { get; }

    public string GeographySource { get; }

    public string Timestamp { get; }

    public string Status { get; }

    public string Route { get; }

    public string Source { get; }

    public string Freshness { get; }

    public bool IsStale { get; }

    public string? AiRoute { get; }

    public string? AiRouteSummary { get; }

    public string? AiRouteDetails { get; }
}

public sealed class NetMapServiceRow(string name) : Observable
{
    private ServiceResult? result;
    private bool running;
    private int upstreamFailures;

    public string Name { get; } = name;

    public string ServiceGlyph { get; } = name switch
    {
        "Claude" => "\uE8BD",
        "ChatGPT" => "\uE9D9",
        "Gemini" => "\uE734",
        _ => "\uE774",
    };

    public string Endpoint { get; } = NetworkProbe.ServiceEndpoint(name).AbsoluteUri;

    public string Proxy => NetMapViewModel.ServiceText(result);

    public ProbeHealth Health => !running ? ProbeHealth.Unknown : result?.Health ?? (upstreamFailures > 0 ? ProbeHealth.Error : ProbeHealth.Unknown);

    public Style? DotStyle => NetMapHealthStylesStore.Dot(Health);

    public Style? TextStyle => NetMapHealthStylesStore.Text(Health);

    public Style? PillStyle => NetMapHealthStylesStore.Pill(Health);

    public Style? BarStyle => NetMapHealthStylesStore.Bar(Health);

    public string Status => NetMapViewModel.Text(!running ? "Stopped" : result == null ? (upstreamFailures > 0 ? "ProxyUnavailable" : "Waiting") : Health == ProbeHealth.Error ? "Disconnected" :
        Health == ProbeHealth.Good ? "Connected" : result.Outcome is "TraceResponded" or "PageResponded" && !result.BodyIncomplete ? "Slow" : "NeedsAttention");

    public string Latency => result?.ConsecutiveFailures >= 3 || (result == null && upstreamFailures >= 3) ? "N/A" :
        (result?.ElapsedMs ?? result?.LastKnownMs) is { } elapsed ? elapsed.ToString("F1", CultureInfo.CurrentCulture) + " ms" : "—";

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Proxy));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Latency));
    }

    public void Update(ServiceResult? value, bool active, int failures)
    {
        if (result == value && running == active && upstreamFailures == failures)
        {
            return;
        }

        result = value;
        running = active;
        upstreamFailures = failures;
        OnPropertyChanged(nameof(Proxy));
        OnPropertyChanged(nameof(Health));
        OnPropertyChanged(nameof(DotStyle));
        OnPropertyChanged(nameof(TextStyle));
        OnPropertyChanged(nameof(PillStyle));
        OnPropertyChanged(nameof(BarStyle));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Latency));
    }
}

public sealed class NetMapHopRow(int ttl) : Observable
{
    private HopResult? result;
    private bool running;

    public string Ttl => ttl.ToString(CultureInfo.CurrentCulture);

    public string Ip => !string.IsNullOrEmpty(result?.Ip) ? result.Ip : result?.ConsecutiveFailures >= 3 ? "N/A" : "*";

    public string Location => Ip is "*" or "N/A" ? "—" : NetMapViewModel.LocationText(null, result?.Geography);

    public string Loss => result?.Sent > 0 ? result.NoResponsePercent.ToString("F1", CultureInfo.CurrentCulture) + "%" : "—";

    public string Last => result?.LastMs != null ? Format(result.LastMs) : result?.LastKnownMs != null ? Format(result.LastKnownMs) : result?.ConsecutiveFailures >= 3 ? "N/A" : "—";

    public ProbeHealth Health => running ? result?.Health ?? ProbeHealth.Unknown : ProbeHealth.Unknown;

    public Style? DotStyle => NetMapHealthStylesStore.Dot(Health);

    public Style? TextStyle => NetMapHealthStylesStore.Text(Health);

    public string Rtt => Format(result?.AverageMs);

    public string MapHeading => $"# {Ttl} · {Ip}";

    public string MapLocation => Ip is "*" or "N/A" ? NetMapViewModel.Text("UnknownLocation") : Location;

    public string MapAsn
    {
        get
        {
            if (Ip is not ("*" or "N/A") && result?.Geography?.Asn is { } asn && asn > 0)
            {
                string organization = result.Geography.Organization?.Trim() ?? string.Empty;
                return "AS" + asn.ToString(CultureInfo.InvariantCulture) + (organization.Length > 0 ? " · " + organization : string.Empty);
            }

            string status = Ip is "*" or "N/A" ? "NotFound" : result?.Geography?.LookupStatus switch
            {
                "Pending" => "Pending",
                "Private" => "Private",
                "LocalUnavailable" => "LocalUnavailable",
                "Unavailable" => "Unavailable",
                "RateLimited" => "RateLimited",
                _ => "NotFound",
            };
            return NetMapViewModel.Text("Asn_" + status);
        }
    }

    public string MapMetrics => string.Format(CultureInfo.CurrentCulture, NetMapViewModel.Text("HopDetail"), result?.Sent ?? 0, result?.NoResponsePercent ?? 0, Last, Rtt) +
        (result?.LastMs == null && result?.LastKnownMs != null ? " · " + NetMapViewModel.Text("LastKnown") : string.Empty);

    public string MapLabel => string.Join(Environment.NewLine, MapHeading, MapLocation, MapAsn, MapMetrics);

    public string Detail => $"{MapHeading} · {MapLocation} · {MapAsn} · {MapMetrics}" +
        " · " + NetMapViewModel.Text("BestWorst") + " " + Format(result?.BestMs) + " / " + Format(result?.WorstMs) + " ms";

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Ttl));
        OnPropertyChanged(nameof(Location));
        OnPropertyChanged(nameof(Loss));
        OnPropertyChanged(nameof(Last));
        OnPropertyChanged(nameof(Rtt));
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(MapHeading));
        OnPropertyChanged(nameof(MapLocation));
        OnPropertyChanged(nameof(MapAsn));
        OnPropertyChanged(nameof(MapMetrics));
        OnPropertyChanged(nameof(MapLabel));
    }

    public void Update(HopResult value, bool active)
    {
        if (result == value && running == active)
        {
            return;
        }

        result = value;
        running = active;
        OnPropertyChanged(nameof(Ip));
        OnPropertyChanged(nameof(Location));
        OnPropertyChanged(nameof(Loss));
        OnPropertyChanged(nameof(Last));
        OnPropertyChanged(nameof(Rtt));
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(MapHeading));
        OnPropertyChanged(nameof(MapLocation));
        OnPropertyChanged(nameof(MapAsn));
        OnPropertyChanged(nameof(MapMetrics));
        OnPropertyChanged(nameof(MapLabel));
        OnPropertyChanged(nameof(Health));
        OnPropertyChanged(nameof(DotStyle));
        OnPropertyChanged(nameof(TextStyle));
    }

    private static string Format(double? value) => value?.ToString("F1", CultureInfo.CurrentCulture) ?? "—";
}

public sealed partial class NetMapViewModel : PageViewModelBase, ILiveLocalizable
{
    protected override string ModuleName => NetMapSettings.ModuleName;

    private readonly ISettingsRepository<NetMapSettings> _moduleSettingsRepository;
    private readonly Func<string, int> _sendConfigMsg;
    private static readonly string[] ServiceNames = ["Claude", "ChatGPT", "Gemini", "Google"];
    private readonly ISettingsRepository<GeneralSettings> general;
    private readonly DispatcherQueue dispatcher;
    private readonly TaskProgressClock aiCheckClock;
    private readonly Func<CancellationToken, Task<NetMapAiAnalysisResponse>> analyzeRoute;
    private readonly NetMapSession session = new();
    private NetMapOptions options;
    private NetMapSnapshot snapshot = NetMapSnapshot.Empty;
    private NetMapSnapshot presentedSnapshot = NetMapSnapshot.Empty;
    private int snapshotPublicationQueued;
    private volatile bool pageActive;
    private volatile bool disposed;
    private string message = string.Empty;
    private string? messageResourceKey;
    private string messageSuffix = string.Empty;
    private InfoBarSeverity messageSeverity = InfoBarSeverity.Informational;
    private string asnDatabase = string.Empty;
    private string cityDatabase = string.Empty;
    private bool onlineLookup;
    private CancellationTokenSource? updateCancellation;
    private CancellationTokenSource? aiCheckCancellation;
    private IProgress<AiTaskProgress>? aiCheckProgress;
    private bool isUpdating;
    private double updateProgress;
    private string updateStatus = string.Empty;
    private string? updateStatusResourceKey;
    private string updateStatusSuffix = string.Empty;
    private bool isAiChecking;
    private bool mtrSnapshotFileExists;
    private string? aiRoute;
    private string? aiRouteSummary;
    private string? aiRouteDetails;

    public NetMapViewModel(
        ISettingsRepository<GeneralSettings>? generalSettingsRepository = null,
        ISettingsRepository<NetMapSettings>? moduleSettingsRepository = null,
        Func<string, int>? ipcMsgCallback = null,
        Func<CancellationToken, Task<NetMapAiAnalysisResponse>>? analyzeRoute = null)
    {
        dispatcher = DispatcherQueue.GetForCurrentThread();
        aiCheckClock = new TaskProgressClock(dispatcher, () => OnPropertyChanged(nameof(Proxy)));
        this.analyzeRoute = analyzeRoute ?? (token => NetMapAiService.AnalyzeRouteAsync(aiCheckProgress, token));
        var settingsUtils = SettingsUtils.Default;
        general = generalSettingsRepository ?? SettingsRepository<GeneralSettings>.GetInstance(settingsUtils);
        _moduleSettingsRepository = moduleSettingsRepository ?? SettingsRepository<NetMapSettings>.GetInstance(settingsUtils);
        _sendConfigMsg = ipcMsgCallback ?? (_ => 0);
        var settings = (_moduleSettingsRepository.SettingsConfig ?? settingsUtils.GetSettingsOrDefault<NetMapSettings>(NetMapSettings.ModuleName)).Properties ?? new NetMapProperties();
        asnDatabase = settings.AsnDatabase?.Value ?? string.Empty;
        cityDatabase = settings.CityDatabase?.Value ?? string.Empty;
        onlineLookup = settings.OnlineLookup?.Value ?? true;
        options = DraftOptions();
        mtrSnapshotFileExists = File.Exists(NetMapAiService.MtrTempFilePath);
        general.SettingsChanged += OnGeneralChanged;
        session.Changed += OnSnapshot;
    }

    public event Action? MapChanged;

    public NetMapSnapshot Snapshot => session.Current;

    internal NetMapSnapshot PresentedSnapshot => presentedSnapshot;

    public NetMapCard Direct => new("Direct", snapshot.Direct, snapshot.Running);

    public NetMapCard Proxy
    {
        get
        {
            bool isChinese = CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            var progress = aiCheckClock.Progress;
            return new("Proxy", snapshot.Proxy, snapshot.Running,
                isAiChecking ? AiTaskProgressText.Compact(progress, isChinese) : aiRoute,
                isAiChecking ? AiTaskProgressText.Summary(progress, isChinese) : aiRouteSummary,
                isAiChecking ? null : aiRouteDetails);
        }
    }

    public bool IsAiChecking => isAiChecking;

    public bool CanAiCheck => !disposed && IsEnabled && !isAiChecking && (snapshot.Hops.Count > 0 || mtrSnapshotFileExists);

    public string? AiRoute => aiRoute;

    public string? AiRouteSummary => aiRouteSummary;

    public string? AiRouteDetails => aiRouteDetails;

    public bool IsEnabled
    {
        get => general.SettingsConfig.Enabled.NetMap;
        set
        {
            if (value != IsEnabled)
            {
                general.SettingsConfig.Enabled.NetMap = value;
                RefreshEnabledState();
                _sendConfigMsg(new OutGoingGeneralSettings(general.SettingsConfig).ToString());
            }
        }
    }

    public bool IsDetectionOn
    {
        get => snapshot.Running;
        set
        {
            if (value && IsEnabled && pageActive && !disposed && !IsUpdating)
            {
                Message = string.Empty;
                session.Start(options);
            }
            else
            {
                session.Stop();
                CancelAiCheck();
            }

            ApplySnapshot(session.Current);
        }
    }

    public bool CanStart => IsEnabled && !IsDetectionOn && !IsUpdating;

    public bool CanUpdate => IsEnabled && !IsUpdating;

    public bool IsUpdating => isUpdating;

    public double UpdateProgress
    {
        get => updateProgress;
        private set => Set(ref updateProgress, value);
    }

    public string UpdateStatus
    {
        get => updateStatus;
        private set => Set(ref updateStatus, value);
    }

    public string RunStatus => snapshot.Faulted ? Text("UnexpectedFailure") : snapshot.Running ? Text(snapshot.Stabilizing ? "Stabilizing" : "Running") : Text("Stopped");

    public string EvidenceNote => snapshot.Direct.Latest?.Success == true && snapshot.Proxy.Latest?.Success == true && snapshot.Direct.Latest.Identity!.Ip == snapshot.Proxy.Latest.Identity!.Ip ? Text("SameEgress") : Text("RouteBoundary");

    public string RouteTarget => Text("ThisDevice") + " → " + (snapshot.Proxy.LastSuccess?.Identity?.Ip ?? Text("WaitingProxy"));

    public string DatabaseStatus => Text("Database_" + snapshot.DatabaseStatus) + " · " + Text(options.OnlineLookup ? "OnlineEnabled" : "OnlineDisabled");

    public string ServiceTimestamp => snapshot.Services.Count == 0 ? Text("NoServices") : Text("MeasuredAt") + " " + snapshot.Services.Max(item => item.Time).ToString("HH:mm:ss", CultureInfo.CurrentCulture);

    public IReadOnlyList<NetMapServiceRow> Services { get; } = ServiceNames.Select(name => new NetMapServiceRow(name)).ToArray();

    public ObservableCollection<NetMapHopRow> Hops { get; } = new();

    public ProbeHealth TargetHealth => !snapshot.Running ? ProbeHealth.Unknown : snapshot.DiagnosticFailed || snapshot.Proxy.ConsecutiveFailures >= 3 ? ProbeHealth.Error :
        snapshot.Hops.LastOrDefault(hop => hop.Ip == snapshot.Proxy.LastSuccess?.Identity?.Ip)?.Health ??
        (snapshot.Proxy.LastSuccess != null && snapshot.Proxy.ConsecutiveFailures == 0 ? ProbeHealth.Good : (snapshot.Hops.Count >= 24 ? ProbeHealth.Warning : ProbeHealth.Unknown));

    public string TargetLatency
    {
        get
        {
            var target = snapshot.Hops.LastOrDefault(hop => hop.Ip == snapshot.Proxy.LastSuccess?.Identity?.Ip);
            if (target == null)
            {
                return snapshot.Proxy.ConsecutiveFailures >= 3 ? Text("TargetLatency") + " · N/A" : Text("TargetPending");
            }

            string last = target.ConsecutiveFailures >= 3 ? "N/A" : (target.LastMs ?? target.LastKnownMs)?.ToString("F1", CultureInfo.CurrentCulture) ?? "—";
            return Text("TargetLatency") + " · " + string.Format(CultureInfo.CurrentCulture, Text("HopDetail"), target.Sent, target.NoResponsePercent, last, target.AverageMs?.ToString("F1", CultureInfo.CurrentCulture) ?? "—") +
                (target.LastMs == null && target.LastKnownMs != null ? " · " + Text("LastKnown") : string.Empty);
        }
    }

    public string AsnDatabase
    {
        get => asnDatabase;
        set => Set(ref asnDatabase, value);
    }

    public string CityDatabase
    {
        get => cityDatabase;
        set => Set(ref cityDatabase, value);
    }

    public bool OnlineLookup
    {
        get => onlineLookup;
        set => Set(ref onlineLookup, value);
    }

    public string Message
    {
        get => message;
        private set
        {
            if (string.IsNullOrEmpty(value))
            {
                messageResourceKey = null;
                messageSuffix = string.Empty;
            }

            if (Set(ref message, value))
            {
                OnPropertyChanged(nameof(IsMessageOpen));
            }
        }
    }

    public InfoBarSeverity MessageSeverity
    {
        get => messageSeverity;
        private set => Set(ref messageSeverity, value);
    }

    public bool IsMessageOpen
    {
        get => !string.IsNullOrEmpty(message);
        set
        {
            if (!value && !string.IsNullOrEmpty(message))
            {
                Message = string.Empty;
            }
        }
    }

    public Visibility HopsEmptyVisibility => Hops.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public void ReportMessage(string text, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        messageResourceKey = null;
        messageSuffix = string.Empty;
        MessageSeverity = severity;
        Message = text;
    }

    public void ReportLocalizedMessage(string resourceKey, InfoBarSeverity severity = InfoBarSeverity.Informational, string suffix = "")
    {
        ReportMessage(Text(resourceKey) + suffix, severity);
        messageResourceKey = resourceKey;
        messageSuffix = suffix;
    }

    public void RefreshLocalization()
    {
        if (disposed)
        {
            return;
        }

        foreach (var row in Services)
        {
            row.RefreshLocalization();
        }

        foreach (var row in Hops)
        {
            row.RefreshLocalization();
        }

        if (messageResourceKey != null)
        {
            Message = Text(messageResourceKey) + messageSuffix;
        }

        if (updateStatusResourceKey != null)
        {
            UpdateStatus = Text(updateStatusResourceKey) + updateStatusSuffix;
        }

        OnPropertyChanged(nameof(Direct));
        OnPropertyChanged(nameof(Proxy));
        OnPropertyChanged(nameof(RunStatus));
        OnPropertyChanged(nameof(EvidenceNote));
        OnPropertyChanged(nameof(RouteTarget));
        OnPropertyChanged(nameof(DatabaseStatus));
        OnPropertyChanged(nameof(ServiceTimestamp));
        OnPropertyChanged(nameof(TargetLatency));
    }

    private void SetLocalizedUpdateStatus(string resourceKey, string suffix = "")
    {
        updateStatusResourceKey = resourceKey;
        updateStatusSuffix = suffix;
        UpdateStatus = Text(resourceKey) + suffix;
    }

    public static string Text(string key)
    {
        try
        {
            return ResourceLoaderInstance.ResourceLoader.GetString("NetMap_" + key);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"[NetMap] ResourceLoader failed for key: NetMap_{key}", ex);
        }
    }

    public static string LocationText(EgressIdentity? identity, GeoInfo? geography)
    {
        string code = string.IsNullOrEmpty(identity?.CountryCode) ? geography?.CountryCode ?? string.Empty : identity.CountryCode;
        if (!string.IsNullOrEmpty(geography?.CountryCode) && code != geography.CountryCode)
        {
            // Do not attach an overseas city to an observed mainland egress (or vice versa).
            geography = null;
        }

        bool chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        string countryName = code;
        if (code.Length == 2)
        {
            try
            {
                if (code == "CN")
                {
                    countryName = Text("MainlandChina");
                }
                else if (chinese)
                {
                    // Map preparation refreshes the displayed locations when the
                    // shared data is ready; a binding getter must never parse it.
                    string? name = WorldMap.FindLoadedCountry(code)?.ChineseName;
                    countryName = string.IsNullOrEmpty(name) ? code : name;
                }
                else
                {
                    countryName = new RegionInfo(code).EnglishName;
                }
            }
            catch (ArgumentException)
            {
                countryName = code;
            }
        }

        string region = geography?.Region ?? string.Empty;
        string city = geography?.City ?? string.Empty;
        if (chinese && !string.IsNullOrEmpty(identity?.Region))
        {
            region = identity.Region;
            city = identity.City;
        }

        if (region.TrimEnd('省', '市') == city.TrimEnd('省', '市'))
        {
            city = string.Empty;
        }

        string location = string.Join(" · ", new[] { countryName, region, city }.Where(part => !string.IsNullOrWhiteSpace(part)).Distinct(StringComparer.OrdinalIgnoreCase));
        if (location.Length > 0)
        {
            return location;
        }

        return !string.IsNullOrEmpty(identity?.Location) ? identity.Location : Text(geography?.LookupStatus switch
        {
            "Private" => "LocPrivate",
            "Pending" => "LocPending",
            "RateLimited" => "LocLimited",
            _ => "UnknownLocation",
        });
    }

    public static string ErrorText(ProbeError error, int? status) => error == ProbeError.Http ? "HTTP " + status : Text("Error_" + error);

    public async Task UpdateAsnAsync()
    {
        if (!CanUpdate || !pageActive || disposed)
        {
            return;
        }

        using var source = new CancellationTokenSource();
        updateCancellation = source;
        isUpdating = true;
        OnPropertyChanged(nameof(IsUpdating));
        OnPropertyChanged(nameof(CanUpdate));
        OnPropertyChanged(nameof(CanStart));
        IsDetectionOn = false;
        UpdateProgress = 0;
        SetLocalizedUpdateStatus("UpdateWorking");
        var progress = new Progress<double>(value =>
        {
            if (ReferenceEquals(updateCancellation, source) && !source.IsCancellationRequested)
            {
                UpdateProgress = value;
            }
        });
        try
        {
            await session.Completion.WaitAsync(source.Token);
            var result = await Task.Run(() => new AsnDatabaseUpdater(options).UpdateAsync(progress, source.Token));
            UpdateProgress = 100;
            SetLocalizedUpdateStatus(result.AlreadyCurrent ? "UpdateCurrent" : "UpdateDone", " · " + result.Version + "\nSHA-256: " + result.Sha256);
        }
        catch (OperationCanceledException)
        {
            SetLocalizedUpdateStatus(source.IsCancellationRequested ? "UpdateCancelled" : "UpdateTimeout");
        }
        catch (InvalidDataException ex)
        {
            string code = ex.Message is "HashUnavailable" or "HashMismatch" or "TooLarge" ? ex.Message : "InvalidData";
            SetLocalizedUpdateStatus("Update" + code);
        }
        catch (HttpRequestException)
        {
            SetLocalizedUpdateStatus("UpdateConnection");
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or MaxMind.Db.InvalidDatabaseException)
        {
            SetLocalizedUpdateStatus("UpdateInvalidData");
        }
        catch (Exception)
        {
            // Keep paths, redirect query strings and server response bodies out of the UI and logs.
            SetLocalizedUpdateStatus("UpdateFailed");
        }
        finally
        {
            updateCancellation = null;
            isUpdating = false;
            OnPropertyChanged(nameof(IsUpdating));
            OnPropertyChanged(nameof(CanUpdate));
            OnPropertyChanged(nameof(CanStart));
            OnPropertyChanged(nameof(CanAiCheck));
        }
    }

    public void CancelDataUpdate()
    {
        try
        {
            updateCancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void CancelAiCheck()
    {
        var source = aiCheckCancellation;
        aiCheckCancellation = null;
        aiCheckProgress = null;
        aiCheckClock.Stop();
        try
        {
            source?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        isAiChecking = false;
        OnPropertyChanged(nameof(IsAiChecking));
        OnPropertyChanged(nameof(CanAiCheck));
        OnPropertyChanged(nameof(Proxy));
    }

    public async Task CheckRouteWithAiAsync()
    {
        if (!CanAiCheck)
        {
            return;
        }

        if (snapshot.Hops.Count > 0)
        {
            NetMapAiService.SaveLatestMtrSnapshot(snapshot);
            mtrSnapshotFileExists = true;
        }

        if (!File.Exists(NetMapAiService.MtrTempFilePath))
        {
            ReportLocalizedMessage("AiNoMtrData", InfoBarSeverity.Warning);
            return;
        }

        using var source = new CancellationTokenSource();
        aiCheckCancellation = source;
        var token = source.Token;
        long generation = snapshot.Generation;
        aiCheckClock.Start();
        aiCheckProgress = new Progress<AiTaskProgress>(update => dispatcher.TryEnqueue(() =>
        {
            if (CanPublishAiResult(source, generation, token))
            {
                aiCheckClock.Report(update);
                OnPropertyChanged(nameof(Proxy));
            }
        }));
        Message = string.Empty;
        isAiChecking = true;
        OnPropertyChanged(nameof(IsAiChecking));
        OnPropertyChanged(nameof(CanAiCheck));
        OnPropertyChanged(nameof(Proxy));

        try
        {
            var response = await analyzeRoute(source.Token).ConfigureAwait(false);
            dispatcher.TryEnqueue(() =>
            {
                if (!CanPublishAiResult(source, generation, token))
                {
                    return;
                }

                if (response.Success)
                {
                    aiRoute = response.LineType;
                    aiRouteSummary = response.Summary;
                    aiRouteDetails = response.Details;
                    Message = string.Empty;
                }
                else
                {
                    if (response.ErrorMessage != null)
                    {
                        ReportMessage(response.ErrorMessage, InfoBarSeverity.Error);
                    }
                    else
                    {
                        ReportLocalizedMessage("AiCheckFailed", InfoBarSeverity.Error);
                    }
                }
            });
        }
        catch (OperationCanceledException)
        {
            // Stopping detection cancels the route analysis silently; the finally block
            // below restores the idle state without an error message.
        }
        catch (Exception ex)
        {
            dispatcher.TryEnqueue(() =>
            {
                if (CanPublishAiResult(source, generation, token))
                {
                    ReportLocalizedMessage("AiCheckFailed", InfoBarSeverity.Error, ": " + ex.Message);
                }
            });
        }
        finally
        {
            dispatcher.TryEnqueue(() =>
            {
                if (disposed || !ReferenceEquals(aiCheckCancellation, source))
                {
                    return;
                }

                aiCheckCancellation = null;
                aiCheckProgress = null;
                aiCheckClock.Stop();
                isAiChecking = false;
                OnPropertyChanged(nameof(IsAiChecking));
                OnPropertyChanged(nameof(CanAiCheck));
                OnPropertyChanged(nameof(AiRoute));
                OnPropertyChanged(nameof(AiRouteSummary));
                OnPropertyChanged(nameof(AiRouteDetails));
                OnPropertyChanged(nameof(Proxy));
            });
        }
    }

    private bool CanPublishAiResult(CancellationTokenSource source, long generation, CancellationToken token)
    {
        if (disposed || !IsEnabled || token.IsCancellationRequested || !ReferenceEquals(aiCheckCancellation, source))
        {
            return false;
        }

        if (generation != snapshot.Generation || generation != session.Current.Generation)
        {
            NotifyAiRouteChanged(generation, session.Current.Generation);
            return false;
        }

        return true;
    }

    private void NotifyAiRouteChanged(long previousGeneration, long currentGeneration)
    {
        ReportLocalizedMessage("AiRouteChanged", InfoBarSeverity.Warning);
        Logger.LogInfo($"NetMap AI cancelled: reason=route-generation-changed, previousGeneration={previousGeneration}, currentGeneration={currentGeneration}");
    }

    public void ApplySettings()
    {
        var draft = DraftOptions();
        if (!draft.IsValid)
        {
            ReportLocalizedMessage("InvalidProxy", InfoBarSeverity.Error);
            return;
        }

        IsDetectionOn = false;
        options = draft;
        var settings = new NetMapSettings
        {
            Properties = new NetMapProperties
            {
                AsnDatabase = new StringProperty(options.AsnDatabase),
                CityDatabase = new StringProperty(options.CityDatabase),
                OnlineLookup = new BoolProperty(options.OnlineLookup),
            },
        };
        _moduleSettingsRepository.SettingsConfig = settings;
        var outgoing = new SndModuleSettings<SndNetMapSettings>(new SndNetMapSettings { Settings = settings });
        _sendConfigMsg(JsonSerializer.Serialize(outgoing, SettingsSerializationContext.Default.SndModuleSettingsSndNetMapSettings));
        ReportLocalizedMessage("SettingsApplied", InfoBarSeverity.Success);
    }

    public void SetPageActive(bool active)
    {
        if (disposed || pageActive == active)
        {
            return;
        }

        pageActive = active;
        if (!active)
        {
            CancelDataUpdate();
        }
        else
        {
            QueueSnapshotPublication();
        }
    }

    public void RefreshEnabledState()
    {
        if (disposed)
        {
            return;
        }

        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanUpdate));
        OnPropertyChanged(nameof(CanAiCheck));
        if (!IsEnabled)
        {
            CancelDataUpdate();
            IsDetectionOn = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CancelDataUpdate();
            CancelAiCheck();
            disposed = true;
            aiCheckClock.Dispose();
            general.SettingsChanged -= OnGeneralChanged;
            session.Changed -= OnSnapshot;
            session.Dispose();
        }

        base.Dispose(disposing);
    }

    internal static string ServiceText(ServiceResult? result)
    {
        if (result == null)
        {
            return "—";
        }

        string kind = string.IsNullOrEmpty(result.Outcome) ? "Responded" : result.Outcome;
        var identity = result.ConsecutiveFailures >= 3 ? null : result.Checkpoint ?? result.LastKnownCheckpoint;
        string checkpoint = identity != null ? $"\n{identity.Ip} · {LocationText(identity, null)}" : string.Empty;
        string detail = result.Error != ProbeError.None ? ErrorText(result.Error, result.Status) : $"{Text(kind)} · HTTP {result.Status}";
        if (result.ConsecutiveFailures > 0)
        {
            detail += $" · {result.ConsecutiveFailures}/3";
        }

        if (result.LastKnownMs != null || result.LastKnownCheckpoint != null)
        {
            detail += " · " + Text("LastKnown");
        }

        return detail + (result.BodyIncomplete ? " · " + Text("BodyIncomplete") : string.Empty) + checkpoint;
    }

    private NetMapOptions DraftOptions() => new(asnDatabase.Trim(), cityDatabase.Trim(), onlineLookup);

    private void OnGeneralChanged(GeneralSettings settings) => dispatcher.TryEnqueue(RefreshEnabledState);

    private void OnSnapshot(NetMapSnapshot value)
    {
        // The session owns the latest immutable result even while its page is
        // hidden. Do not let a delayed event overwrite a newer session result.
        if (!disposed && ReferenceEquals(value, session.Current))
        {
            if (NeedsSnapshotPublication(value))
            {
                QueueSnapshotPublication();
            }
        }
    }

    private bool NeedsSnapshotPublication(NetMapSnapshot value)
    {
        var applied = Volatile.Read(ref snapshot);
        return pageActive || value.Generation != applied.Generation || value.Running != applied.Running;
    }

    private void QueueSnapshotPublication()
    {
        if (disposed || Interlocked.CompareExchange(ref snapshotPublicationQueued, 1, 0) != 0)
        {
            return;
        }

        if (!dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            var value = session.Current;
            try
            {
                if (!disposed)
                {
                    ApplySnapshot(value);
                }
            }
            finally
            {
                Interlocked.Exchange(ref snapshotPublicationQueued, 0);
                var latest = session.Current;
                if (!disposed && !ReferenceEquals(value, latest) && NeedsSnapshotPublication(latest))
                {
                    QueueSnapshotPublication();
                }
            }
        }))
        {
            Interlocked.Exchange(ref snapshotPublicationQueued, 0);
        }
    }

    private void ApplySnapshot(NetMapSnapshot value)
    {
        var previousState = snapshot;
        Volatile.Write(ref snapshot, value);
        if (previousState.Generation != value.Generation)
        {
            bool interruptedAiCheck = isAiChecking;
            CancelAiCheck();
            if (interruptedAiCheck)
            {
                NotifyAiRouteChanged(previousState.Generation, value.Generation);
            }

            aiRoute = null;
            aiRouteSummary = null;
            aiRouteDetails = null;
            NetMapAiService.DeleteLatestMtrSnapshot();
            mtrSnapshotFileExists = false;
            OnPropertyChanged(nameof(AiRoute));
            OnPropertyChanged(nameof(AiRouteSummary));
            OnPropertyChanged(nameof(AiRouteDetails));
            OnPropertyChanged(nameof(Proxy));
        }

        ShellNavigationBadges.Current.IsNetMapDetecting = IsEnabled && value.Running;
        if (!pageActive || ReferenceEquals(presentedSnapshot, value))
        {
            return;
        }

        var previous = presentedSnapshot;
        presentedSnapshot = value;
        if (previous.Direct != value.Direct || previous.Running != value.Running)
        {
            OnPropertyChanged(nameof(Direct));
        }

        if (previous.Proxy != value.Proxy || previous.Running != value.Running)
        {
            OnPropertyChanged(nameof(Proxy));
        }

        OnPropertyChanged(nameof(IsDetectionOn));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanAiCheck));
        OnPropertyChanged(nameof(RunStatus));
        OnPropertyChanged(nameof(EvidenceNote));
        OnPropertyChanged(nameof(RouteTarget));
        OnPropertyChanged(nameof(DatabaseStatus));
        if (!ReferenceEquals(previous.Services, value.Services) || previous.Running != value.Running || previous.Proxy.ConsecutiveFailures != value.Proxy.ConsecutiveFailures)
        {
            foreach (var row in Services)
            {
                row.Update(value.Services.FirstOrDefault(item => item.Name == row.Name && item.IsProxy), value.Running, value.Proxy.ConsecutiveFailures);
            }

            OnPropertyChanged(nameof(ServiceTimestamp));
        }

        if (previous.Generation != value.Generation)
        {
            Hops.Clear();
        }

        for (int i = 0; i < value.Hops.Count; i++)
        {
            if (i == Hops.Count)
            {
                Hops.Add(new NetMapHopRow(value.Hops[i].Ttl));
            }

            Hops[i].Update(value.Hops[i], value.Running);
        }

        while (Hops.Count > value.Hops.Count)
        {
            Hops.RemoveAt(Hops.Count - 1);
        }

        OnPropertyChanged(nameof(HopsEmptyVisibility));
        OnPropertyChanged(nameof(TargetLatency));
        OnPropertyChanged(nameof(TargetHealth));
        MapChanged?.Invoke();
    }
}
