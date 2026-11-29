using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Kit.AIHubLib.Models;
using Kit.AIHubLib.Services;
using Kit.AIHubLib.Storage;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

internal static class WeeklyReportIsolatedSmoke
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly string Output = Environment.GetEnvironmentVariable("KIT_WEEKLY_ISOLATED_OUTPUT");
    private static readonly string LogPath = Path.Combine(Output, "weekly-report-isolated.log");
    private static TestApplication TestApp;

    [DllImport("Microsoft.WindowsAppRuntime.dll", ExactSpelling = true)]
    private static extern int WindowsAppRuntime_EnsureIsLoaded();

    [STAThread]
    private static void Main()
    {
        Directory.CreateDirectory(Output);
        File.WriteAllText(LogPath, "Isolated report controls; custom Application and ordinary owner Window. Synthetic saved documents only. No Kit App/MainWindow, settings repositories, services, event collection, model calls or real AppData writes.\n");
        try
        {
            ManagedCommon.Logger.SetLogging(false);
            Log("START runtime bootstrap");
            Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);
            Marshal.ThrowExceptionForHR(WindowsAppRuntime_EnsureIsLoaded());
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                TestApp = new TestApplication();
                DispatcherQueue.GetForCurrentThread().TryEnqueue(async () =>
                {
                    try { await RunAsync(); Log("PASS"); Environment.Exit(0); }
                    catch (Exception exception) { Log(exception.ToString()); Environment.Exit(1); }
                });
            });
        }
        catch (Exception exception) { Log(exception.ToString()); Environment.Exit(2); }
    }

    [WinRT.WinRTRuntimeClassName("Microsoft.UI.Xaml.IApplicationOverrides")]
    [WinRT.WinRTExposedType(typeof(TestApplicationTypeDetails))]
    private sealed class TestApplication : Application, IXamlMetadataProvider
    {
        private readonly IXamlMetadataProvider provider;

        public TestApplication()
        {
            UnhandledException += (_, args) => { Log("WINUI UNHANDLED " + args.Exception); Environment.Exit(2); };
            provider = (IXamlMetadataProvider)Activator.CreateInstance(
                typeof(AuditPeriodReportView).Assembly.GetType("Kit.Settings.UI.Kit_Settings_XamlTypeInfo.XamlMetaDataProvider", true), true);
        }

        internal void InitializeResources()
        {
            // The custom Application must finish constructing before WinUI
            // resources are initialized on its dispatcher; early access fails
            // natively with E_UNEXPECTED before a managed catch can run.
            var resources = new ResourceDictionary();
            Resources = resources;
            var controls = new XamlControlsResources();
            resources.MergedDictionaries.Add(controls);
            // Do not instantiate TypographyResources: its constructor loads the
            // user's GeneralSettings repository. These are process-local values.
            Resources["KitUiFontFamily"] = new FontFamily("XamlAutoFontFamily");
            Resources["ApplicationPageBackgroundThemeBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            Log("START isolated application resources ready");
        }

        public IXamlType GetXamlType(Type type) => provider.GetXamlType(type);
        public IXamlType GetXamlType(string name) => provider.GetXamlType(name);
        public XmlnsDefinition[] GetXmlnsDefinitions() => provider.GetXmlnsDefinitions();
    }

    private sealed class TestApplicationTypeDetails : WinRT.IWinRTExposedTypeDetails
    {
        public ComWrappers.ComInterfaceEntry[] GetExposedInterfaces() =>
        [
            new() { IID = ABI.Microsoft.UI.Xaml.IApplicationOverridesMethods.IID, Vtable = ABI.Microsoft.UI.Xaml.IApplicationOverridesMethods.AbiToProjectionVftablePtr },
            new() { IID = ABI.Microsoft.UI.Xaml.Markup.IXamlMetadataProviderMethods.IID, Vtable = ABI.Microsoft.UI.Xaml.Markup.IXamlMetadataProviderMethods.AbiToProjectionVftablePtr },
        ];
    }

    private static async Task RunAsync()
    {
        TestApp.InitializeResources();
        Log("RUN create ordinary owner");
        SetLanguage("en-US");
        var root = new Grid { RequestedTheme = ElementTheme.Light };
        var owner = new Window { Content = root, Title = "Kit isolated weekly report checks" };
        owner.Activate();
        await Until(() => root.IsLoaded);
        Log("RUN construct report window");
        var window = new AuditPeriodReportWindow(owner);
        Log("RUN report window ready");
        var view = (AuditPeriodReportView)window.Content;
        string fixtureDirectory = Path.Combine(Output, "fixture-" + Guid.NewGuid().ToString("N"));
        var storage = new WindowsStabilityReportStorage(fixtureDirectory,
            (_, _, _) => throw new InvalidOperationException("Real collection is forbidden in this test."));
        DateTimeOffset end = DateTimeOffset.Now;
        var reportDate = DateOnly.FromDateTime(end.LocalDateTime);
        var source = new WeeklyReportSource(WeeklyReportMode.Full, "fixture", "synthetic-evidence", "", null, null, false, false,
            "isolated-fixture-model", "in-memory", "fixture-configuration");
        var events = new[]
        {
            new WindowsStabilityEvent("System", "Microsoft-Windows-Kernel-Power", 41, 1, end.AddDays(-2), 1,
                "Synthetic interruption for UI rendering only.", new Dictionary<string, string> { ["BugcheckCode"] = "0" }, []),
        };
        var coverage = new[] { "System", "Application", "Setup" }.Select(channel => new WindowsStabilityCoverage(
            channel, end.AddDays(-7), end, end.AddDays(-8), true, false, false, events.Count(item => item.Channel == channel), "")).ToArray();
        var collection = new WindowsStabilityCollection(end.AddDays(-7), end, events, coverage,
            new Dictionary<string, string> { ["Computer"] = "Isolated UI fixture", ["CPU"] = "Synthetic processor" }, []);
        var data = WindowsStabilityAnalyzer.Analyze(collection, end.AddDays(-7), end, end.AddDays(-14)) with { WeeklySource = source };
        int loads = 0, cancellations = 0;
        bool pause = true, fail = false;
        TaskCompletionSource<bool> release = null;
        async Task<WindowsStabilityReportDocument> Load(WeeklyReportMode mode, bool forceRefresh,
            IProgress<WeeklyReportProgress> progress, CancellationToken token)
        {
            Check(mode == WeeklyReportMode.Full && forceRefresh, "Opening and retrying must automatically request a fresh Full report.");
            loads++;
            progress.Report(new("ai", "event=activity, phase=reasoning"));
            if (pause)
            {
                try
                {
                    if (release != null) await release.Task.WaitAsync(token);
                    else await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException) { cancellations++; throw; }
            }
            if (fail) throw new IOException("Injected generation failure.");
            var chinese = data with { Assessment = "合成周报，仅验证隔离界面。", Language = "zh-CN" };
            var english = WindowsStabilityReportLocalization.English(chinese) with { Assessment = "Synthetic weekly report for isolated UI validation." };
            return await storage.SaveAsync(mode, chinese, english, RuntimeLocalization.EffectiveLanguage, token);
        }
        Func<WeeklyReportMode, bool, IProgress<WeeklyReportProgress>, CancellationToken, Task<WindowsStabilityReportDocument>> loader = Load;
        Task Open() => (Task)window.GetType().GetMethod("ShowWeeklyReportAsync", Flags).Invoke(window, new object[] { loader, reportDate });
        try
        {
            var initial = Open();
            await Until(() => loads == 1 && Property<bool>(window, "IsLoading") && view.IsLoaded);
            await Open();
            Check(loads == 1 && cancellations == 0, "A second click during generation must activate the window without restarting work.");
            Check(Find<ProgressBar>(view, "GenerationProgress").IsIndeterminate, "Generation must show active progress.");
            Check(!Descendants(Find<Grid>(view, "ReportTitleBar")).Any(item => item is Button or ComboBox or ToggleSwitch),
                "The title bar must contain no report options.");
            foreach (string removed in new[] { "ModeSelector", "RefreshButton", "OpenImageButton", "FitButton", "PeriodChip" })
                Check(view.FindName(removed) == null, "Removed toolbar control must be absent: " + removed);
            Click(Find<Button>(view, "CancelButton"));
            await initial;
            Check(cancellations == 1 && !Property<bool>(window, "IsLoading")
                && Find<Button>(view, "RetryButton").Visibility == Visibility.Visible, "Cancelling must stop generation and expose a body retry action.");
            pause = false;
            Click(Find<Button>(view, "RetryButton"));
            await Until(() => loads == 2 && !Property<bool>(window, "IsLoading"));
            var first = Property<WindowsStabilityReportDocument>(window, "LoadedDocument");
            Check(first is not null && first.Data.End - first.Data.Start == TimeSpan.FromDays(7)
                && first.Data.WeeklySource.Mode == WeeklyReportMode.Full, "Retry must display the completed seven-day Full document.");
            Check(File.Exists(Property<string>(view, "DisplayedPngPath")), "The preview must use a saved matching PNG.");

            double scale = view.XamlRoot.RasterizationScale;
            window.AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(520 * scale), (int)(760 * scale)));
            foreach (string language in new[] { "en-US", "zh-CN" })
            {
                SetLanguage(language);
                view.RefreshLocalization();
                foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
                {
                    root.RequestedTheme = theme;
                    await Task.Delay(120);
                    await Until(() => !Property<bool>(view, "IsRendering")
                        && Property<WindowsStabilityReportDocument>(view, "DisplayedDocument")?.Language == language
                        && Property<string>(view, "DisplayedPngPath").Contains(theme == ElementTheme.Dark ? "-dark-" : "-light-", StringComparison.Ordinal));
                    view.UpdateLayout();
                    var scroll = Find<ScrollViewer>(view, "ReportScroll");
                    var image = Find<Image>(view, "ReportImage");
                    Check(image.ActualWidth <= scroll.ActualWidth + 1 && scroll.ActualHeight > 100,
                        "The report image must fit a narrow window without horizontal overflow.");
                    Check(Find<TextBlock>(view, "ReportTitle").Text == (language == "en-US" ? "Kit · Weekly report" : "Kit · 周报"),
                        "The minimal title must match the current language.");
                    await CaptureAsync(view, $"weekly-isolated-{language}-{theme}-narrow.png", theme == ElementTheme.Dark);
                }
            }
            await WindowsStabilityEnvironmentChecks.RunAsync(Find<Grid>(view, "RenderHost"), Output);

            // A running generation defers preview updates. Cancellation must
            // replay the requested theme/language for the retained document.
            pause = true;
            var cancelledUpdate = Open();
            await Until(() => Property<bool>(window, "IsLoading"));
            SetLanguage("en-US");
            root.RequestedTheme = ElementTheme.Light;
            view.RefreshLocalization();
            await Task.Delay(100);
            Click(Find<Button>(view, "CancelButton"));
            await cancelledUpdate;
            await Property<Task>(view, "ThemeRenderTask");
            Check(Property<WindowsStabilityReportDocument>(view, "DisplayedDocument").Id == first.Id
                && Property<WindowsStabilityReportDocument>(view, "DisplayedDocument").Language == "en-US"
                && Property<string>(view, "DisplayedPngPath").Contains("-light-", StringComparison.Ordinal)
                && Find<TextBlock>(view, "ReportStatus").Text.Contains("cancelled", StringComparison.Ordinal)
                && Find<Button>(view, "RetryButton").Visibility == Visibility.Visible,
                "Cancellation must refresh the retained PNG to the requested language/theme without losing cancelled status.");

            fail = true;
            release = new TaskCompletionSource<bool>();
            var failedUpdate = Open();
            await Until(() => Property<bool>(window, "IsLoading"));
            SetLanguage("zh-CN");
            root.RequestedTheme = ElementTheme.Dark;
            view.RefreshLocalization();
            await Task.Delay(100);
            release.SetResult(true);
            await failedUpdate;
            await Property<Task>(view, "ThemeRenderTask");
            Check(Property<WindowsStabilityReportDocument>(window, "LoadedDocument").Id == first.Id
                && Property<WindowsStabilityReportDocument>(view, "DisplayedDocument").Id == first.Id
                && Property<WindowsStabilityReportDocument>(view, "DisplayedDocument").Language == "zh-CN"
                && Property<string>(view, "DisplayedPngPath").Contains("-dark-", StringComparison.Ordinal)
                && Find<TextBlock>(view, "ReportStatus").Text.Contains("失败", StringComparison.Ordinal)
                && Find<Button>(view, "RetryButton").Visibility == Visibility.Visible,
                "Failure must refresh the retained PNG to the requested language/theme and preserve failed status and retry.");
            fail = false;
            pause = false;
            release = null;
            Click(Find<Button>(view, "RetryButton"));
            await Until(() => !Property<bool>(window, "IsLoading"));
            var updated = Property<WindowsStabilityReportDocument>(window, "LoadedDocument");
            Check(updated.Id != first.Id && Find<Button>(view, "RetryButton").Visibility == Visibility.Collapsed,
                "A successful retry must publish the new report and hide the body actions.");

            pause = true;
            var closing = Open();
            await Until(() => Property<bool>(window, "IsLoading") && Find<Button>(view, "CancelButton").IsEnabled);
            window.Close();
            await closing;
            Check(Property<bool>(window, "IsClosed") && cancellations == 3, "Closing the report must cancel its in-flight generation.");
            Check(!Directory.EnumerateFiles(fixtureDirectory, "*.tmp").Any(), "The test must leave no incomplete report files.");
            Log("Automatic Full generation, duplicate-open reuse, cancellation/retry, failure preservation, deferred language/theme replay after cancellation and failure, toolbar removal, bilingual Light/Dark narrow preview, environment wrapping and close cancellation PASS.");
        }
        finally
        {
            if (!Property<bool>(window, "IsClosed")) window.Close();
            owner.Close();
        }
    }

    private static void SetLanguage(string language)
        => typeof(RuntimeLocalization).GetProperty(nameof(RuntimeLocalization.EffectiveLanguage)).SetValue(null, language);

    private static async Task CaptureAsync(FrameworkElement element, string name, bool dark)
    {
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(element);
        var buffer = await bitmap.GetPixelsAsync();
        var pixels = new byte[checked((int)buffer.Length)];
        using (var reader = DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
        // Native Mica is outside the XAML bitmap. Composite its transparent areas
        // over a representative background and label the captured artifact.
        byte[] background = dark ? [49, 34, 25] : [247, 241, 235];
        for (int index = 0; index < pixels.Length; index += 4)
        {
            double remaining = 1 - pixels[index + 3] / 255d;
            for (int channel = 0; channel < 3; channel++) pixels[index + channel] = (byte)Math.Min(255, Math.Round(pixels[index + channel] + background[channel] * remaining));
            pixels[index + 3] = 255;
        }
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync();
        var png = new byte[checked((int)stream.Size)];
        using (var reader = new DataReader(stream.GetInputStreamAt(0))) { await reader.LoadAsync((uint)png.Length); reader.ReadBytes(png); }
        File.WriteAllBytes(Path.Combine(Output, name), png);
        Log("CAPTURE " + name + ": XAML composited over representative background; native Mica is not captured.");
    }

    private static T Find<T>(FrameworkElement root, string name) where T : FrameworkElement => (T)root.FindName(name);
    private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name, Flags).GetValue(target);
    private static void Click(Button button) => ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Log(string value) => File.AppendAllText(LogPath, value + "\n");
    private static async Task Until(Func<bool> ready)
    {
        var timer = Stopwatch.StartNew();
        while (!ready()) { if (timer.Elapsed > TimeSpan.FromSeconds(45)) throw new TimeoutException("Isolated weekly UI did not reach the expected state."); await Task.Delay(25); }
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
