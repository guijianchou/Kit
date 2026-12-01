using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Contract;
using Kit.Settings.UI;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.ViewModels;
using Kit.Settings.UI.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using NetMapLib;
using Windows.Graphics.Imaging;
using Windows.Storage;

internal static class NetMapPageSmoke
{
    [DllImport("Microsoft.WindowsAppRuntime.dll", ExactSpelling = true)]
    private static extern int WindowsAppRuntime_EnsureIsLoaded();

    private static readonly string Output = Environment.GetEnvironmentVariable("KIT_NETMAP_TEST_OUTPUT");
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [STAThread]
    private static void Main()
    {
        Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);
        WindowsAppRuntime_EnsureIsLoaded();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            File.AppendAllText(Path.Combine(Output, "page-smoke.log"), "AppDomain Unhandled: " + e.ExceptionObject?.ToString() + "\n");
        };
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            var app = new App();
            app.UnhandledException += (s, e) =>
            {
                File.AppendAllText(Path.Combine(Output, "page-smoke.log"), "App Unhandled: " + e.Message + "\n" + e.Exception?.ToString() + "\n");
            };
            DispatcherQueue.GetForCurrentThread().TryEnqueue(async () =>
            {
                try
                {
                    await Task.Delay(1200);
                    await Run();
                    File.AppendAllText(Path.Combine(Output, "page-smoke.log"), "PASS\n");
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    File.AppendAllText(Path.Combine(Output, "page-smoke.log"), ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
                    Environment.Exit(1);
                }
            });
        });
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        File.AppendAllText(Path.Combine(Output, "page-smoke.log"), message + "\n");
    }

    private static string GetButtonText(Button btn)
    {
        if (btn == null) return string.Empty;
        if (btn.Content is string s) return s;
        if (btn.Content is Panel panel)
        {
            var tb = panel.Children.OfType<TextBlock>().FirstOrDefault();
            if (tb != null) return tb.Text;
        }
        return Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(btn) ?? string.Empty;
    }

    private static async Task Run()
    {
        var repository = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default);
        repository.StopWatching();
        repository.SettingsConfig = new GeneralSettings();
        ShellPage.SetDefaultSndMessageCallback(_ => { });
        NavigationService.Navigate(typeof(NetMapPage));
        await Task.Delay(300);
        var page = (NetMapPage)NavigationService.Frame.Content;
        var vm = page.ViewModel;
        var window = App.GetSettingsWindow();
        bool lifecycleOnly = Environment.GetEnvironmentVariable("KIT_NETMAP_TEST_LIFECYCLE_ONLY") == "1";
        bool chinese = System.Globalization.CultureInfo.CurrentUICulture.Name == "zh-CN";
        var start = (Button)page.FindName("StartButton");
        var stop = (Button)page.FindName("StopButton");
        var updateAsn = (Button)page.FindName("UpdateAsnButton");
        if (!lifecycleOnly)
        {
            Require(GetButtonText(start) == (chinese ? "开始" : "Start") && GetButtonText(stop) == (chinese ? "停止" : "Stop"), "Start/Stop follow Kit language: " + System.Globalization.CultureInfo.CurrentUICulture.Name);
            Require(vm.Direct.Title == (chinese ? "直连" : "Direct") && vm.Proxy.Title == (chinese ? "代理" : "Proxy"), "Dynamic egress labels follow Kit language.");
            var enabledSwitch = (ToggleSwitch)page.FindName("EnableSwitch");
            Require((string)enabledSwitch.OnContent == (chinese ? "启用" : "On"), "Module switch text follows Kit language rather than Windows language.");
            Require(GetButtonText(updateAsn) == (chinese ? "下载 / 更新 ASN 库" : "Download / update ASN"), "ASN download action follows Kit language.");
            Require(page.FindName("UpdateMapButton") == null, "Map remains embedded without a download action.");
            var world = (Microsoft.UI.Xaml.Shapes.Path)page.FindName("WorldOutline");
            for (int attempt = 0; attempt < 200 && world.Data is not PathGeometry; attempt++) await Task.Delay(25);
            Require(world.Data is PathGeometry geometry && geometry.Figures.Count > 170, "Offline map loads while module is disabled.");
        }
        Require(!vm.IsEnabled && !vm.IsDetectionOn, "New module and detection default off.");

        // Replace only the test instance's transport before enabling detection.
        var session = (NetMapSession)typeof(NetMapViewModel).GetField("session", PrivateInstance).GetValue(vm);
        typeof(NetMapSession).GetField("directInterval", PrivateInstance).SetValue(session, TimeSpan.FromMilliseconds(25));
        typeof(NetMapSession).GetField("proxyInterval", PrivateInstance).SetValue(session, TimeSpan.FromMilliseconds(25));
        typeof(NetMapSession).GetField("observe", PrivateInstance).SetValue(session,
            new Func<bool, NetMapOptions, CancellationToken, Task<IdentityResult>>(async (_, _, token) =>
            {
                await Task.Delay(25, token);
                return new IdentityResult(null, ProbeError.Timeout, DateTimeOffset.Now, "Direct");
            }));
        vm.IsEnabled = true;
        ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(start)).Invoke();
        await Task.Delay(100);
        Require(vm.IsDetectionOn && !start.IsEnabled && stop.IsEnabled, "Start begins detection and updates button states.");
        ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(stop)).Invoke();
        await Task.Delay(100);
        Require(!vm.IsDetectionOn && start.IsEnabled && !stop.IsEnabled, "Stop cancels detection and restores Start.");
        vm.IsDetectionOn = true;

        var minimizedSession = session.Completion;
        var minimizedToken = ((CancellationTokenSource)typeof(NetMapSession).GetField("cancellation", PrivateInstance).GetValue(session)).Token;
        for (int cycle = 0; cycle < 3; cycle++)
        {
            var previousDirect = vm.Snapshot.Direct.Latest;
            var previousProxy = vm.Snapshot.Proxy.Latest;
            ((OverlappedPresenter)window.AppWindow.Presenter).Minimize();
            await Task.Delay(250);
            Require(vm.IsDetectionOn && !minimizedToken.IsCancellationRequested && !minimizedSession.IsCompleted, "Minimizing preserves the running session: " + cycle);
            Require(vm.Snapshot.Direct.Latest != null && vm.Snapshot.Direct.Latest != previousDirect &&
                vm.Snapshot.Proxy.Latest != null && vm.Snapshot.Proxy.Latest != previousProxy, "Both probes keep publishing fresh results while minimized: " + cycle);
            ((OverlappedPresenter)window.AppWindow.Presenter).Restore();
            await Task.Delay(200);
            Require(vm.IsDetectionOn && ReferenceEquals(minimizedSession, session.Completion) && !start.IsEnabled && stop.IsEnabled, "Restoring preserves the same session and running controls: " + cycle);
        }
        window.AppWindow.Hide();
        await Task.Delay(250);
        Require(vm.IsDetectionOn && !minimizedToken.IsCancellationRequested && ReferenceEquals(minimizedSession, session.Completion),
            "Hiding pauses presentation and preserves the running detection session.");
        window.AppWindow.Show();
        await Task.Delay(200);

        vm.IsDetectionOn = true;
        repository.SettingsConfig.Enabled.NetMap = false;
        repository.NotifySettingsChanged();
        await Task.Delay(200);
        Require(!vm.IsDetectionOn, "Runner enabled-state reply stops detection.");
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));
        var observation = new TaskCompletionSource<IdentityResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        typeof(NetMapSession).GetField("observe", PrivateInstance).SetValue(session,
            new Func<bool, NetMapOptions, CancellationToken, Task<IdentityResult>>((_, _, token) => observation.Task.WaitAsync(token)));
        var backgroundResult = new IdentityResult(null, ProbeError.Timeout, DateTimeOffset.Now, "Direct");
        vm.IsEnabled = true;
        vm.IsDetectionOn = true;
        var runningSession = session.Completion;
        var runningToken = ((CancellationTokenSource)typeof(NetMapSession).GetField("cancellation", PrivateInstance).GetValue(session)).Token;
        foreach (var destination in new[] { typeof(AwakePage), typeof(DashboardPage), typeof(AwakePage) })
        {
            NavigationService.Navigate(destination);
            Require(vm.IsDetectionOn && !runningToken.IsCancellationRequested, "Navigation preserves detection immediately.");
            for (int attempt = 0; attempt < 40 && page.IsLoaded; attempt++) await Task.Delay(50);
            Require(!page.IsLoaded && vm.IsDetectionOn && !runningSession.IsCompleted && !runningToken.IsCancellationRequested, "Detection survives unloading the cached page.");
            observation.TrySetResult(backgroundResult);
            for (int attempt = 0; attempt < 40 && (vm.Snapshot.Direct.Latest != backgroundResult || vm.Snapshot.Proxy.Latest != backgroundResult); attempt++) await Task.Delay(50);
            Require(vm.Snapshot.Direct.Latest == backgroundResult && vm.Snapshot.Proxy.Latest == backgroundResult, "Both probes publish results while another page is active.");
            ((OverlappedPresenter)window.AppWindow.Presenter).Minimize();
            await Task.Delay(150);
            Require(vm.IsDetectionOn && !runningToken.IsCancellationRequested && !runningSession.IsCompleted, "Minimizing while another page is active preserves detection.");
            ((OverlappedPresenter)window.AppWindow.Presenter).Restore();
            await Task.Delay(150);
            NavigationService.Navigate(typeof(NetMapPage));
            for (int attempt = 0; attempt < 40 && !(bool)typeof(NetMapViewModel).GetField("pageActive", PrivateInstance).GetValue(vm); attempt++) await Task.Delay(50);
            Require(ReferenceEquals(page, NavigationService.Frame.Content) && (bool)typeof(NetMapViewModel).GetField("pageActive", PrivateInstance).GetValue(vm), "Cached page becomes active after the navigation transition.");
            Require(vm.IsDetectionOn && ReferenceEquals(runningSession, session.Completion) && !start.IsEnabled && stop.IsEnabled, "Returning preserves the same running session and button states.");
        }

        foreach (string action in new[] { "hide", "disable" })
        {
            NavigationService.Navigate(typeof(AwakePage));
            for (int attempt = 0; attempt < 40 && page.IsLoaded; attempt++) await Task.Delay(50);
            Require(!page.IsLoaded && vm.IsDetectionOn, "Cached-page stop check starts with detection running: " + action);
            var completion = session.Completion;
            if (action == "hide") window.AppWindow.Hide();
            else
            {
                repository.SettingsConfig.Enabled.NetMap = false;
                repository.NotifySettingsChanged();
            }
            await Task.Delay(250);
            Require(vm.IsDetectionOn == (action == "hide"), "Cached page preserves hidden work and stops disabled work: " + action + ".");
            if (action == "disable") await completion.WaitAsync(TimeSpan.FromSeconds(2));
            if (action == "hide") window.AppWindow.Show();
            else vm.IsEnabled = true;
            NavigationService.Navigate(typeof(NetMapPage));
            for (int attempt = 0; attempt < 40 && !(bool)typeof(NetMapViewModel).GetField("pageActive", PrivateInstance).GetValue(vm); attempt++) await Task.Delay(50);
            Require(vm.IsDetectionOn == (action == "hide"), "Returning preserves the existing running or stopped state: " + action);
            vm.IsDetectionOn = true;
        }
        vm.IsDetectionOn = false;
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        // Hold session teardown so the real update command can be cancelled before any HTTP request.
        var blockedCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        typeof(NetMapSession).GetField("completion", PrivateInstance).SetValue(session, blockedCompletion.Task);
        var cancelledUpdate = vm.UpdateAsnAsync();
        await Task.Delay(50);
        Require(vm.IsUpdating && !vm.CanStart && !updateAsn.IsEnabled, "ASN update blocks detection and duplicate downloads.");
        vm.CancelDataUpdate();
        await cancelledUpdate;
        Require(!vm.IsUpdating && vm.CanStart && vm.UpdateStatus == NetMapViewModel.Text("UpdateCancelled"), "Cancelling ASN update restores controls.");
        var hiddenUpdate = vm.UpdateAsnAsync();
        vm.SetPageActive(false);
        await hiddenUpdate;
        Require(!vm.IsUpdating && vm.UpdateStatus == NetMapViewModel.Text("UpdateCancelled"), "Page deactivation cancels ASN update.");
        blockedCompletion.SetResult();
        vm.SetPageActive(true);

        if (lifecycleOnly)
        {
            vm.IsDetectionOn = true;
            NavigationService.Navigate(typeof(AwakePage));
            for (int attempt = 0; attempt < 40 && page.IsLoaded; attempt++) await Task.Delay(50);
            Require(!page.IsLoaded && vm.IsDetectionOn, "Close check starts with detection running on a cached page.");
            // Exercise the ordinary tray close first, then the Runner shutdown path.
            typeof(MainWindow).GetProperty("FlushPendingSettingsAsync", PrivateInstance).SetValue(window, null);
            typeof(MainWindow).GetProperty("KeepAliveForBackgroundWork", PrivateInstance).SetValue(window, null);
            typeof(MainWindow).GetProperty("RetainForTray", PrivateInstance).SetValue(window, true);
            window.Close();
            Require(session.Current.Running && !(bool)typeof(NetMapViewModel).GetField("disposed", PrivateInstance).GetValue(vm),
                "Closing Settings to the tray preserves the user's running NetMap session.");
            typeof(MainWindow).GetMethod("CloseForShutdown", PrivateInstance).Invoke(window, null);
            Require(!session.Current.Running && (bool)typeof(NetMapViewModel).GetField("disposed", PrivateInstance).GetValue(vm) &&
                !(bool)typeof(NetMapPage).GetField("windowSubscribed", PrivateInstance).GetValue(page), "Runner shutdown from another page stops and disposes NetMap and removes window subscriptions.");
            return;
        }

        // Render realistic, explicitly synthetic state without invoking a probe.
        var now = DateTimeOffset.Now;
        var direct = new IdentityResult(new("192.0.2.16", "CN", "中国大陆", Region: "江苏省", City: "南京市"), ProbeError.None, now, "Direct");
        var proxy = new IdentityResult(new("198.51.100.27", "JP", "日本 · JP"), ProbeError.None, now, "SystemProxy");
        var directGeo = new GeoInfo(64496, "Example network", chinese ? "南京" : "Nanjing", "CN", 32.06, 118.78, LookupStatus: "Ready", Source: "MMDB", Region: chinese ? "江苏省" : "Jiangsu");
        var proxyGeo = new GeoInfo(64497, "Example proxy", chinese ? "东京" : "Tokyo", "JP", 35.7, 139.7, LookupStatus: "Ready", Source: "ipwho.is");
        var hops = new[]
        {
            new HopResult(1, "10.0.0.1", 20, 20, 1, 1, false, new GeoInfo(LookupStatus: "Private")),
            new HopResult(2, "192.0.2.20", 20, 19, null, 8, false, directGeo, ConsecutiveFailures: 1, LastKnownMs: 8),
            new HopResult(3, "192.0.2.30", 20, 18, 90.1, 29, false, new GeoInfo(64496, "Example transit", "", "", 38, 125, LookupStatus: "Ready", Source: "ipwho.is")),
            new HopResult(4, "198.51.100.27", 20, 19, 45, 44, true, proxyGeo),
        };
        var fixture = new NetMapSnapshot(true, 1, new(direct, direct, directGeo), new(proxy, proxy, proxyGeo),
            new[] { new ServiceResult("Claude", true, ProbeError.None, 200, now, "TraceResponded", 45, Checkpoint: new("198.51.100.66", "SG", "SG")), new ServiceResult("ChatGPT", true, ProbeError.None, 200, now, "TraceResponded", 180, Checkpoint: new("198.51.100.88", "JP", "JP")), new ServiceResult("Gemini", true, ProbeError.None, 403, now, "BrowserCheck", 30), new ServiceResult("Google", true, ProbeError.Timeout, null, now, ConsecutiveFailures: 3) }, hops);
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, fixture);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { fixture });
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 900));
        ((FrameworkElement)window.Content).RequestedTheme = ElementTheme.Light;
        await Task.Delay(250);
        await VerifyAiResultLifecycle(page, session, fixture);
        await VerifySnapshotCoalescing(page, session, fixture);
        Require(vm.Direct.Ip == "192.0.2.16" && vm.Proxy.Ip == "198.51.100.27", "Synthetic dual-egress results remain visible.");
        Require(vm.Direct.Asn.Contains("AS64496") && vm.Proxy.Asn.Contains("AS64497"), "Local and online ASN results are displayed.");
        Require(vm.Direct.Location.StartsWith(chinese ? "中国大陆" : "Mainland China") && vm.Proxy.Location.StartsWith(chinese ? "日本" : "Japan"), "Country names follow Kit language independently of Windows language.");
        Require(vm.Direct.Location.Contains(chinese ? "江苏省" : "Jiangsu") && vm.Direct.Location.Contains(chinese ? "南京市" : "Nanjing"), "Egress card preserves province and city.");
        Require(vm.Hops[1].Location.Contains(chinese ? "江苏省" : "Jiangsu") && vm.Hops[1].Location.Contains(chinese ? "南京" : "Nanjing"), "MTR location shows the region and city associated with each IP.");
        Require(vm.Hops[0].Location == NetMapViewModel.Text("LocPrivate"), "Private routers are not assigned a public city.");
        Require(!NetMapViewModel.LocationText(direct.Identity, new GeoInfo(City: "Seattle", CountryCode: "US")).Contains("Seattle"), "Conflicting country data cannot relabel a mainland egress abroad.");
        Require(vm.Hops.Count == 4 && vm.Hops[2].Loss == "10.0%" && vm.Hops[2].Last == "90.1" && vm.Hops[2].Rtt == "29.0", "MTR exposes per-hop loss, recent RTT and average RTT.");
        var mapLines = ((Canvas)page.FindName("MapLines")).Children.OfType<Microsoft.UI.Xaml.Shapes.Polyline>().ToArray();
        Require(mapLines.Count(line => (string)line.Tag == "Observed") == 2 && mapLines.Any(line => (string)line.Tag == "Approximate"), "Route includes observed links and a dashed gap from the local egress.");
        Require(vm.TargetLatency.Contains("45.0") && vm.TargetLatency.Contains("44.0"), "Target latency remains visible without hover.");
        Require(vm.Services[1].Proxy.Contains(NetMapViewModel.Text("TraceResponded")) && vm.Services[1].Proxy.Contains("198.51.100.88"), "ChatGPT displays the validated checkpoint and its own egress IP.");
        Require(vm.Services[0].Proxy.Contains(NetMapViewModel.Text("TraceResponded")) && vm.Services[0].Proxy.Contains("198.51.100.66") && vm.Services[0].Endpoint == "https://api.anthropic.com/cdn-cgi/trace", "Claude uses its own trace checkpoint and egress identity.");
        Require(typeof(NetMapServiceRow).GetProperty("Direct") == null && vm.Services[2].Endpoint == "https://gemini.google.com/", "Service rows contain only Proxy results and retain the Gemini website.");
        Require(vm.Services.Count == 4 && vm.Services[3].Endpoint == "https://www.google.com/", "Google is included as the fourth Proxy website check.");
        Require(vm.Services[0].Health == ProbeHealth.Good && vm.Services[1].Health == ProbeHealth.Warning && vm.Services[2].Health == ProbeHealth.Warning && vm.Services[3].Health == ProbeHealth.Error && vm.Services[3].Latency == "N/A", "Service lights distinguish fast, slow, challenge and failed results.");
        Require(vm.Direct.Health == ProbeHealth.Good && vm.Proxy.Health == ProbeHealth.Good && vm.TargetHealth == ProbeHealth.Good, "Successful egress IPs and low target RTT use green.");
        var statusStyles = (ResourceDictionary)page.Resources["NetMapHealthStyles"];
        Require(ReferenceEquals(((Microsoft.UI.Xaml.Shapes.Ellipse)page.FindName("TargetStatusLight")).Style, statusStyles["GoodDot"]), "The target indicator is bound to the measured status.");
        foreach (double milliseconds in new[] { 75.0, 75.1 })
        {
            var boundary = fixture with { Hops = hops.Select(hop => hop.Reached ? hop with { LastMs = milliseconds } : hop).ToArray() };
            typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, boundary);
            typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { boundary });
            Require(vm.TargetHealth == (milliseconds == 75 ? ProbeHealth.Good : ProbeHealth.Warning), "Target RTT applies the inclusive 75 ms boundary: " + milliseconds);
        }

        var timeout = new IdentityResult(null, ProbeError.Timeout, now, "Explicit");
        var unavailable = fixture with { Direct = new(timeout, null, null, 3), Proxy = new(timeout, null, null, 3), Services = Array.Empty<ServiceResult>(), Hops = Array.Empty<HopResult>() };
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, unavailable);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { unavailable });
        await Task.Delay(100);
        Require(vm.Direct.Ip == "N/A" && vm.Proxy.Ip == "N/A" && vm.Direct.Asn == "N/A" && vm.TargetLatency.Contains("N/A") && vm.Services.All(row => row.Latency == "N/A"), "Three failures replace unavailable identities and live values with N/A.");
        Require(vm.Direct.Health == ProbeHealth.Error && vm.Proxy.Health == ProbeHealth.Error && vm.TargetHealth == ProbeHealth.Error, "Failed identities and target RTT use red.");
        await Capture(page, "netmap-winui-status-failures.png");
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, fixture);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { fixture });
        await Task.Delay(100);
        Require(vm.Direct.Health == ProbeHealth.Good && vm.Direct.Ip == "192.0.2.16", "A successful observation restores the IP and green state.");
        var detectionCard = (FrameworkElement)page.FindName("HeroTelemetryBar") ?? (FrameworkElement)page.FindName("DetectionCard");
        var directCard = (FrameworkElement)page.FindName("DirectCard");
        Require(detectionCard.ActualHeight <= 64, "Detection toolbar stays within 64 DIPs: " + detectionCard.ActualHeight);
        Require(directCard.ActualHeight <= 215, "Egress card stays within 215 DIPs: " + directCard.ActualHeight);
        var mapView = (FrameworkElement)page.FindName("MapView");
        var routePanel = (FrameworkElement)page.FindName("RoutePanel");
        await CheckMapLayout(page, "regular");
        await Capture(page, "netmap-winui-light.png");
        ((FrameworkElement)window.Content).RequestedTheme = ElementTheme.Dark;
        await Task.Delay(200);
        await Capture(page, "netmap-winui-dark.png");
        ((FrameworkElement)page.FindName("ServicesCard")).StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 0 });
        await Task.Delay(200);
        await Capture(page, "netmap-winui-services.png");
        (FindChild<ScrollViewer>(page) ?? (ScrollViewer)page.Content).ChangeView(null, 0, null, true);
        await Task.Delay(100);

        // China -> US west/central -> Singapore must stay connected across the Pacific.
        var singapore = new IdentityResult(new("198.51.100.90", "SG", "Singapore"), ProbeError.None, now, "SystemProxy");
        var singaporeGeo = new GeoInfo(64497, "Example proxy", "Singapore", "SG", 1.35, 103.82, LookupStatus: "Ready", Source: "MMDB");
        var pacificHops = new[]
        {
            new HopResult(1, "192.168.50.1", 12, 12, 1, 2, false, new GeoInfo(LookupStatus: "Private")),
            new HopResult(2, "192.0.2.22", 12, 11, 40, 38, false, directGeo),
            new HopResult(3, "192.0.2.33", 12, 10, 155, 148, false, new GeoInfo(City: "Los Angeles", CountryCode: "US", Latitude: 34.05, Longitude: -118.24)),
            new HopResult(4, "192.0.2.44", 12, 11, 180, 172, false, new GeoInfo(City: "Dallas", CountryCode: "US", Latitude: 32.78, Longitude: -96.80)),
            new HopResult(5, "198.51.100.90", 12, 10, 255.2, 240.6, true, singaporeGeo),
        };
        var pacific = fixture with { Proxy = new(singapore, singapore, singaporeGeo), Hops = pacificHops };
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, pacific);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { pacific });
        await Task.Delay(150);
        var pacificLines = ((Canvas)page.FindName("MapLines")).Children.OfType<Microsoft.UI.Xaml.Shapes.Polyline>().ToArray();
        var observedPacificLines = pacificLines.Where(line => (string)line.Tag == "Observed").ToArray();
        Require(observedPacificLines.Length == 3, "China-US-Singapore uses one continuous segment per located hop, without date-line splitting.");
        Require(pacificLines.SelectMany(line => line.Points).All(point => point.X >= 24 && point.X <= mapView.ActualWidth - 24 && point.Y >= 24 && point.Y <= mapView.ActualHeight - 24), "All Pacific route endpoints remain inside the actual viewport with marker padding.");
        Require(observedPacificLines.Zip(observedPacificLines.Skip(1), (first, next) => first.Points[1] == next.Points[0]).All(connected => connected), "Successive Pacific route segments share the exact same endpoint.");
        double chinaX = observedPacificLines[0].Points[0].X;
        double usX = observedPacificLines[0].Points[1].X;
        Require(chinaX < usX && usX - chinaX < mapView.ActualWidth - 48, "The Pacific-centered map places China west of the US without crossing the canvas edges.");
        await Capture(page, "netmap-winui-pacific-dark.png");
        ((FrameworkElement)window.Content).RequestedTheme = ElementTheme.Light;
        await Task.Delay(150);
        await Capture(page, "netmap-winui-pacific-light.png");

        // Close points on either side of +/-180 must remain close after projection.
        var dateline = pacific with
        {
            Direct = new(),
            Proxy = new(),
            Hops = new[]
            {
                new HopResult(1, "192.0.2.1", 1, 1, 20, 20, false, new GeoInfo(Latitude: 10, Longitude: 179)),
                new HopResult(2, "192.0.2.2", 1, 1, 25, 25, false, new GeoInfo(Latitude: 11, Longitude: -179)),
            },
        };
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, dateline);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { dateline });
        var datelineLines = ((Canvas)page.FindName("MapLines")).Children.OfType<Microsoft.UI.Xaml.Shapes.Polyline>().ToArray();
        Require(datelineLines.Length == 1 && Math.Abs(datelineLines[0].Points[1].X - datelineLines[0].Points[0].X) < 30, "Nearby +179/-179 degree hops stay adjacent in one visible segment.");
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, fixture);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { fixture });
        ((FrameworkElement)window.Content).RequestedTheme = ElementTheme.Dark;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 1000));
        await Task.Delay(250);
        var proxyCard = (ContentControl)page.FindName("ProxyCard");
        Require(Grid.GetRow(proxyCard) == 1, "Narrow page stacks egress cards.");
        var egressGrid = (Grid)page.FindName("EgressGrid");
        Require(Math.Abs(directCard.ActualWidth - egressGrid.ActualWidth) < 1 && Math.Abs(proxyCard.ActualWidth - egressGrid.ActualWidth) < 1, "Stacked cards use the full available width.");
        Require(Grid.GetRow(routePanel) == 1, "Narrow windows place the MTR table below the full-width map.");
        var narrowLines = ((Canvas)page.FindName("MapLines")).Children.OfType<Microsoft.UI.Xaml.Shapes.Polyline>().ToArray();
        Require(narrowLines.SelectMany(line => line.Points).All(point => point.X >= 24 && point.X <= mapView.ActualWidth - 24 && point.Y >= 24 && point.Y <= mapView.ActualHeight - 24),
            "Resizing refits the existing route to the actual map viewport without another network snapshot.");
        var markerLayer = (Canvas)page.FindName("MapPoints");
        Require(markerLayer.Children.OfType<Grid>().All(marker => marker.Width >= 12 && marker.Width <= 30),
            "Markers retain readable DIP sizes independently of map zoom and window width.");
        await CheckMapLayout(page, "narrow");
        await Capture(page, "netmap-winui-narrow.png");
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 900));
        var hopList = (ListView)page.FindName("HopList");
        var longHops = Enumerable.Range(1, 24).Select(ttl => new HopResult(ttl, "192.0.2." + ttl, 20, 18, ttl * 2, ttl * 1.5, false)).ToArray();
        var longFixture = fixture with { Hops = longHops };
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, longFixture);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { longFixture });
        await Task.Delay(200);
        hopList.SelectedIndex = 18;
        hopList.ScrollIntoView(vm.Hops[18]);
        await Task.Delay(200);
        Require(((FrameworkElement)hopList.ContainerFromIndex(18)).ActualHeight <= 36, "Compact MTR rows retain room for two location lines without the old vertical spacing.");
        var innerScroll = FindChild<ScrollViewer>(hopList);
        Require(innerScroll != null && innerScroll.VerticalOffset > 0, "MTR list can scroll beyond the first five rows.");
        double innerOffset = innerScroll.VerticalOffset;
        var stableSource = hopList.ItemsSource;
        var stableRow = vm.Hops[18];
        var stableLine = ((Canvas)page.FindName("MapLines")).Children.FirstOrDefault();
        for (int sample = 0; sample < 12; sample++)
        {
            var update = longFixture with { Hops = longHops.Select(hop => hop with { Sent = 21 + sample, LastMs = hop.Ttl + sample }).ToArray() };
            typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, update);
            typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { update });
            await Task.Delay(15);
        }

        Require(ReferenceEquals(stableSource, hopList.ItemsSource) && ReferenceEquals(stableRow, vm.Hops[18]), "Sampling preserves the ItemsSource and existing row objects.");
        Require(hopList.SelectedIndex == 18 && Math.Abs(innerScroll.VerticalOffset - innerOffset) < 1, "Sampling preserves selection and the lower scroll position.");
        Require(ReferenceEquals(stableLine, ((Canvas)page.FindName("MapLines")).Children.FirstOrDefault()), "RTT-only updates do not rebuild the map.");
        var locatedFixture = vm.Snapshot with { Hops = vm.Snapshot.Hops.Select(hop => hop.Ttl == 19 ? hop with { Geography = directGeo } : hop).ToArray() };
        typeof(NetMapSession).GetField("current", PrivateInstance).SetValue(session, locatedFixture);
        typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance).Invoke(vm, new object[] { locatedFixture });
        await Task.Delay(100);
        Require(ReferenceEquals(stableRow, vm.Hops[18]) && vm.Hops[18].Location.Contains(chinese ? "南京" : "Nanjing") && Math.Abs(innerScroll.VerticalOffset - innerOffset) < 1, "Delayed location enrichment updates the existing row without moving the scroll position.");
        await Capture(page, "netmap-winui-scrolled-mtr.png");
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 900));
        ((CommunityToolkit.WinUI.Controls.SettingsExpander)page.FindName("SettingsExpander")).IsExpanded = true;
        await Task.Delay(250);
        (FindChild<ScrollViewer>(page) ?? (ScrollViewer)page.Content).ChangeView(null, double.MaxValue, null, true);
        await Task.Delay(250);
        Require(updateAsn.ActualWidth > 0 && updateAsn.ActualWidth < page.ActualWidth, "ASN update action fits the expanded settings panel.");
        await Capture(page, "netmap-winui-asn-update.png");
        Require(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Settings", "Icons", "NetMap.png")), "NetMap navigation icon is deployed.");
        Require(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Settings", "NetMapLogo.png")), "NetMap colored logo is deployed.");
        vm.Dispose();
    }

    private static async Task VerifySnapshotCoalescing(NetMapPage page, NetMapSession session, NetMapSnapshot fixture)
    {
        var vm = page.ViewModel;
        var current = typeof(NetMapSession).GetField("current", PrivateInstance);
        var receive = typeof(NetMapViewModel).GetMethod("OnSnapshot", PrivateInstance);
        var queued = typeof(NetMapViewModel).GetField("snapshotPublicationQueued", PrivateInstance);
        var analyzer = typeof(NetMapViewModel).GetField("analyzeRoute", PrivateInstance);
        var originalAnalyzer = analyzer.GetValue(vm);
        int renders = 0;
        void Rendered() => renders++;
        void Publish(NetMapSnapshot value)
        {
            current.SetValue(session, value);
            receive.Invoke(vm, new object[] { value });
        }

        await Task.Delay(50);
        vm.MapChanged += Rendered;
        try
        {
            vm.SetPageActive(false);
            var rows = vm.Hops.ToArray();
            var last = rows.Select(row => row.Last).ToArray();
            var latest = fixture;
            for (int i = 0; i < 100; i++)
            {
                latest = fixture with { Hops = fixture.Hops.Select(hop => hop with { LastMs = i + 1000 }).ToArray() };
                Publish(latest);
            }

            await Task.Delay(100);
            Require(ReferenceEquals(vm.Snapshot, latest) && renders == 0 && (int)queued.GetValue(vm) == 0,
                "Hidden snapshot bursts retain the latest result without queuing presentation work.");
            Require(vm.Hops.SequenceEqual(rows) && vm.Hops.Select(row => row.Last).SequenceEqual(last),
                "Hidden updates keep displayed hop rows untouched.");
            vm.SetPageActive(true);
            for (int attempt = 0; attempt < 80 && renders == 0; attempt++) await Task.Delay(25);
            Require(renders == 1 && vm.Hops[0].Last == latest.Hops[0].LastMs.Value.ToString("F1", System.Globalization.CultureInfo.CurrentCulture),
                "Reactivation applies only the latest hidden result once.");

            renders = 0;
            for (int i = 0; i < 100; i++)
            {
                latest = fixture with { Hops = fixture.Hops.Select(hop => hop with { LastMs = i + 2000 }).ToArray() };
                Publish(latest);
            }

            Require((int)queued.GetValue(vm) == 1 && renders == 0, "A visible burst has one deferred publication.");
            for (int attempt = 0; attempt < 80 && renders == 0; attempt++) await Task.Delay(25);
            Require(renders == 1 && ReferenceEquals(vm.Snapshot, latest), "The deferred publication coalesces the visible burst.");

            CancellationToken aiToken = default;
            var unfinished = new TaskCompletionSource<NetMapAiAnalysisResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            analyzer.SetValue(vm, new Func<CancellationToken, Task<NetMapAiAnalysisResponse>>(token =>
            {
                aiToken = token;
                return unfinished.Task.WaitAsync(token);
            }));
            var ai = vm.CheckRouteWithAiAsync();
            Require(vm.IsAiChecking, "The hidden-generation test starts a route analysis.");
            vm.SetPageActive(false);
            renders = 0;
            Publish(latest with { Generation = latest.Generation + 1, Hops = Array.Empty<HopResult>() });
            for (int attempt = 0; attempt < 80 && !aiToken.IsCancellationRequested; attempt++) await Task.Delay(25);
            await ai.WaitAsync(TimeSpan.FromSeconds(2));
            Require(aiToken.IsCancellationRequested && !vm.IsAiChecking && renders == 0,
                "A hidden route-generation change still cancels stale AI without presenting the page.");
        }
        finally
        {
            vm.MapChanged -= Rendered;
            analyzer.SetValue(vm, originalAnalyzer);
            Publish(fixture);
            vm.SetPageActive(true);
            for (int attempt = 0; attempt < 80 && (int)queued.GetValue(vm) != 0; attempt++) await Task.Delay(25);
            vm.ReportMessage(string.Empty);
        }
    }

    private static async Task VerifyAiResultLifecycle(NetMapPage page, NetMapSession session, NetMapSnapshot fixture)
    {
        var vm = page.ViewModel;
        var analyzerField = typeof(NetMapViewModel).GetField("analyzeRoute", PrivateInstance);
        var originalAnalyzer = analyzerField.GetValue(vm);
        var currentField = typeof(NetMapSession).GetField("current", PrivateInstance);
        var applySnapshot = typeof(NetMapViewModel).GetMethod("ApplySnapshot", PrivateInstance);
        var messageProperty = typeof(NetMapViewModel).GetProperty("Message");
        var button = (Button)page.FindName("AiCheckButton");
        var notice = FindChild<InfoBar>(page);
        var proxyCard = (FrameworkElement)page.FindName("ProxyCard");
        var directCard = (FrameworkElement)page.FindName("DirectCard");
        var mapCard = (FrameworkElement)page.FindName("MapCard");
        var baseline = (Proxy: proxyCard.ActualHeight, Direct: directCard.ActualHeight,
            MapY: mapCard.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y);
        async Task CheckLayout(string state)
        {
            await Task.Delay(250);
            var mapY = mapCard.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y;
            File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
                $"AI {state}: Proxy={baseline.Proxy:F1}->{proxyCard.ActualHeight:F1}; Direct={baseline.Direct:F1}->{directCard.ActualHeight:F1}; MapY={baseline.MapY:F1}->{mapY:F1}.\n");
            await Capture(page, "netmap-ai-" + state + ".png");
            Require(Math.Abs(proxyCard.ActualHeight - baseline.Proxy) < 1 &&
                Math.Abs(directCard.ActualHeight - baseline.Direct) < 1 && Math.Abs(mapY - baseline.MapY) < 1,
                "AI " + state + " preserves both egress card heights and the map position.");
            var ip = FindNamed(proxyCard, "EgressIpText");
            var ai = FindNamed(proxyCard, "AiRouteInline");
            Require(ip != null && ai != null && ai.Visibility == Visibility.Visible && ip.ActualWidth > 60,
                "Proxy keeps a usable IP field beside visible AI analysis.");
            var ipOrigin = ip.TransformToVisual(proxyCard).TransformPoint(new Windows.Foundation.Point());
            var aiOrigin = ai.TransformToVisual(proxyCard).TransformPoint(new Windows.Foundation.Point());
            Require(Math.Abs(ipOrigin.Y + (ip.ActualHeight / 2) - aiOrigin.Y - (ai.ActualHeight / 2)) < 1 &&
                ipOrigin.X + ip.ActualWidth <= aiOrigin.X && aiOrigin.X + ai.ActualWidth <= proxyCard.ActualWidth,
                "AI analysis is centered on the IP line without overlap or horizontal overflow.");
        }
        TaskCompletionSource<NetMapAiAnalysisResponse> pending = null;
        CancellationToken requestToken = default;
        int calls = 0;
        analyzerField.SetValue(vm, new Func<CancellationToken, Task<NetMapAiAnalysisResponse>>(token =>
        {
            calls++;
            requestToken = token;
            return pending.Task;
        }));

        void Apply(NetMapSnapshot value)
        {
            currentField.SetValue(session, value);
            applySnapshot.Invoke(vm, new object[] { value });
        }

        async Task SettleResult(Task request)
        {
            await request.WaitAsync(TimeSpan.FromSeconds(2));
            for (int attempt = 0; attempt < 40 && vm.IsAiChecking; attempt++) await Task.Delay(25);
            await Task.Delay(50);
            Require(!vm.IsAiChecking, "Completed AI request restores idle state.");
        }

        try
        {
            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var successful = vm.CheckRouteWithAiAsync();
            Require(vm.IsAiChecking && !button.IsEnabled && vm.Proxy.AiRoute.EndsWith("0:00"), "AI check immediately exposes its timer and prevents another request.");
            await CheckLayout("busy");
            var liveProgress = (IProgress<AiTaskProgress>)typeof(NetMapViewModel).GetField("aiCheckProgress", PrivateInstance).GetValue(vm);
            string RouteText() => ((TextBlock)FindNamed(proxyCard, "AiRouteLabel")).Text;
            string preparing = RouteText();
            await Task.Delay(1200);
            Require(RouteText() != preparing && !RouteText().EndsWith("0:00"),
                "The bound AI badge must tick even before its first progress report.");
            liveProgress.Report(new AiTaskProgress("Execute", string.Empty, 0, 1) { Activity = "waiting", ActiveBatches = 1 });
            await Task.Delay(100);
            string waiting = RouteText();
            await Task.Delay(1200);
            Require(RouteText() != waiting && (RouteText().Contains("Waiting") || RouteText().Contains("等待响应")),
                "Waiting must tick without further provider events while preserving the actual activity.");
            liveProgress.Report(new AiTaskProgress("Queue", "private-provider-text", 0, 1)
            {
                Activity = "queued", QueuedBatches = 1, ElapsedMilliseconds = 293000, QueueElapsedMilliseconds = 293000,
            });
            await Task.Delay(100);
            Require(vm.Proxy.AiRoute.Contains("4:53") && (vm.Proxy.AiRoute.Contains("Queued") || vm.Proxy.AiRoute.Contains("排队中")) &&
                vm.Proxy.AiRouteSummary.Contains("4:53") && !vm.Proxy.AiRouteSummary.Contains("private-provider-text"),
                "Live queued progress reaches the existing Proxy row and full summary without provider text.");
            await CheckLayout("queued-progress");
            string queued = RouteText();
            await Task.Delay(1200);
            Require(RouteText() != queued && !vm.Proxy.AiRouteSummary.Contains("Time queued 4:53") && !vm.Proxy.AiRouteSummary.Contains("排队用时 4:53"),
                "Both elapsed and queued durations advance between queue progress messages.");
            liveProgress.Report(new AiTaskProgress("Execute", string.Empty, 0, 1) { Activity = "waiting", ElapsedMilliseconds = 1 });
            await Task.Delay(100);
            Require(!RouteText().EndsWith("0:00"), "A delayed progress report must not reset the elapsed timer.");
            liveProgress.Report(new AiTaskProgress("Route", string.Empty, 0, 1)
            {
                Activity = "retrying", Route = "Fallback", RetryCount = 2, ActiveBatches = 1,
                ElapsedMilliseconds = 304000, QueueElapsedMilliseconds = 293717,
            });
            await Task.Delay(100);
            Require((vm.Proxy.AiRoute.Contains("Retrying") || vm.Proxy.AiRoute.Contains("重试中")) &&
                (vm.Proxy.AiRouteSummary.Contains("Fallback service") || vm.Proxy.AiRouteSummary.Contains("备用服务")) &&
                (vm.Proxy.AiRouteSummary.Contains("2 retries") || vm.Proxy.AiRouteSummary.Contains("已重试 2 次")),
                "Observed fallback retry count and elapsed time reach the route summary.");
            await CheckLayout("retry-progress");
            await vm.CheckRouteWithAiAsync();
            Require(calls == 1, "Repeated AI check cannot dispatch a duplicate request.");
            pending.SetResult(NetMapAiAnalysisResponse.Successful("Fixture route", "Fixture summary", "Fixture details"));
            await SettleResult(successful);
            Require(vm.AiRoute == "Fixture route" && vm.Proxy.AiRouteSummary == "Fixture summary" && vm.AiRouteDetails == "Fixture details" && string.IsNullOrEmpty(vm.Message), "Successful AI analysis publishes all route fields and clears its notice.");
            var clock = typeof(NetMapViewModel).GetField("aiCheckClock", PrivateInstance).GetValue(vm);
            var timer = (DispatcherQueueTimer)clock.GetType().GetField("timer", PrivateInstance).GetValue(clock);
            Require(!timer.IsRunning, "The AI clock must stop when the request completes.");
            await CheckLayout("success");

            var ipv6 = fixture.Proxy.LastSuccess with { Identity = fixture.Proxy.LastSuccess.Identity with { Ip = "2001:db8:1234:5678:abcd:ef01:2345:6789" } };
            foreach (int width in new[] { 1200, 651, 720 })
            {
                var window = App.GetSettingsWindow();
                var egressGrid = (FrameworkElement)page.FindName("EgressGrid");
                if (width == 651)
                {
                    // Exercise the actual two-column breakpoint, including DPI and
                    // the shell's navigation width, rather than assuming window DIPs.
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        int adjusted = (int)Math.Ceiling(window.AppWindow.Size.Width + ((651 - egressGrid.ActualWidth) * page.XamlRoot.RasterizationScale));
                        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(adjusted, 900));
                        await Task.Delay(200);
                        if (Math.Abs(egressGrid.ActualWidth - 651) < 2) break;
                    }

                    Require(egressGrid.ActualWidth >= 650 && egressGrid.ActualWidth <= 653 && Grid.GetColumn(proxyCard) == 1,
                        "AI layout covers the narrowest side-by-side egress cards: " + egressGrid.ActualWidth);
                }
                else
                {
                    window.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, 900));
                }
                var longFixture = fixture with { Generation = fixture.Generation + width, Proxy = new(ipv6, ipv6, fixture.Proxy.Geography) };
                Apply(longFixture);
                await Task.Delay(250);
                baseline = (proxyCard.ActualHeight, directCard.ActualHeight,
                    mapCard.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y);
                pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
                var longResult = vm.CheckRouteWithAiAsync();
                await CheckLayout("ipv6-busy-" + width);
                pending.SetResult(NetMapAiAnalysisResponse.Successful(
                    "Fixture route with a very long analysis label and Unicode 日本线路分析", "Full analysis summary remains available in a tooltip.", "Full detailed analysis remains in Details."));
                await SettleResult(longResult);
                await CheckLayout("ipv6-success-" + width);
                Require((string)ToolTipService.GetToolTip(FindNamed(proxyCard, "EgressIpText")) == ipv6.Identity.Ip,
                    "Truncated IPv6 preserves the complete address in its tooltip.");
                var detailsButton = FindButtonByAutomationId(proxyCard, "NetMap_CardDetailsButton") ?? FindChild<Button>(proxyCard);
                var details = (Flyout)detailsButton.Flyout;
                var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void OnOpened(object sender, object args) => opened.TrySetResult();
                void OnClosed(object sender, object args) => closed.TrySetResult();
                details.Opened += OnOpened;
                details.Closed += OnClosed;
                try
                {
                    // A fixed delay can observe the opening/closing animation mid-layout.
                    // Await the flyout lifecycle before checking or resizing its anchor.
                    details.ShowAt(detailsButton);
                    await opened.Task.WaitAsync(TimeSpan.FromSeconds(2));
                    var content = (FrameworkElement)details.Content;
                    for (int attempt = 0; attempt < 40 && (!content.IsLoaded || content.ActualWidth <= 0); attempt++) await Task.Delay(25);
                    await CheckDetailsMaterial(content, width);
                    foreach (var field in new[] { ("EgressIpDetails", ipv6.Identity.Ip), ("AiRouteFullLabel", vm.Proxy.AiRoute),
                        ("AiRouteFullSummary", vm.Proxy.AiRouteSummary), ("AiRouteFullDetails", vm.Proxy.AiRouteDetails) })
                    {
                        var text = (TextBlock)FindNamed(details.Content, field.Item1);
                        File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
                            $"Details layout {width}/{field.Item1}: loaded={text?.IsLoaded}, textMatches={text?.Text == field.Item2}, wrap={text?.TextWrapping}, width={text?.ActualWidth:R}, contentWidth={content.ActualWidth:R}.\n");
                        Require(text != null && text.IsLoaded && text.Text == field.Item2 && text.TextWrapping == TextWrapping.Wrap &&
                            text.ActualWidth > 0 && text.ActualWidth <= content.ActualWidth,
                            "Opened Details preserves complete, wrapping " + field.Item1 + " at width " + width + ".");
                    }

                    details.Hide();
                    await closed.Task.WaitAsync(TimeSpan.FromSeconds(2));
                }
                finally
                {
                    details.Opened -= OnOpened;
                    details.Closed -= OnClosed;
                    details.Hide();
                }
            }

            App.GetSettingsWindow().AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 900));
            Apply(fixture);
            await Task.Delay(250);

            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var failed = vm.CheckRouteWithAiAsync();
            pending.SetResult(NetMapAiAnalysisResponse.Failed(NetMapViewModel.Text("AiTimeout")));
            await SettleResult(failed);
            Require(notice != null && notice.Visibility == Visibility.Visible && notice.Message == NetMapViewModel.Text("AiTimeout") && button.IsEnabled, "AI failure remains visible in the page notice and restores retry.");
            Require(!timer.IsRunning, "AI failure stops the clock.");

            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var oldCompletion = pending;
            var oldRequest = vm.CheckRouteWithAiAsync();
            var oldProgress = (IProgress<AiTaskProgress>)typeof(NetMapViewModel).GetField("aiCheckProgress", PrivateInstance).GetValue(vm);
            vm.CancelAiCheck();
            Require(!timer.IsRunning, "Explicit cancellation stops the clock immediately.");
            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var restarted = vm.CheckRouteWithAiAsync();
            oldProgress.Report(new AiTaskProgress("Execute", string.Empty, 0, 1) { ElapsedMilliseconds = 3600000 });
            oldCompletion.SetResult(NetMapAiAnalysisResponse.Successful("Old route", "Old summary", "Old details"));
            await oldRequest.WaitAsync(TimeSpan.FromSeconds(2));
            await Task.Delay(100);
            Require(vm.IsAiChecking && timer.IsRunning && vm.Proxy.AiRoute.EndsWith("0:00"),
                "A previous request's late progress and completion cannot advance or stop a restarted timer.");
            pending.SetResult(NetMapAiAnalysisResponse.Failed(NetMapViewModel.Text("AiTimeout")));
            await SettleResult(restarted);

            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancelled = vm.CheckRouteWithAiAsync();
            var staleProgress = (IProgress<AiTaskProgress>)typeof(NetMapViewModel).GetField("aiCheckProgress", PrivateInstance).GetValue(vm);
            Require(string.IsNullOrEmpty(vm.Message) && vm.Proxy.AiRoute.EndsWith("0:00"), "Retry clears the previous AI failure and starts a fresh clock.");
            var changed = fixture with { Generation = fixture.Generation + 1, Hops = Array.Empty<HopResult>() };
            Apply(changed);
            await Task.Delay(50);
            Require(requestToken.IsCancellationRequested && !vm.IsAiChecking && vm.AiRoute == null && notice.Visibility == Visibility.Visible && notice.Message == NetMapViewModel.Text("AiRouteChanged"), "Changing route cancels active AI analysis with a visible reason and clears stale results.");
            Require(!timer.IsRunning, "Changing route stops the AI clock.");
            staleProgress.Report(new AiTaskProgress("Route", string.Empty, 0, 1) { Activity = "retrying", RetryCount = 99 });
            await Task.Delay(50);
            Require(vm.Proxy.AiRoute == null && vm.Proxy.AiRouteSummary == null,
                "Late progress from the previous route cannot restore a stale analyzing label.");
            pending.SetResult(NetMapAiAnalysisResponse.Successful("Stale route", "Stale summary", "Stale details"));
            await SettleResult(cancelled);
            Require(vm.AiRoute == null && vm.Message == NetMapViewModel.Text("AiRouteChanged"), "A late cancelled result cannot overwrite the new route or its cancellation notice.");

            messageProperty.SetValue(vm, "Unrelated fixture notice");
            Apply(changed with { Generation = changed.Generation + 1 });
            Require(vm.Message == "Unrelated fixture notice", "An idle route change does not create an AI cancellation notice.");

            // The session may advance before its UI snapshot callback runs.
            Apply(fixture);
            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var superseded = vm.CheckRouteWithAiAsync();
            currentField.SetValue(session, changed);
            pending.SetResult(NetMapAiAnalysisResponse.Successful("Superseded route", "Superseded summary", "Superseded details"));
            await SettleResult(superseded);
            Require(vm.AiRoute == null && vm.Message == NetMapViewModel.Text("AiRouteChanged"), "A result arriving before the changed-route UI snapshot is rejected with a visible reason.");
            Apply(changed);
            Require(vm.Message == NetMapViewModel.Text("AiRouteChanged"), "Applying the pending route snapshot preserves the completion cancellation notice.");
            File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
                "AI timers: initial display, silent prepare/wait/queue ticks, monotonic elapsed time, completion/failure/cancellation and stale-request isolation PASS.\n");
        }
        finally
        {
            vm.CancelAiCheck();
            pending?.TrySetResult(NetMapAiAnalysisResponse.Failed("Fixture cleanup"));
            analyzerField.SetValue(vm, originalAnalyzer);
            Apply(fixture);
            messageProperty.SetValue(vm, string.Empty);
        }
    }

    private static async Task CheckDetailsMaterial(FrameworkElement content, int width)
    {
        DependencyObject ancestor = content;
        while (ancestor != null && ancestor is not FlyoutPresenter) ancestor = VisualTreeHelper.GetParent(ancestor);
        Require(ancestor is FlyoutPresenter, "The native NetMap Details presenter is realized.");
        var presenter = (FlyoutPresenter)ancestor;
        var originalTheme = presenter.RequestedTheme;
        bool highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        try
        {
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                presenter.RequestedTheme = theme;
                for (int attempt = 0; attempt < 40 && presenter.ActualTheme != theme; attempt++) await Task.Delay(25);
                presenter.UpdateLayout();
                Require(presenter.ActualTheme == theme, "NetMap Details inherits the requested material theme.");
                var surface = VisualTreeHelper.GetChild(presenter, 0) as Border;
                Require(surface != null && HasDetailsMaterial(presenter.Background) && HasDetailsMaterial(surface.Background),
                    $"NetMap Details {width}/{theme} applies translucent acrylic to the actual native surface with a solid accessibility fallback.");
                foreach (var name in new[] { "EgressIpDetails", "AiRouteFullLabel", "AiRouteFullSummary", "AiRouteFullDetails" })
                {
                    bool fullyOpaque = true;
                    for (DependencyObject current = FindNamed(content, name); current != null; current = VisualTreeHelper.GetParent(current))
                    {
                        if (current is UIElement element)
                            fullyOpaque &= Math.Abs(element.Opacity - 1) < .001;
                        if (ReferenceEquals(current, presenter)) break;
                    }
                    Require(fullyOpaque, $"NetMap Details {name} keeps foreground opacity at {width}/{theme}.");
                }
                if (presenter.Background is AcrylicBrush brush)
                    File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
                        $"Details material {width}/{theme}: tint={brush.TintColor}, tintOpacity={brush.TintOpacity}, luminosity={brush.TintLuminosityOpacity}, fallback={brush.FallbackColor}. Native capture is required to judge composition blur.\n");
            }
        }
        finally
        {
            presenter.RequestedTheme = originalTheme;
        }

        bool HasDetailsMaterial(Brush brush) => brush is AcrylicBrush acrylic && !acrylic.AlwaysUseFallback &&
            acrylic.TintLuminosityOpacity is double luminosity && luminosity > 0 && luminosity < 1 && acrylic.FallbackColor.A == 255 ||
            highContrast && brush is SolidColorBrush solid && solid.Color.A == 255;
    }

    private static async Task CheckMapLayout(NetMapPage page, string scenario)
    {
        var body = (Grid)page.FindName("MapBody");
        var card = (FrameworkElement)page.FindName("MapCard");
        var map = (FrameworkElement)page.FindName("MapView");
        var mapSurface = (FrameworkElement)page.FindName("MapSurface");
        var route = (FrameworkElement)page.FindName("RoutePanel");
        var routeSurface = (FrameworkElement)page.FindName("RouteSurface");
        var description = (TextBlock)page.FindName("MapDescription");
        CheckMapHeader(page, scenario);
        ScrollViewer outerScroll = null;
        for (DependencyObject ancestor = card; ancestor != null; ancestor = VisualTreeHelper.GetParent(ancestor))
        {
            if (ancestor is ScrollViewer scroll &&
                Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(scroll) == "PageScrollViewer")
            {
                outerScroll = scroll;
                break;
            }
        }

        Require(outerScroll != null && outerScroll.ViewportHeight > 0,
            scenario + ": map, MTR and details belong to the page's bounded scrolling viewport.");
        var mapBounds = Bounds(map, body);
        var routeBounds = Bounds(route, body);
        var mapSurfaceBounds = Bounds(mapSurface, body);
        var routeSurfaceBounds = Bounds(routeSurface, body);
        Require(Math.Abs(mapSurface.ActualHeight - routeSurface.ActualHeight) <= 1 &&
            Math.Abs(route.ActualHeight - routeSurface.ActualHeight) <= 1,
            scenario + ": the visible MTR surface fills the same height as the map.");
        bool stacked = Grid.GetRow(route) == 1;
        Require(mapBounds.Left >= -1 && mapBounds.Right <= body.ActualWidth + 1 &&
            routeBounds.Left >= -1 && routeBounds.Right <= body.ActualWidth + 1,
            scenario + ": map and MTR stay inside the available width.");
        Require(map.ActualHeight >= 260 && map.ActualWidth >= 300 && route.ActualWidth >= 400,
            scenario + $": map and MTR retain usable dimensions: map={map.ActualWidth:0.#}x{map.ActualHeight:0.#}, route={route.ActualWidth:0.#}.");
        Require(body.ActualWidth <= 860 ? stacked : !stacked,
            scenario + ": route layout follows the available content width, independently of the window and navigation rail.");
        if (stacked)
        {
            Require(routeBounds.Top >= mapBounds.Bottom + 10 &&
                Math.Abs(mapBounds.Left - routeBounds.Left) <= 2 && Math.Abs(map.ActualWidth - route.ActualWidth) <= 4,
                scenario + ": the MTR table follows the full-width map without overlap.");
        }
        else
        {
            Require(routeBounds.Left >= mapBounds.Right + 10 && Math.Abs(mapBounds.Top - routeBounds.Top) <= 2,
                scenario + ": the map and MTR table occupy separate columns without overlap.");
            Require(Math.Abs(mapSurfaceBounds.Top - routeSurfaceBounds.Top) <= 1 &&
                Math.Abs(mapSurfaceBounds.Bottom - routeSurfaceBounds.Bottom) <= 1,
                scenario + ": the visible map and MTR borders align at both the top and bottom.");
        }

        Require(description.TextWrapping == TextWrapping.Wrap && description.TextTrimming == TextTrimming.None &&
            description.MaxLines == 0 && description.IsTextSelectionEnabled && !string.IsNullOrWhiteSpace(description.Text),
            scenario + ": full node/route details remain wrapping, selectable and untruncated.");
        // Below-the-fold content is expected in the stacked layout. Verify that
        // users can reach it instead of constraining the card to a fixed page Y.
        if (card.ActualHeight <= outerScroll.ViewportHeight)
        {
            await BringFullyIntoView(card, "complete map, MTR table and details card");
        }
        else
        {
            await BringFullyIntoView(map, "complete map viewport");
            await Capture(page, "netmap-" + scenario + "-map-visible.png");
            await BringFullyIntoView(route, "MTR table viewport");
            await Capture(page, "netmap-" + scenario + "-mtr-visible.png");
            await BringFullyIntoView(description, "full node/route details");
            await Capture(page, "netmap-" + scenario + "-details-visible.png");
            await BringFullyIntoView(map, "complete map viewport");
        }

        File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
            scenario + $": contentWidth={body.ActualWidth:0.#}, layout={(stacked ? "stacked" : "columns")}, cardHeight={card.ActualHeight:0.#}, viewport={outerScroll.ViewportWidth:0.#}x{outerScroll.ViewportHeight:0.#}, pageScroll={outerScroll.VerticalOffset:0.#}/{outerScroll.ScrollableHeight:0.#}.\n");

        async Task BringFullyIntoView(FrameworkElement element, string label)
        {
            element.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 0 });
            await Task.Delay(100);
            page.UpdateLayout();
            var bounds = Bounds(element, outerScroll);
            Require(bounds.Left >= -1 && bounds.Right <= outerScroll.ViewportWidth + 1 &&
                bounds.Top >= -1 && bounds.Bottom <= outerScroll.ViewportHeight + 1,
                scenario + $": {label} is reachable without clipping: bounds={bounds}, viewport={outerScroll.ViewportWidth:0.#}x{outerScroll.ViewportHeight:0.#}.");
        }

        static Windows.Foundation.Rect Bounds(FrameworkElement element, UIElement relativeTo) =>
            element.TransformToVisual(relativeTo).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    private static void CheckMapHeader(NetMapPage page, string scenario)
    {
        var header = (Grid)page.FindName("MapHeader");
        var title = (FrameworkElement)page.FindName("MapHeaderTitle");
        var target = (FrameworkElement)page.FindName("RouteTargetPill");
        var metrics = (FrameworkElement)page.FindName("TargetMetricsPill");
        var states = VisualStateManager.GetVisualStateGroups((FrameworkElement)page.Content)
            .Single(group => group.Name == "MapHeaderLayoutStates");
        var trigger = states.States.Single(state => state.Name == "MapHeaderNarrow").StateTriggers[0];
        var triggerTarget = trigger.GetType().GetProperty("TargetElement").GetValue(trigger) as FrameworkElement;
        File.AppendAllText(Path.Combine(Output, "page-smoke.log"),
            scenario + $": headerLayout page={page.ActualWidth:0.#}, header={header.ActualWidth:0.#}x{header.ActualHeight:0.#}, state={states.CurrentState?.Name ?? "none"}, triggerTarget={triggerTarget?.Name ?? "null"}/{triggerTarget?.ActualWidth:0.#}, title={Layout(title)}, target={Layout(target)}, metrics={Layout(metrics)}.\n");
        Require(ReferenceEquals(triggerTarget, header), scenario + ": header trigger observes the actual header width.");
        foreach (var name in new[] { "MapHeaderTitleText", "RouteTargetText", "TargetLatencyText" })
        {
            var text = (TextBlock)page.FindName(name);
            var bounds = text.TransformToVisual(header).TransformBounds(new Windows.Foundation.Rect(0, 0, text.ActualWidth, text.ActualHeight));
            Require(text.ActualWidth > 0 && text.ActualHeight > 0 && !text.IsTextTrimmed && text.TextWrapping == TextWrapping.Wrap &&
                bounds.Left >= -1 && bounds.Right <= header.ActualWidth + 1 && bounds.Top >= -1 && bounds.Bottom <= header.ActualHeight + 1,
                scenario + $": complete {name} remains visible within the responsive map header ({bounds}, header={header.ActualWidth:0.#}x{header.ActualHeight:0.#}).");
        }

        Require(((TextBlock)page.FindName("RouteTargetText")).Text == page.ViewModel.RouteTarget &&
            ((TextBlock)page.FindName("TargetLatencyText")).Text == page.ViewModel.TargetLatency,
            scenario + ": the header retains the full target address and measured statistics.");
        double bottom = Math.Max(title.TransformToVisual(header).TransformPoint(new Windows.Foundation.Point(0, title.ActualHeight)).Y,
            target.TransformToVisual(header).TransformPoint(new Windows.Foundation.Point(0, target.ActualHeight)).Y);
        Require(metrics.TransformToVisual(header).TransformPoint(new()).Y >= bottom + 7,
            scenario + ": target statistics occupy their own row without covering the title or address.");
        if (header.ActualWidth <= 860)
        {
            Require(states.CurrentState?.Name == "MapHeaderNarrow" && Grid.GetColumnSpan(title) == 2 &&
                Grid.GetRow(target) == 1 && Grid.GetColumn(target) == 0 && Grid.GetColumnSpan(target) == 2 && Grid.GetRow(metrics) == 2,
                scenario + ": narrow header applies its full-width stacked grid positions.");
            Require(target.TransformToVisual(header).TransformPoint(new()).Y >= title.TransformToVisual(header).TransformPoint(new(0, title.ActualHeight)).Y + 7,
                scenario + ": a narrow header places the full target address below its title.");
        }
        else
        {
            Require(states.CurrentState?.Name == "MapHeaderWide" && Grid.GetColumnSpan(title) == 1 &&
                Grid.GetRow(target) == 0 && Grid.GetColumn(target) == 1 && Grid.GetColumnSpan(target) == 1 && Grid.GetRow(metrics) == 1,
                scenario + ": wide header restores its two-column title and address layout.");
        }

        string Layout(FrameworkElement element) =>
            $"r{Grid.GetRow(element)}c{Grid.GetColumn(element)}s{Grid.GetColumnSpan(element)}:{element.TransformToVisual(header).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight))}";
    }

    private static T FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) return match;
            var nested = FindChild<T>(child);
            if (nested != null) return nested;
        }

        return null;
    }

    private static Button FindButtonByAutomationId(DependencyObject parent, string automationId)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is Button btn && Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(btn) == automationId) return btn;
            var nested = FindButtonByAutomationId(child, automationId);
            if (nested != null) return nested;
        }

        return null;
    }

    private static FrameworkElement FindNamed(DependencyObject parent, string name)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is FrameworkElement element && element.Name == name) return element;
            var nested = FindNamed(child, name);
            if (nested != null) return nested;
        }

        return null;
    }

    private static async Task Capture(FrameworkElement element, string name)
    {
        // RenderTargetBitmap does not capture the window's Mica backdrop.
        var page = (Page)element;
        page.Background = new SolidColorBrush(element.ActualTheme == ElementTheme.Dark ? Microsoft.UI.ColorHelper.FromArgb(255, 32, 32, 32) : Microsoft.UI.ColorHelper.FromArgb(255, 243, 243, 243));
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(element);
        var pixels = await bitmap.GetPixelsAsync();
        var encoded = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, encoded);
        var bytes = new byte[pixels.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(pixels)) reader.ReadBytes(bytes);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, bytes);
        await encoder.FlushAsync();

        // Encode in memory and save through System.IO: WinRT StorageFolder/CreateFileAsync
        // can fail with access-denied in host environments that restrict freshly built exes.
        var png = new byte[encoded.Size];
        using (var pngReader = new Windows.Storage.Streams.DataReader(encoded.GetInputStreamAt(0)))
        {
            await pngReader.LoadAsync((uint)encoded.Size);
            pngReader.ReadBytes(png);
        }

        File.WriteAllBytes(Path.Combine(Output, name), png);
    }
}
