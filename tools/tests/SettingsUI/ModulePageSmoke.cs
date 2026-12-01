using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kit.AiHub.Contract;
using Kit.AiHub.Models;
using Kit.AIHubLib.Models;
using Kit.Settings.UI;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.ViewModels;
using Kit.Settings.UI.Views;
using ManagedCommon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media;
using CommunityToolkit.WinUI.Controls;

internal static class ModulePageSmoke
{
    [DllImport("Microsoft.WindowsAppRuntime.dll", ExactSpelling = true)]
    private static extern int WindowsAppRuntime_EnsureIsLoaded();

    private static readonly string Report = Path.Combine(Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_TEST_OUTPUT"), "module-pages-smoke.log");
    private static bool _aiHubStoreWritable = true;
    private static byte[] _coldGeneralValidSettings;
    private static readonly (ModuleType Module, Type Page)[] Modules =
    {
        (ModuleType.Awake, typeof(AwakePage)),
        (ModuleType.LightSwitch, typeof(LightSwitchPage)),
        (ModuleType.Localserver, typeof(LocalserverPage)),
        (ModuleType.UDPtest, typeof(UDPtestPage)),
        (ModuleType.AIHub, typeof(AIHubPage)),
    };

    [STAThread]
    private static void Main()
    {
        string aiHubSetupSkip = null;
        try
        {
            if (int.TryParse(Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_COLD_START_TAB"), out int coldStartTab))
                SettingsRepository<AIHubSettings>.GetInstance(SettingsUtils.Default).SettingsConfig.Properties.ActiveTabIndex.Value = coldStartTab;
            if (Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_DIAG") == "1")
            {
                RunStorageDiag();
            }

            try
            {
                string generalCold = Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_COLD_START_GENERAL");
                var store = new Kit.AiHub.Storage.AiHubSettingsStore();
                store.Update(config =>
                {
                    config.IsEnabled = generalCold is "Enabled" or "Failed";
                    if (!string.IsNullOrEmpty(generalCold))
                    {
                        config.Targets = AiHubConfig.CreateDefault().Targets;
                        foreach (var target in config.Targets)
                        {
                            target.BaseUrl = "https://example.invalid";
                            target.Model = "fixture-model";
                        }
                    }
                });
                if (generalCold == "Failed")
                {
                    _coldGeneralValidSettings = File.ReadAllBytes(store.SettingsFilePath);
                    File.WriteAllText(store.SettingsFilePath, "{invalid fixture settings");
                }
            }
            catch (Exception ex)
            {
                // Hosts that deny storage writes to freshly built test executables must not block the page assertions.
                _aiHubStoreWritable = false;
                aiHubSetupSkip = ex.GetType().Name;
            }

            Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);
            WindowsAppRuntime_EnsureIsLoaded();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            File.WriteAllText(Report, "Real WinUI page navigation and Utilities binding callbacks; in-memory Runner replies.\n");
            if (aiHubSetupSkip is not null)
            {
                File.AppendAllText(Report, "SETUP-SKIP: AI Hub storage writes are denied by this host (" + aiHubSetupSkip + "); running with the existing configuration.\n");
            }
        }
        catch (Exception ex)
        {
            CrashLog(ex, "Main");
            Environment.Exit(3);
        }

        Application.Start(_ =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                var app = new App();
                DispatcherQueue.GetForCurrentThread().TryEnqueue(async () =>
                {
                    await Task.Delay(1500);
                    try
                    {
                        await Run();
                        File.AppendAllText(Report, "PASS\n");
                        Environment.Exit(0);
                    }
                    catch (Exception ex)
                    {
                        File.AppendAllText(Report, ex.GetType().FullName + ": " + ex.Message + "\n" + ex.StackTrace + "\n");
                        Environment.Exit(1);
                    }
                });
            }
            catch (Exception ex)
            {
                CrashLog(ex, "AppStart");
                Environment.Exit(4);
            }
        });
    }

    private static void CrashLog(Exception ex, string stage)
    {
        var text = "CRASH[" + stage + "] " + ex + "\n";
        try { File.AppendAllText(Report, text); }
        catch { }
        try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "module-pages-smoke-crash.log"), text); }
        catch { }
    }

    private static void RunStorageDiag()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kit", "AiHub");

        void Step(string name, Action action)
        {
            try
            {
                action();
                File.AppendAllText(Report, "DIAG OK: " + name + "\n");
            }
            catch (Exception ex)
            {
                File.AppendAllText(Report, "DIAG FAIL: " + name + " -> " + ex.GetType().FullName + ": " + ex.Message + "\n");
            }
        }

        Step("plain-write", () =>
        {
            var path = Path.Combine(dir, "diag-plain.tmp");
            File.WriteAllText(path, "x");
            File.Delete(path);
        });
        Step("dotdot-write", () =>
        {
            var path = Path.Combine(dir, "..diag-dotdot.tmp");
            File.WriteAllText(path, "x");
            File.Delete(path);
        });
        Step("createnew-writethrough", () =>
        {
            var path = Path.Combine(dir, "..diag-exact.dat.tmp");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.WriteByte(1);
            }

            File.Delete(path);
        });
        Step("store-update", () => new Kit.AiHub.Storage.AiHubSettingsStore().Update(config => config.IsEnabled = false));
        Environment.Exit(7);
    }

    private static async Task Run()
    {
        string generalCold = Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_COLD_START_GENERAL");
        if (!string.IsNullOrEmpty(generalCold))
        {
            await CheckGeneralColdStart(generalCold is "Enabled" or "Failed", generalCold == "Failed");
            return;
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_COLD_START_TAB"), out int coldStartTab))
        {
            await CheckAiHubColdStart(coldStartTab);
            return;
        }

        CheckBackupUnderDataDirectory();
        CheckAuditOutputContract();
        // The wrapper restores these files. Keep save checks independent of the user's endpoints.
        try
        {
            new Kit.AiHub.Storage.AiHubSettingsStore().Update(config =>
            {
                config.IsEnabled = true;
                config.SelectedKernel = "codex";
                config.Targets = Kit.AiHub.Models.AiHubConfig.CreateDefault().Targets;
                foreach (var target in config.Targets)
                {
                    target.BaseUrl = "https://example.invalid/v1";
                }
                config.Targets[0].Mode = "responses";
                config.Targets[0].Effort = "max";
                config.Targets[1].Mode = "chat";
                config.Targets[1].Effort = "low";
            });
        }
        catch (Exception ex)
        {
            _aiHubStoreWritable = false;
            File.AppendAllText(Report, "SETUP-SKIP: AI Hub storage writes are denied by this host (" + ex.GetType().Name + "); continuing.\n");
        }
        var repository = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default);
        repository.StopWatching();
        repository.SettingsConfig = new GeneralSettings();
        foreach (var entry in Modules)
        {
            ModuleHelper.SetIsModuleEnabled(repository.SettingsConfig, entry.Module, false);
        }

        // The startup dashboard is now cached. Publish this fixture replacement just
        // as the Runner/settings watcher does, so existing subscribers see it too.
        repository.NotifySettingsChanged();

        int toggleMessages = 0;
        ShellPage.SetDefaultSndMessageCallback(message =>
        {
            using var json = JsonDocument.Parse(message);
            if (json.RootElement.TryGetProperty("module_status", out var states))
            {
                toggleMessages++;
                repository.SettingsConfig.Enabled.MergeFrom(JsonSerializer.Deserialize<EnabledModules>(states.GetRawText()));
                repository.NotifySettingsChanged();
            }
            else if (json.RootElement.TryGetProperty("general", out _))
            {
                throw new InvalidOperationException("A page refresh sent a general-settings command.");
            }
        });

        // First visit all pages while off, retaining UDPtest/AIHub/Localserver instances.
        foreach (var entry in Modules)
        {
            await NavigateAndCheck(entry.Page, false);
        }

        for (int cycle = 0; cycle < 2; cycle++)
        {
            foreach (bool enabled in new[] { true, false })
            {
                NavigationService.Navigate(typeof(DashboardPage));
                await Task.Delay(150);
                var dashboard = ((DashboardPage)NavigationService.Frame.Content).ViewModel;
                foreach (var entry in Modules)
                {
                    dashboard.AllModules.Single(item => item.Tag == entry.Module).IsEnabled = enabled;
                }

                await Task.Delay(150);
                foreach (var entry in Modules)
                {
                    await NavigateAndCheck(entry.Page, enabled);
                }
            }
        }

        if (toggleMessages != 20) throw new InvalidOperationException("Expected exactly 20 Utilities commands, got " + toggleMessages);
        File.AppendAllText(Report, "20 Utilities commands; 25 real page-state assertions; no commands from page refresh.\n");
        await UDPtestRenderingChecks.Run(Report);
        await LocalserverRenderingChecks.Run(Report);

        int generalMessages = 0;
        ShellPage.SetDefaultSndMessageCallback(message =>
        {
            using var json = JsonDocument.Parse(message);
            if (json.RootElement.TryGetProperty("general", out _) && ++generalMessages <= 8)
            {
                // Model the Runner's reply, bounding a regression so the test can report it.
                App.GetSettingsWindow().DispatcherQueue.TryEnqueue(() => ShellPage.ShellHandler.SignalGeneralDataUpdate());
            }
        });
        NavigationService.Navigate(typeof(GeneralPage));
        await Task.Delay(200);
        var generalPage = (GeneralPage)NavigationService.Frame.Content;
        var refreshedProperties = new List<string>();
        generalPage.ViewModel.PropertyChanged += (_, args) => refreshedProperties.Add(args.PropertyName);
        generalPage.RefreshEnabledState();
        generalPage.ViewModel.NotifyAllBackupAndRestoreProperties();
        await Task.Delay(1200);
        if (generalMessages != 0) throw new InvalidOperationException("General/backup status refresh echoed settings to the Runner: " + generalMessages);
        if (!refreshedProperties.Contains(nameof(GeneralViewModel.EnableDataDiagnostics)) ||
            !refreshedProperties.Contains(nameof(GeneralViewModel.LastSettingsBackupDate)) ||
            !refreshedProperties.Contains(nameof(GeneralViewModel.CurrentSettingMatchText)))
            throw new InvalidOperationException("General/backup status refresh did not notify the UI.");
        generalPage.ViewModel.EnableWarningsElevatedApps = !generalPage.ViewModel.EnableWarningsElevatedApps;
        await Task.Delay(1200);
        if (generalMessages != 1) throw new InvalidOperationException("One settings edit should produce one command after the Runner reply, got " + generalMessages);
        File.AppendAllText(Report, "General/backup status: UI notifications preserved, no IPC echoes, one command per settings edit.\n");
        var aiService = generalPage.ViewModel.AiServices;
        if (!aiService.CanToggle) throw new InvalidOperationException("The shared AI service toggle is disabled.");
        File.AppendAllText(Report, "General page AI service toggle: available.\n");
        await CheckAiServiceControls((GeneralPage)NavigationService.Frame.Content);
        if (generalMessages != 1) throw new InvalidOperationException("AI service toggles restarted the general-settings feedback loop.");
        await CheckAiHubPage(repository);
    }

    private static async Task CheckAiHubColdStart(int persistedTab)
    {
        // Seed the persisted choice before the first AI Hub page exists. Do not touch
        // the page's selector or ViewModel: a tab round trip would hide this defect.
        bool directRoute = Environment.GetEnvironmentVariable("KIT_MODULE_PAGE_COLD_START_DIRECT") == "1";
        if (directRoute && NavigationService.Frame.Content is not AIHubPage)
            throw new InvalidOperationException("The direct AI Hub startup route did not create its page.");
        if (!directRoute && !NavigationService.Navigate(typeof(AIHubPage)))
            throw new InvalidOperationException("Cold AI Hub navigation failed.");
        var page = (AIHubPage)NavigationService.Frame.Content;
        var sections = (Segmented)page.FindName("AiHubSections");
        File.AppendAllText(Report, $"AI Hub cold construction: directRoute={directRoute}; model={page.ViewModel.ActiveTabIndex}; selector={sections.SelectedIndex}.\n");
        for (int attempt = 0; attempt < 50 && !page.IsLoaded; attempt++) await Task.Delay(20);
        await Task.Delay(200);
        var score = (FrameworkElement)page.FindName("AuditScoreCard");
        var scroll = (ScrollViewer)page.FindName("AiHubContentScroll");
        var tabContent = (FrameworkElement)page.FindName("AiHubTabContent");
        FrameworkElement auditPanel = score;
        while (VisualTreeHelper.GetParent(auditPanel) is FrameworkElement parent && parent != tabContent)
            auditPanel = parent;
        int expectedTab = persistedTab is >= 0 and <= 2 ? persistedTab : 0;
        FrameworkElement expectedContent = expectedTab switch
        {
            1 => (FrameworkElement)page.FindName("OptimizationPanel"),
            2 => (FrameworkElement)page.FindName("TaskPolicyPanel"),
            _ => auditPanel,
        };
        bool effectivelyVisible = expectedContent is not null;
        for (DependencyObject element = expectedContent; element is FrameworkElement framework; element = VisualTreeHelper.GetParent(element))
            effectivelyVisible &= framework.Visibility == Visibility.Visible && framework.Opacity > 0;
        File.AppendAllText(Report, $"AI Hub cold first frame: persisted={persistedTab}; loaded={page.IsLoaded}; model={page.ViewModel.ActiveTabIndex}; selector={sections.SelectedIndex}; auditVisibility={auditPanel.Visibility}; auditSize={auditPanel.ActualWidth:F1}x{auditPanel.ActualHeight:F1}; scoreSize={score.ActualWidth:F1}x{score.ActualHeight:F1}; viewport={scroll.ViewportHeight:F1}; expectedContentSize={expectedContent?.ActualWidth:F1}x{expectedContent?.ActualHeight:F1}; effectiveVisible={effectivelyVisible}.\n");
        await RenderPage(page, $"aihub-cold-tab-{persistedTab}.png");
        if (!page.IsLoaded || sections.SelectedIndex != expectedTab || page.ViewModel.ActiveTabIndex != expectedTab || !effectivelyVisible ||
            expectedContent?.ActualHeight <= 0 || scroll.ViewportHeight <= 0)
            throw new InvalidOperationException("AI Hub cold first frame is empty or inconsistent before any tab selection.");
        File.AppendAllText(Report, "AI Hub cold first frame passed before any tab selection.\n");

        // Exercise the real selector after recording the untouched first frame. A
        // transient no-selection state must retain the valid model and saved tab.
        var repository = SettingsRepository<AIHubSettings>.GetInstance(SettingsUtils.Default);
        string settingsPath = SettingsUtils.Default.GetSettingsFilePath(AIHubSettings.ModuleName);
        byte[] settingsBefore = File.Exists(settingsPath) ? File.ReadAllBytes(settingsPath) : null;
        int moduleMessages = 0;
        int selectionEvents = 0;
        sections.SelectionChanged += (_, _) => selectionEvents++;
        ShellPage.SetDefaultSndMessageCallback(message =>
        {
            using var json = JsonDocument.Parse(message);
            if (json.RootElement.TryGetProperty("kit", out var modules) && modules.TryGetProperty("AIHub", out _))
                moduleMessages++;
        });
        sections.SelectedIndex = -1;
        await Task.Delay(200);
        bool contentRestored = expectedContent is not null && expectedContent.ActualHeight > 0;
        for (DependencyObject element = expectedContent; element is FrameworkElement framework; element = VisualTreeHelper.GetParent(element))
            contentRestored &= framework.Visibility == Visibility.Visible && framework.Opacity > 0;
        bool settingsUnchanged = settingsBefore is null
            ? !File.Exists(settingsPath)
            : File.Exists(settingsPath) && settingsBefore.SequenceEqual(File.ReadAllBytes(settingsPath));
        int storedTab = repository.SettingsConfig.Properties.ActiveTabIndex.Value;
        File.AppendAllText(Report, $"AI Hub no-selection recovery: events={selectionEvents}; model={page.ViewModel.ActiveTabIndex}; selector={sections.SelectedIndex}; storedTab={storedTab}; contentVisible={contentRestored}; moduleMessages={moduleMessages}; settingsUnchanged={settingsUnchanged}.\n");
        await RenderPage(page, $"aihub-no-selection-tab-{persistedTab}.png");
        if (selectionEvents == 0 || page.ViewModel.ActiveTabIndex != expectedTab || sections.SelectedIndex != expectedTab ||
            storedTab != expectedTab || !contentRestored || moduleMessages != 0 || !settingsUnchanged)
            throw new InvalidOperationException("AI Hub no-selection state changed the valid tab, persisted it, or left content empty.");
        File.AppendAllText(Report, "AI Hub selector no-selection recovery passed without a tab round trip or settings write.\n");
    }

    private static async Task CheckGeneralColdStart(bool enabled, bool failInitialLoad)
    {
        if (!_aiHubStoreWritable) throw new InvalidOperationException("Cold General settings requires a writable fixture store.");
        if (typeof(AiHubViewModel).GetField("_shared", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) != null)
            throw new InvalidOperationException("The AI service ViewModel was already initialized before the cold General test.");

        // Hold the actual storage mutex on a dedicated thread. This models a slow
        // initial read without delaying or replacing any production UI callback.
        var store = new Kit.AiHub.Storage.AiHubSettingsStore();
        var files = store.GetType().GetField("_files", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(store);
        string mutexName = (string)files.GetType().GetField("_mutexName", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(files);
        using var lockAcquired = new ManualResetEventSlim();
        using var releaseStorage = new ManualResetEventSlim();
        Exception lockError = null;
        var storageThread = new Thread(() =>
        {
            try
            {
                using var mutex = new Mutex(false, mutexName);
                if (!mutex.WaitOne(2000)) throw new TimeoutException("Fixture could not acquire the AI Hub storage mutex.");
                try
                {
                    lockAcquired.Set();
                    releaseStorage.Wait(8000);
                }
                finally { mutex.ReleaseMutex(); }
            }
            catch (Exception ex) { lockError = ex; lockAcquired.Set(); }
        }) { IsBackground = true, Name = "General cold storage fixture" };
        storageThread.Start();
        if (!lockAcquired.Wait(3000) || lockError != null)
            throw new InvalidOperationException("Cold General storage fixture failed.", lockError);

        GeneralPage page = null;
        double firstGroupHeight = 0;
        double firstDiagnosticsY = 0;
        bool initialSurfaceVisible = false;
        FrameworkElement settingsSurface = null;
        long presentationToken = 0;
        var firstPresentation = new TaskCompletionSource<(double Height, double DiagnosticsY)>(TaskCreationOptions.RunContinuationsAsynchronously);
        string firstLayout = string.Empty;
        try
        {
            if (!NavigationService.Navigate(typeof(GeneralPage))) throw new InvalidOperationException("Cold General navigation failed.");
            page = (GeneralPage)NavigationService.Frame.Content;
            var service = page.ViewModel.AiServices;
            for (int attempt = 0; attempt < 50 && !page.IsLoaded; attempt++) await Task.Delay(20);
            page.UpdateLayout();
            var surface = page.FindName("GeneralSettingsSurface") as FrameworkElement ?? (FrameworkElement)page.Content;
            var group = (FrameworkElement)page.FindName("AiServicesGroup");
            var diagnostics = (FrameworkElement)page.FindName("DiagnosticsGroup");
            initialSurfaceVisible = surface.Visibility == Visibility.Visible && surface.Opacity > 0;
            var aiSurface = (FrameworkElement)page.FindName("AiServiceSettingsSurface");
            var themeSelector = (ComboBox)page.FindName("ThemeSelector");
            var startupToggle = (ToggleSwitch)page.FindName("StartupToggle");
            if (!initialSurfaceVisible || !surface.IsHitTestVisible || !themeSelector.IsEnabled || !startupToggle.IsEnabled ||
                aiSurface.Opacity > 0 || aiSurface.IsHitTestVisible)
                throw new InvalidOperationException("Slow AI configuration must only hide the AI controls; appearance and startup settings remain usable.");
            firstGroupHeight = group.ActualHeight;
            firstDiagnosticsY = diagnostics.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y;
            var heartbeat = new TaskCompletionSource();
            page.DispatcherQueue.TryEnqueue(() => heartbeat.TrySetResult());
            if (await Task.WhenAny(heartbeat.Task, Task.Delay(1000)) != heartbeat.Task)
                throw new InvalidOperationException("The UI dispatcher is blocked during initial AI service settings load.");
            File.AppendAllText(Report, $"General cold first frame: persistedEnabled={enabled}; initializationComplete={service.Initialization.IsCompleted}; surfaceVisible={initialSurfaceVisible}; groupHeight={firstGroupHeight:F1}; diagnosticsY={firstDiagnosticsY:F1}; hubContent={service.HubContentVisibility}; dispatcherResponsive=True.\n");
            await RenderPage(page, "general-cold-first-frame.png");
            if (service.Initialization.IsCompleted)
                throw new InvalidOperationException("The cold General snapshot did not capture the pending initial configuration read.");
            settingsSurface = aiSurface;
            presentationToken = aiSurface.RegisterPropertyChangedCallback(UIElement.OpacityProperty, (sender, property) =>
            {
                if (aiSurface.Opacity > 0 && !firstPresentation.Task.IsCompleted)
                {
                    // Capture the actual reveal callback, without a polling delay or
                    // forcing another layout that could conceal the first-frame race.
                    firstPresentation.TrySetResult((group.ActualHeight,
                        diagnostics.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y));
                    firstLayout = CaptureGeneralColdLayout(page, "reveal-callback");
                }
            });
        }
        finally
        {
            releaseStorage.Set();
            storageThread.Join(2000);
        }

        (double Height, double DiagnosticsY) presented;
        try
        {
            await page.ViewModel.AiServices.Initialization;
            if (await Task.WhenAny(firstPresentation.Task, Task.Delay(2000)) != firstPresentation.Task)
                throw new InvalidOperationException("The AI section did not present its initialized content.");
            presented = await firstPresentation.Task;
        }
        finally
        {
            settingsSurface.UnregisterPropertyChangedCallback(UIElement.OpacityProperty, presentationToken);
        }
        var aiGroup = (FrameworkElement)page.FindName("AiServicesGroup");
        var diagnosticsGroup = (FrameworkElement)page.FindName("DiagnosticsGroup");
        double displayedHeight = presented.Height;
        double displayedY = presented.DiagnosticsY;
        await RenderPage(aiGroup, "general-cold-first-content.png");
        await Task.Delay(600);
        page.UpdateLayout();
        double stableHeight = aiGroup.ActualHeight;
        double stableY = diagnosticsGroup.TransformToVisual(page).TransformPoint(new Windows.Foundation.Point()).Y;
        File.AppendAllText(Report, firstLayout + CaptureGeneralColdLayout(page, "settled-content"));
        await RenderPage(aiGroup, "general-cold-settled-content.png");
        var expanders = new[] { "AiKernelSettingsExpander", "AiMainEndpointExpander", "AiFallbackEndpointExpander", "AiPolicyRulesExpander" }
            .Select(name => (SettingsExpander)page.FindName(name)).ToArray();
        bool expanded = expanders.Any(expander => expander.IsExpanded);
        var actualService = page.ViewModel.AiServices;
        File.AppendAllText(Report, $"General cold loaded: enabled={actualService.IsEnabled}; canToggle={actualService.CanToggle}; canEdit={actualService.CanEdit}; groupHeight={displayedHeight:F1}->{stableHeight:F1}; diagnosticsY={displayedY:F1}->{stableY:F1}; initialHeightDelta={displayedHeight - firstGroupHeight:F1}; initialPositionDelta={displayedY - firstDiagnosticsY:F1}; anyExpanded={expanded}.\n");
        if (!initialSurfaceVisible || settingsSurface.Opacity <= 0 ||
            (!failInitialLoad && (!actualService.CanToggle || actualService.IsEnabled != enabled)) ||
            expanded || displayedHeight <= 0 || Math.Abs(displayedHeight - stableHeight) > 1 || Math.Abs(displayedY - stableY) > 1)
            throw new InvalidOperationException("The AI section displayed a provisional configuration or moved after its first completed presentation.");

        if (failInitialLoad)
        {
            var retry = Descendants(page).OfType<Button>().Single(control => AutomationProperties.GetAutomationId(control) == "AiHub_RetryConfigurationButton");
            var failureInfo = Descendants(page).OfType<InfoBar>().Single(control => ReferenceEquals(control.ActionButton, retry));
            if (actualService.CanToggle || !actualService.CanRetryConfiguration || !actualService.IsStatusOpen ||
                failureInfo.IsClosable || !retry.IsEnabled || Ancestors(retry).OfType<FrameworkElement>().Any(element => element.Visibility != Visibility.Visible || element.Opacity <= 0))
                throw new InvalidOperationException("Failed AI service initialization did not expose a visible, usable retry.");
            File.WriteAllBytes(store.SettingsFilePath, _coldGeneralValidSettings);
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(retry).Invoke();
            await actualService.Initialization;
            for (int attempt = 0; attempt < 100 && !actualService.PoliciesLoaded; attempt++) await Task.Delay(20);
            var policyEditor = (TextBox)page.FindName("AiPolicyContentBox");
            if (!actualService.CanToggle || !actualService.CanEdit || actualService.CanRetryConfiguration || !actualService.IsEnabled ||
                !actualService.PoliciesLoaded || !actualService.CanEditPolicies || policyEditor.IsReadOnly || !failureInfo.IsClosable)
                throw new InvalidOperationException("Retry did not recover editable AI service settings after the read error was removed.");
            await RenderPage(aiGroup, "general-cold-retry-recovered.png");
            File.AppendAllText(Report, "General failed initialization: error and retry visible; real retry recovered enabled settings and editable global policy before toggling.\n");
        }

        // Only after verifying untouched first presentation, exercise real toggles.
        var toggle = Descendants(page).OfType<ToggleSwitch>().Single(control => AutomationProperties.GetAutomationId(control) == "Toggle_AiHub");
        for (int cycle = 0; cycle < 2; cycle++)
        {
            toggle.IsOn = !toggle.IsOn;
            await Task.Delay(200);
            bool expected = cycle == 0 ? !enabled : enabled;
            if (actualService.IsEnabled != expected || actualService.HubContentVisibility != (expected ? Visibility.Visible : Visibility.Collapsed) ||
                expanders.Any(expander => expander.IsExpanded))
                throw new InvalidOperationException("The AI service toggle or collapsed editor state changed after cold initialization.");
        }
        File.AppendAllText(Report, "General settings were usable during the blocked AI read; the AI section presented stable content and real toggles preserved collapsed editors.\n");
        await CheckGeneralExpansionLayout(page);
    }

    private static async Task CheckGeneralExpansionLayout(GeneralPage page)
    {
        var surface = (Kit.Settings.UI.Controls.SettingsPageControl)page.FindName("GeneralSettingsSurface");
        var groups = Descendants(page).OfType<Kit.Settings.UI.Controls.SettingsGroup>().ToArray();
        if (surface.ModuleContent is not Panel root || root.ChildrenTransitions?.Count > 0 ||
            groups.Any(group => group.ItemsPanelRoot?.ChildrenTransitions?.Count > 0))
            throw new InvalidOperationException("General settings must not reposition each section while an inner expander changes height.");
        foreach (string name in new[] { "AiMainEndpointExpander", "AiFallbackEndpointExpander", "AiPolicyRulesExpander" })
        {
            var expander = (SettingsExpander)page.FindName(name);
            var diagnostics = (FrameworkElement)page.FindName("DiagnosticsGroup");
            for (int round = 0; round < 3; round++)
            {
                foreach (bool expanded in new[] { true, false })
                {
                    expander.IsExpanded = expanded;
                    await Task.Delay(250);
                    double position = diagnostics.TransformToVisual(page).TransformPoint(default).Y;
                    await Task.Delay(100);
                    double settled = diagnostics.TransformToVisual(page).TransformPoint(default).Y;
                    if (Math.Abs(position - settled) > 1 || !surface.IsHitTestVisible || surface.Opacity != 1)
                        throw new InvalidOperationException($"General layout continued moving after {name} expanded={expanded}: {position}->{settled}.");
                }
            }
        }
        File.AppendAllText(Report, "General repeated endpoint/policy expansion: no section reposition transitions or delayed layout movement.\n");
    }

    private static string CaptureGeneralColdLayout(GeneralPage page, string phase)
    {
        var lines = new List<string>();
        foreach (string name in new[] { "GeneralSettingsSurface", "AiServicesGroup", "GeneralPageAiHubMasterCard", "AiServiceStatusCard", "AiKernelSettingsExpander", "AiMainEndpointExpander", "AiFallbackEndpointExpander", "AiPolicyRulesExpander" })
        {
            if (page.FindName(name) is not FrameworkElement element) continue;
            string enabled = element is Control control ? control.IsEnabled.ToString() : "n/a";
            lines.Add($"General layout {phase}: {name}={element.ActualWidth:F1}x{element.ActualHeight:F1}; desired={element.DesiredSize.Width:F1}x{element.DesiredSize.Height:F1}; enabled={enabled}.\n");
        }

        return string.Concat(lines);
    }

    private static void CheckBackupUnderDataDirectory()
    {
        string parent = Path.Combine(Path.GetTempPath(), "Kit.Backup.Tests");
        string root = Path.Combine(parent, Guid.NewGuid().ToString("N"));
        string backup = Path.Combine(root, "Backup");
        Directory.CreateDirectory(backup);
        File.WriteAllText(Path.Combine(root, "settings.json"), "{\"fixture\":true}");
        // A nested backup must neither be read nor included, even if it contains invalid JSON.
        File.WriteAllText(Path.Combine(backup, "settings.json"), "not json");
        try
        {
            var service = SettingsBackupAndRestoreUtils.Instance;
            var preview = service.BackupSettings(root, backup, dryRun: true);
            if (!preview.Success || Directory.GetFiles(backup, "*.ptb").Length != 0)
            {
                throw new InvalidOperationException("Backup preview must succeed without writing an archive.");
            }

            var result = service.BackupSettings(root, backup, dryRun: false);
            if (!result.Success)
            {
                throw new InvalidOperationException("Backup under the app data directory failed: " + result.Message);
            }

            string archive = Directory.GetFiles(backup, "*.ptb").Single();
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count != 2 || zip.GetEntry("settings.json") == null || zip.GetEntry("manifest.json") == null)
                {
                    throw new InvalidOperationException("The backup must contain settings and manifest only.");
                }
            }

            var unchanged = service.BackupSettings(root, backup, dryRun: true);
            if (unchanged.Success || !unchanged.LastBackupExists || unchanged.Message != "General_SettingsBackupAndRestore_NothingToBackup")
            {
                throw new InvalidOperationException("Backup comparison must use the selected backup directory.");
            }

            if (service.BackupSettings(root, root, dryRun: true).Success ||
                service.BackupSettings(root, Path.Combine(root, "Settings"), dryRun: true).Success)
            {
                throw new InvalidOperationException("Only the dedicated Backup subtree is allowed inside app data.");
            }

            File.AppendAllText(Report, "Backup: in-data archive, recursion exclusion, dry run and previous-backup comparison PASS\n");
        }
        finally
        {
            string resolved = Path.GetFullPath(root);
            if (Path.GetDirectoryName(resolved) != Path.GetFullPath(parent) || !Guid.TryParseExact(Path.GetFileName(resolved), "N", out _))
            {
                throw new InvalidOperationException("Unexpected backup fixture path.");
            }

            Directory.Delete(resolved, recursive: true);
        }
    }

    private static void CheckAuditOutputContract()
    {
        var validate = typeof(AiHubAuditAnalysisService).GetMethod("ValidateOutput", BindingFlags.Static | BindingFlags.NonPublic);
        var readResult = typeof(AiHubAuditAnalysisService).GetMethod("ReadAnalysisResult", BindingFlags.Static | BindingFlags.NonPublic);
        var ids = new HashSet<string>(StringComparer.Ordinal) { "item-000001" };
        var issue = new AuditIssue
        {
            Key = "fixture", EventRef = "item-000001", EventId = "1000", Severity = "Medium", Occurrences = 1,
            RelatedEventRefs = new List<string> { "item-000001" },
            Title = "Fixture title", TitleZh = "测试标题", Description = "Fixture evidence", DescriptionZh = "测试证据",
            RootCause = "Unknown cause", RootCauseZh = "原因未知", Recommendation = "Review evidence", RecommendationZh = "检查证据",
        };
        var output = new AuditIssueContainer { Issues = new List<AuditIssue> { issue } };
        string validJson = JsonSerializer.Serialize(output, AIHubLibJsonContext.Default.AuditIssueContainer);
        if (!(bool)validate.Invoke(null, new object[] { output, ids })) throw new InvalidOperationException("Valid audit evidence was rejected.");
        foreach (Action<AuditIssue> invalidate in new Action<AuditIssue>[]
        {
            item => item.EventRef = "event-3",
            item => item.RelatedEventRefs = new List<string> { "unknown-reference" },
            item => item.RelatedEventRefs.Clear(),
            item => item.Severity = "medium",
            item => item.Occurrences = 0,
            item => item.Key = new string('x', 49),
            item => item.TitleZh = string.Empty,
            item => item.Recommendation = new string('x', 8193),
        })
        {
            var invalid = JsonSerializer.Deserialize(validJson, AIHubLibJsonContext.Default.AuditIssueContainer);
            invalidate(invalid.Issues[0]);
            if ((bool)validate.Invoke(null, new object[] { invalid, ids })) throw new InvalidOperationException("Invalid audit evidence passed validation.");
        }

        var partial = new AiTaskResult<AuditIssueContainer>
        {
            IsSuccess = false, ErrorCode = AiErrorCode.PolicyViolation, Payload = output, CompletedBatches = 1, TotalBatches = 7,
        };
        var retained = (AiHubAuditAnalysisService.AuditAnalysisResult)readResult.Invoke(null, new object[] { partial, "smoke" });
        if (retained.Issues.Count != 1 || !retained.IsPartial || !retained.Failure.Contains("1/7"))
            throw new InvalidOperationException("Partial audit results or their incomplete status were lost.");
        var failed = new AiTaskResult<AuditIssueContainer> { ErrorCode = AiErrorCode.EndpointFailed, TotalBatches = 7 };
        var rejected = (AiHubAuditAnalysisService.AuditAnalysisResult)readResult.Invoke(null, new object[] { failed, "smoke" });
        if (rejected.Issues != null || rejected.IsPartial || rejected.Failure == null)
            throw new InvalidOperationException("Failed audit result was presented as usable.");
        var successful = new AiTaskResult<AuditIssueContainer> { IsSuccess = true, Payload = output, CompletedBatches = 7, TotalBatches = 7 };
        var completed = (AiHubAuditAnalysisService.AuditAnalysisResult)readResult.Invoke(null, new object[] { successful, "smoke" });
        if (completed.IsPartial || completed.Failure != null || !retained.IsPartial || !retained.Failure.Contains("1/7") || rejected.Failure == null)
            throw new InvalidOperationException("Successful audit retained stale failure state.");
        CheckAuditAuthenticationFailures(readResult, output);
        File.AppendAllText(Report, "Audit output: real reference/bilingual/severity/size validation, partial retention and failure reset passed.\n");
    }

    private static void CheckAuditAuthenticationFailures(MethodInfo readResult, AuditIssueContainer output)
    {
        const string rawError = "provider-secret https://private.example/?api_key=do-not-display";
        var cultureBefore = CultureInfo.CurrentUICulture;
        try
        {
            foreach (string language in new[] { "en-US", "zh-CN" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                foreach (string route in new[] { "main", "fallback" })
                foreach (bool partial in new[] { false, true })
                {
                    var nativeFailure = new AiTaskResult<AuditIssueContainer>
                    {
                        ErrorCode = AiErrorCode.InvalidConfiguration, ErrorMessage = rawError,
                        FailureRoute = route, UsedRoute = route == "main" ? "fallback" : "main",
                        CompletedBatches = partial ? 2 : 0, TotalBatches = 7, Payload = partial ? output : null,
                        Diagnostics = new AiRouteDiagnostics
                        {
                            Reason = "Authentication", HttpStatusCode = 401, Phase = "completed", NativeRetryCount = 2,
                            NativeRetryLimit = 4, ContextWindowTokens = 256000, ElapsedMilliseconds = 1500,
                        },
                    };
                    var result = Read(nativeFailure);
                    string expectedRoute = route == "main" ? "Main" : "Fallback";
                    string hint = language == "zh-CN" ? "身份验证失败" : "Authentication failed";
                    string connection = language == "zh-CN" ? "保存后运行“测试连接”" : "save and run Test connection";
                    if (result.IsPartial != partial || (partial ? result.Issues?.Count != 1 : result.Issues != null) ||
                        !result.Failure.Contains(hint, StringComparison.Ordinal) || !result.Failure.Contains(connection, StringComparison.Ordinal) ||
                        !result.Failure.Contains(expectedRoute, StringComparison.Ordinal) || !result.Failure.Contains("HTTP 401", StringComparison.Ordinal) ||
                        !result.Failure.Contains("API key", StringComparison.Ordinal) || !result.Failure.Contains("failureRoute=" + expectedRoute, StringComparison.Ordinal) ||
                        !result.Failure.Contains("reason=Authentication", StringComparison.Ordinal) || !result.Failure.Contains("nativeRetries=2/4", StringComparison.Ordinal) ||
                        !result.Failure.Contains(partial ? "2/7" : "0/7", StringComparison.Ordinal) || result.Failure.Contains(rawError, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Typed authentication guidance lost its route, language, safe diagnostics or partial-result state.");
                    }
                }

                var unknownRoute = Read(new AiTaskResult<AuditIssueContainer>
                {
                    ErrorCode = AiErrorCode.InvalidConfiguration, FailureRoute = rawError, UsedRoute = "main", ErrorMessage = rawError,
                    Diagnostics = new AiRouteDiagnostics { HttpStatusCode = 401, Reason = rawError, Phase = rawError },
                });
                if (!unknownRoute.Failure.Contains("failureRoute=unknown", StringComparison.Ordinal) ||
                    !unknownRoute.Failure.Contains("HTTP 401", StringComparison.Ordinal) || unknownRoute.Failure.Contains(rawError, StringComparison.Ordinal) ||
                    unknownRoute.Failure.Contains("failureRoute=Main", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("An unknown failure route must stay unknown and raw provider values must stay hidden.");
                }

                var reasonOnly = Read(new AiTaskResult<AuditIssueContainer>
                {
                    ErrorCode = AiErrorCode.InvalidConfiguration, FailureRoute = "Main",
                    Diagnostics = new AiRouteDiagnostics { Reason = "Authentication" },
                });
                if (!reasonOnly.Failure.Contains("API key", StringComparison.Ordinal) || reasonOnly.Failure.Contains("HTTP 401", StringComparison.Ordinal))
                    throw new InvalidOperationException("Authentication guidance must not invent an unreported HTTP status.");

                var unrelated = Read(new AiTaskResult<AuditIssueContainer>
                {
                    ErrorCode = AiErrorCode.EndpointFailed, FailureRoute = "fallback", ErrorMessage = "Authentication HTTP 401 " + rawError,
                    Diagnostics = new AiRouteDiagnostics { HttpStatusCode = 503, Reason = "ServerError" },
                });
                if (unrelated.Failure.Contains("API key", StringComparison.Ordinal) || unrelated.Failure.Contains("Authentication", StringComparison.Ordinal) ||
                    unrelated.Failure.Contains(rawError, StringComparison.Ordinal) || !unrelated.Failure.Contains("reason=ServerError", StringComparison.Ordinal))
                    throw new InvalidOperationException("Raw provider text must not classify an unrelated typed failure as authentication.");

                var success = Read(new AiTaskResult<AuditIssueContainer>
                {
                    IsSuccess = true, Payload = output, FailureRoute = "main",
                    Diagnostics = new AiRouteDiagnostics { HttpStatusCode = 401, Reason = "Authentication" },
                });
                if (success.Failure != null || success.IsPartial || success.Issues?.Count != 1)
                    throw new InvalidOperationException("A successful result must not show stale authentication diagnostics.");
            }
        }
        finally { CultureInfo.CurrentUICulture = cultureBefore; }

        File.AppendAllText(Report, "Audit authentication: Main/Fallback, bilingual recovery guidance, partial retention, unknown routes, safe metadata and success reset PASS\n");

        AiHubAuditAnalysisService.AuditAnalysisResult Read(AiTaskResult<AuditIssueContainer> result) =>
            (AiHubAuditAnalysisService.AuditAnalysisResult)readResult.Invoke(null, new object[] { result, "smoke-auth" });
    }

    private static async Task CheckAuditWorkflowStates(AIHubPage page)
    {
        var vm = page.ViewModel;
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(AIHubPageViewModel);
        var model = (ScanProgressModel)type.GetField("_auditProgress", instance).GetValue(vm);
        var optimizationModel = (ScanProgressModel)type.GetField("_scanProgress", instance).GetValue(vm);
        int previousTab = vm.ActiveTabIndex;
        double previousOptimizationProgress = vm.OptimizationProgress;
        var previousAudit = type.GetField("_auditCts", instance).GetValue(vm);
        var previousOptimization = type.GetField("_optimizationCts", instance).GetValue(vm);
        var progressFields = new[] { "_auditDetailedPercent", "_auditWasDeepAnalysis", "_auditIncomplete" }
            .ToDictionary(name => name, name => type.GetField(name, instance).GetValue(vm));
        using var auditCancellation = new CancellationTokenSource();
        using var optimizationCancellation = new CancellationTokenSource();
        using var nextOptimizationCancellation = new CancellationTokenSource();
        try
        {
            vm.ActiveTabIndex = 0;
            type.GetField("_auditCts", instance).SetValue(vm, auditCancellation);
            type.GetField("_optimizationCts", instance).SetValue(vm, optimizationCancellation);
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, true);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.Scanning);
            model.Reset();
            type.GetField("_auditWasDeepAnalysis", instance).SetValue(vm, false);
            type.GetField("_auditIncomplete", instance).SetValue(vm, false);
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Collect event logs", true });
            type.GetMethod("ApplyAuditCollectionProgress", instance).Invoke(vm, new object[]
            {
                new Kit.AIHubLib.Services.EventCollectionProgress("Application", 2, 4, 12, 32, true, false),
            });
            await Task.Delay(100);
            var bar = (ProgressBar)page.FindName("AuditWorkflowProgress");
            var status = (TextBlock)page.FindName("AuditWorkflowStatus");
            if (bar.IsIndeterminate || Math.Abs(bar.Value - 15) > 0.01 || status.Text != vm.AuditStatusText || !status.Text.Contains("2/4"))
                throw new InvalidOperationException("Collected channel counts are not bound to the shared audit progress bar.");
            model.CompleteStage("Collect event logs");
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Analyze findings", true });
            type.GetMethod("ApplyAuditAiProgress", instance).Invoke(vm, new object[] { new AiTaskProgress("Prepare", "Preparing analysis", 0, 0) });

            var captured = new CapturedProgress();
            var progressType = typeof(AiHubAuditAnalysisService).GetNestedType("AuditProgress", BindingFlags.NonPublic);
            var progress = (IProgress<AiTaskProgress>)Activator.CreateInstance(progressType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null, args: new object[] { "smoke", Stopwatch.StartNew(), captured }, culture: null);
            progress.Report(new AiTaskProgress("Route", "request-fixture; provider text must not appear", 1, 7)
            {
                BatchIndex = 2, Route = "Main", Activity = "retrying", RetryCount = 2,
                ActiveBatches = 1, QueuedBatches = 5, ElapsedMilliseconds = 61_000,
            });
            if (captured.Value.Stage != "Route" || captured.Value.CompletedBatches != 1 || captured.Value.TotalBatches != 7)
                throw new InvalidOperationException("Audit progress translation lost its typed phase or batch counts.");
            if (!captured.Message.Contains("1/7") || captured.Message.Contains("request-fixture") || captured.Message.Contains("StreamDisconnected"))
                throw new InvalidOperationException("Audit retry progress omitted batch counts or exposed diagnostic details.");
            if (!captured.Message.Contains("Retrying connection") && !captured.Message.Contains("连接重试中"))
                throw new InvalidOperationException("Typed retry progress did not reach the audit status.");
            if (captured.Value.RetryCount != 2 || captured.Value.ActiveBatches != 1 || captured.Value.QueuedBatches != 5 || captured.Value.Route != "Main")
                throw new InvalidOperationException("Audit progress translation dropped live scheduler state.");
            progress.Report(new AiTaskProgress("Failover", "request=request-fixture, reason=RouteTimeout", 1, 7)
            {
                BatchIndex = 2, Route = "Fallback", ActiveBatches = 1, QueuedBatches = 5,
            });
            if ((!captured.Message.Contains("Switching to fallback") && !captured.Message.Contains("正在切换备用服务"))
                || !captured.Message.Contains("1/7") || captured.Message.Contains("request-fixture") || captured.Message.Contains("RouteTimeout")
                || captured.Message.Contains("Retrying connection") || captured.Message.Contains("连接重试中"))
                throw new InvalidOperationException("Audit failover status omitted the fallback message or retained retry/diagnostic details.");
            type.GetProperty(nameof(vm.AuditStatusText)).SetValue(vm, captured.Message);
            await Task.Delay(100);
            if (!bar.IsIndeterminate || vm.SidebarWorkflowPercentText == "50%" || status.Text != captured.Message)
                throw new InvalidOperationException("AI audit progress is still fixed at 50% or its batch status is not bound.");
            var applyAiProgress = type.GetMethod("ApplyAuditAiProgress", instance);
            applyAiProgress.Invoke(vm, new object[] { captured.Value });
            await Task.Delay(100);
            if (bar.IsIndeterminate || Math.Abs(bar.Value - (30 + (65.0 / 7))) > 0.01 || status.Text != captured.Message)
                throw new InvalidOperationException("Known AI batch counts did not replace indeterminate progress.");
            applyAiProgress.Invoke(vm, new object[] { new AiTaskProgress("Validate", "Validated 3/7", 3, 7) });
            double validatedPercent = vm.SidebarWorkflowPercent;
            applyAiProgress.Invoke(vm, new object[] { new AiTaskProgress("Queue", "Queued batch", 1, 7) });
            if (vm.SidebarWorkflowPercent != validatedPercent || validatedPercent <= 30 || validatedPercent >= 100)
                throw new InvalidOperationException("Out-of-order batch progress regressed or prematurely completed the audit.");

            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, false);
            type.GetField("_auditWasDeepAnalysis", instance).SetValue(vm, true);
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, true);
            model.Reset();
            model.CompleteStage("Collect event logs");
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Analyze findings", true });
            await Task.Delay(100);
            if (!bar.IsIndeterminate || !vm.SidebarWorkflowVisible)
                throw new InvalidOperationException("Deep analysis with unknown batch count did not use the shared indeterminate bar.");
            applyAiProgress.Invoke(vm, new object[] { new AiTaskProgress("Validate", "Deep analysis 2/4", 2, 4) });
            type.GetField("_auditIncomplete", instance).SetValue(vm, true);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.SelectingTargets);
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, false);
            await Task.Delay(100);
            if (bar.IsIndeterminate || Math.Abs(bar.Value - 47.5) > 0.01 ||
                (vm.SidebarWorkflowTitle != "Partially completed" && vm.SidebarWorkflowTitle != "部分完成"))
                throw new InvalidOperationException("Partial deep analysis was displayed as fully complete.");
            type.GetField("_auditIncomplete", instance).SetValue(vm, false);
            type.GetMethod("EndStage", instance).Invoke(vm, new object[] { "Analyze findings", true });
            type.GetMethod("EndStage", instance).Invoke(vm, new object[] { "Finish", true });
            await Task.Delay(100);
            if (bar.Value != 100 || bar.IsIndeterminate ||
                (vm.SidebarWorkflowTitle != "AI analysis complete" && vm.SidebarWorkflowTitle != "AI 分析完成"))
                throw new InvalidOperationException("Successful deep analysis did not complete the shared bar.");
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Analyze findings", true });
            type.GetField("_auditIncomplete", instance).SetValue(vm, true);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.Failed);
            await Task.Delay(100);
            if (bar.Value >= 100 || bar.IsIndeterminate || vm.SidebarWorkflowGlyph == "\uE73E")
                throw new InvalidOperationException("Failed deep analysis retained success progress or its success glyph.");

            type.GetField("_auditWasDeepAnalysis", instance).SetValue(vm, false);
            type.GetField("_auditIncomplete", instance).SetValue(vm, false);
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, true);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.Scanning);
            model.Reset();
            model.CompleteStage("Collect event logs");
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Analyze findings", true });
            if (!vm.ScanAllCommand.CanExecute(null) || !vm.ScanDownloadsCommand.CanExecute(null) || !vm.ScanTemporaryFilesCommand.CanExecute(null))
                throw new InvalidOperationException("A running audit still disables Optimization scans.");
            type.GetProperty(nameof(vm.SelectedCandidatesCount)).SetValue(vm, 1);
            if (!vm.CanExecuteOptimization)
                throw new InvalidOperationException("A running audit still disables confirmed Optimization execution.");
            type.GetProperty(nameof(vm.SelectedCandidatesCount)).SetValue(vm, 0);

            type.GetProperty(nameof(vm.IsOptimizing)).SetValue(vm, true);
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, false);
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, false);
            if (!vm.FastScanCommand.CanExecute(null) || !vm.FullScanCommand.CanExecute(null))
                throw new InvalidOperationException("A running Optimization still disables audit commands.");
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, true);
            type.GetMethod("ResetScanProgress", instance).Invoke(vm, null);
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Scan Downloads", false });
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.Scanning);
            if (model.CurrentStage != "Analyze findings" || vm.AuditPhase != ScanPhase.Scanning || !vm.IsAuditProgressIndeterminate)
                throw new InvalidOperationException("Optimization startup overwrote audit progress.");

            vm.CancelOptimizationCommand.Execute(null);
            if (!optimizationCancellation.IsCancellationRequested || auditCancellation.IsCancellationRequested)
                throw new InvalidOperationException("Optimization cancellation reached the audit lifetime.");
            type.GetMethod("StopOptimization", instance).Invoke(vm, new object[] { true });
            if (!vm.IsAuditing || vm.AuditPhase != ScanPhase.Scanning || model.CurrentStage != "Analyze findings")
                throw new InvalidOperationException("Stopping Optimization changed the audit state.");

            type.GetField("_optimizationCts", instance).SetValue(vm, nextOptimizationCancellation);
            type.GetMethod("BeginStage", instance).Invoke(vm, new object[] { "Scan Downloads", false });
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.Scanning);
            vm.CancelAuditCommand.Execute(null);
            if (!auditCancellation.IsCancellationRequested || nextOptimizationCancellation.IsCancellationRequested)
                throw new InvalidOperationException("Audit cancellation reached the Optimization lifetime.");
            type.GetMethod("StopAudit", instance).Invoke(vm, new object[] { true });
            await Task.Delay(100);
            if (vm.IsAuditing || bar.IsIndeterminate || vm.SidebarWorkflowPercent != 0 || vm.AuditPhase != ScanPhase.Idle)
                throw new InvalidOperationException("Cancelled audit retained a scanning state.");
            if (!vm.IsOptimizing || !vm.IsScanning || optimizationModel.CurrentStage != "Scan Downloads")
                throw new InvalidOperationException("Stopping the audit changed Optimization progress.");
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, true);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.Scanning);
            type.GetMethod("StopAudit", instance).Invoke(vm, new object[] { false });
            if (vm.IsAuditing || vm.AuditPhase != ScanPhase.Failed || vm.StatusSeverity != InfoBarSeverity.Error || !vm.IsScanning || vm.SidebarWorkflowPercent >= 100)
                throw new InvalidOperationException("Audit failure changed the independent Optimization phase.");

            foreach (string outcome in new[] { "failed", "partial", "ok" })
            {
                type.GetMethod("FinishAuditStatus", instance).Invoke(vm, new object[] { 80, 8, outcome, Array.Empty<string>() });
                var expected = outcome == "ok" ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
                if (vm.StatusSeverity != expected || vm.StatusMessage != vm.AuditStatusText)
                    throw new InvalidOperationException("Audit completion overwrote an AI failure or partial warning.");
            }

            type.GetMethod("ShowStatus", instance).Invoke(vm, new object[] { "audit result", InfoBarSeverity.Warning, false });
            type.GetMethod("ShowStatus", instance).Invoke(vm, new object[] { "optimization result", InfoBarSeverity.Success, true });
            if (vm.StatusMessage != "audit result" || vm.StatusSeverity != InfoBarSeverity.Warning)
                throw new InvalidOperationException("Background Optimization overwrote the audit banner.");
            vm.ActiveTabIndex = 1;
            if (vm.StatusMessage != "optimization result" || vm.StatusSeverity != InfoBarSeverity.Success || !vm.IsStatusOpen)
                throw new InvalidOperationException("Optimization banner was not retained when switching tabs.");
            vm.IsStatusOpen = false;
            vm.ActiveTabIndex = 0;
            if (vm.StatusMessage != "audit result" || !vm.IsStatusOpen)
                throw new InvalidOperationException("Closing the Optimization banner closed the audit banner.");

            bool IsShown(DependencyObject element)
            {
                for (; element != null; element = VisualTreeHelper.GetParent(element))
                    if (element is UIElement ui && ui.Visibility == Visibility.Collapsed) return false;
                return true;
            }
            var auditCard = (FrameworkElement)page.FindName("AuditWorkflowCard");
            var optimizationCard = (FrameworkElement)page.FindName("OptimizationWorkflowCard");
            var optimizationBar = (ProgressBar)page.FindName("OptimizationWorkflowProgress");
            var optimizationStatus = (TextBlock)page.FindName("OptimizationWorkflowStatus");
            model.CompleteAll();
            type.GetField("_auditDetailedPercent", instance).SetValue(vm, (double?)100);
            type.GetField("_auditIncomplete", instance).SetValue(vm, false);
            type.GetProperty(nameof(vm.AuditStatusText)).SetValue(vm, "Audit completed. Health score 97/100; 2 findings.");
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.SelectingTargets);
            type.GetMethod("ResetScanProgress", instance).Invoke(vm, null);
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.Scanning);
            vm.ActiveTabIndex = 1;
            foreach (string message in new[] { "Scanning Downloads root...", "Scanning cache locations...", "AI analysis (2/7 batches)", "Main route did not complete. Reviewing with Fallback..." })
            {
                type.GetProperty(nameof(vm.OptimizationWorkflowStatus)).SetValue(vm, message);
                await Task.Delay(40);
                if (IsShown(auditCard) || !IsShown(optimizationCard) || !optimizationBar.IsIndeterminate ||
                    optimizationStatus.Text != message || vm.OptimizationWorkflowPercentText.Length != 0 || bar.Value != 100)
                    throw new InvalidOperationException("Optimization scanning must show its own live status and preserve the completed audit off-tab.");
            }
            await RenderPage(page, "aihub-optimization-progress.png");
            vm.ActiveTabIndex = 0;
            await Task.Delay(40);
            if (!IsShown(auditCard) || IsShown(optimizationCard) || status.Text != vm.AuditStatusText || bar.Value != 100)
                throw new InvalidOperationException("Returning to Audit did not restore its independent result.");
            vm.ActiveTabIndex = 2;
            await Task.Delay(40);
            if (IsShown(auditCard) || IsShown(optimizationCard))
                throw new InvalidOperationException("Task policies must not inherit scan progress cards.");
            vm.ActiveTabIndex = 1;
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.ExecutionPending);
            foreach (double percent in new[] { 42d, 75d })
            {
                type.GetProperty(nameof(vm.OptimizationProgress)).SetValue(vm, percent);
                await Task.Delay(40);
                if (!IsShown(optimizationCard) || optimizationBar.IsIndeterminate || optimizationBar.Value != percent)
                    throw new InvalidOperationException("Optimization execution must display its actual processed percentage.");
            }
            type.GetMethod("StopOptimization", instance).Invoke(vm, new object[] { false });
            await Task.Delay(40);
            if (!IsShown(optimizationCard) || optimizationBar.IsIndeterminate || optimizationBar.Value != 0 || optimizationStatus.Text != vm.OptimizationWorkflowStatus)
                throw new InvalidOperationException("Optimization failure retained a scanning or stale progress state.");
            type.GetMethod("StopOptimization", instance).Invoke(vm, new object[] { true });
            await Task.Delay(40);
            if (IsShown(optimizationCard) || IsShown(auditCard))
                throw new InvalidOperationException("Cancelling Optimization exposed Audit's previous result.");
            optimizationModel.CompleteAll();
            type.GetProperty(nameof(vm.OptimizationWorkflowStatus)).SetValue(vm, "AI analysis complete: 3 actionable, 1 skipped.");
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.SelectingTargets);
            await Task.Delay(40);
            if (!IsShown(optimizationCard) || IsShown(auditCard) || optimizationBar.IsIndeterminate || optimizationBar.Value != 100 || optimizationStatus.Text != vm.OptimizationWorkflowStatus)
                throw new InvalidOperationException("Completed Optimization must show its own result.");
            File.AppendAllText(Report, "Workflow cards: completed Audit followed by Downloads/cache/AI/fallback progress, execution percentage, failure/cancellation/completion, and all tab switches remain isolated.\n");
            File.AppendAllText(Report, "Audit UI: bound channel/batch progress, shared deep-analysis unknown/partial/success/failure states, retry/failover status, concurrent commands, and independent cancellation/progress/banners passed.\n");
        }
        finally
        {
            type.GetField("_auditCts", instance).SetValue(vm, previousAudit);
            type.GetField("_optimizationCts", instance).SetValue(vm, previousOptimization);
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, false);
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, false);
            type.GetProperty(nameof(vm.IsOptimizing)).SetValue(vm, false);
            type.GetProperty(nameof(vm.OptimizationProgress)).SetValue(vm, previousOptimizationProgress);
            type.GetProperty(nameof(vm.SelectedCandidatesCount)).SetValue(vm, 0);
            type.GetProperty(nameof(vm.AuditPhase)).SetValue(vm, ScanPhase.Idle);
            type.GetProperty(nameof(vm.ScanPhase)).SetValue(vm, ScanPhase.Idle);
            type.GetProperty(nameof(vm.AuditStatusText)).SetValue(vm, string.Empty);
            type.GetProperty(nameof(vm.OptimizationWorkflowStatus)).SetValue(vm, string.Empty);
            model.Reset();
            type.GetMethod("ResetScanProgress", instance).Invoke(vm, null);
            vm.ActiveTabIndex = 1;
            vm.IsStatusOpen = false;
            vm.ActiveTabIndex = 0;
            vm.IsStatusOpen = false;
            vm.ActiveTabIndex = previousTab;
            foreach (var field in progressFields) type.GetField(field.Key, instance).SetValue(vm, field.Value);
            type.GetMethod("PublishScanProgress", instance).Invoke(vm, null);
        }
    }

    private static async Task CheckSelectedAuditRange(AIHubPage page)
    {
        var vm = page.ViewModel;
        var type = typeof(AIHubPageViewModel);
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var fields = new[] { "_auditCts", "_selectedScopeIndex", "_hasAuditResult", "_lastCompletedAuditUtc", "_auditDetailedPercent", "_auditWasDeepAnalysis", "_auditIncomplete" }
            .ToDictionary(name => name, name => type.GetField(name, instance).GetValue(vm));
        var properties = new[]
        {
            "HealthScoreGrade", "HighCount", "MediumCount", "LowCount", "ActivityFindingsText", "EventCountText", "FinishedText", "WindowText",
            "ScanTypeText", "HealthVerdict", "HealthSummaryText", "AuditTimestampText", "AiReportSummaryText", "AiReportMetaText", "AiStatusText",
            "AiAnalysisRanText", "AuditStatusText", "HasAiReport", "IsAuditing", "IsAiAnalyzing", "AuditPhase",
        }.ToDictionary(name => name, name => type.GetProperty(name).GetValue(vm));
        var rawEvents = (List<SecurityEvent>)type.GetField("_lastAuditEvents", instance).GetValue(vm);
        var previousEvents = rawEvents.ToArray();
        var previousIssues = vm.AllIssues.ToArray();
        var previousReport = vm.AiReportFindings.ToArray();
        // The page no longer owns an audit scheduler (the AI Hub worker owns scheduling); pin that shape.
        if (type.GetField("_scheduleTimer", instance) is not null)
        {
            throw new InvalidOperationException("The page must not own an audit scheduler.");
        }
        var history = await (Task<Kit.AIHubLib.Storage.AuditHistoryStorage>)type.GetField("_auditHistoryStorageTask", instance).GetValue(vm);
        string historyPath = (string)history.GetType().GetField("_storagePath", instance).GetValue(history);
        byte[] historyBefore = File.Exists(historyPath) ? File.ReadAllBytes(historyPath) : null;
        var pending = new CancellationTokenSource();
        try
        {
            type.GetField("_auditCts", instance).SetValue(vm, pending);
            type.GetField("_selectedScopeIndex", instance).SetValue(vm, 0);
            type.GetProperty(nameof(vm.IsAuditing)).SetValue(vm, false);
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, true);
            type.GetProperty(nameof(vm.WindowText)).SetValue(vm, "Synthetic completed audit range");
            foreach (int range in new[] { 1, 2 })
            {
                vm.AllIssues.Clear();
                vm.AllIssues.Add(new AuditIssueEnhanced { Title = "Previous range finding", Severity = "High", EventId = "1000", LogName = "Application" });
                rawEvents.Clear();
                rawEvents.Add(new SecurityEvent(1000, "Application", "Range fixture", 2, DateTime.UtcNow, "Previous range evidence"));
                vm.AiReportFindings.Clear();
                vm.AiReportFindings.Add(new AiReportFinding("Previous report", "High", "Previous evidence", "Review", "1000"));
                type.GetField("_hasAuditResult", instance).SetValue(vm, true);
                type.GetProperty(nameof(vm.HasAiReport)).SetValue(vm, true);
                CancellationToken oldToken = pending.Token;
                vm.FullScanRangeIndex = range;
                if (oldToken.IsCancellationRequested || !ReferenceEquals(pending, type.GetField("_auditCts", instance).GetValue(vm)) ||
                    vm.IsAuditing || !vm.IsAiAnalyzing || vm.AllIssues.Count != 1 || rawEvents.Count != 1 ||
                    vm.AiReportFindings.Count != 1 || !vm.HasAiReport || !vm.HasAuditData ||
                    vm.WindowText != "Synthetic completed audit range" || vm.FullScanRangeIndex != range)
                    throw new InvalidOperationException("Editing the next scan range interrupted the current analysis or replaced its completed snapshot.");
            }

            // Range selection is a draft in both busy and idle states. No scan command
            // is executed, and yielding must not publish a queued scan or AI request.
            type.GetProperty(nameof(vm.IsAiAnalyzing)).SetValue(vm, false);
            vm.FullScanRangeIndex = 0;
            await Task.Delay(80);
            if (vm.IsAuditing || vm.IsAiAnalyzing || !vm.HasAuditData || rawEvents.Count != 1 || vm.AiReportFindings.Count != 1 ||
                pending.IsCancellationRequested || !ReferenceEquals(pending, type.GetField("_auditCts", instance).GetValue(vm)) ||
                !Equals(type.GetField("_lastCompletedAuditUtc", instance).GetValue(vm), fields["_lastCompletedAuditUtc"]) ||
                vm.WindowText != "Synthetic completed audit range")
                throw new InvalidOperationException("An idle scan-range draft started work, replaced results or advanced the audit history cursor.");
            byte[] historyAfter = File.Exists(historyPath) ? File.ReadAllBytes(historyPath) : null;
            if ((historyBefore == null) != (historyAfter == null) || (historyBefore != null && !historyBefore.SequenceEqual(historyAfter)))
                throw new InvalidOperationException("Changing the top range wrote an audit history entry.");
            File.AppendAllText(Report, "Audit range: rapid draft changes preserve current lifetimes, findings/evidence/AI reports and result range, start no busy or idle work, and leave history unchanged.\n");
        }
        finally
        {
            pending.Cancel();
            pending.Dispose();
            foreach (var field in fields) type.GetField(field.Key, instance).SetValue(vm, field.Value);
            vm.AllIssues.Clear();
            foreach (var issue in previousIssues) vm.AllIssues.Add(issue);
            rawEvents.Clear();
            rawEvents.AddRange(previousEvents);
            vm.AiReportFindings.Clear();
            foreach (var finding in previousReport) vm.AiReportFindings.Add(finding);
            foreach (var property in properties) type.GetProperty(property.Key).SetValue(vm, property.Value);
            ((ScanProgressModel)type.GetField("_auditProgress", instance).GetValue(vm)).Reset();
            type.GetMethod("RebuildSections", instance).Invoke(vm, new object[] { false });
            type.GetMethod("PublishScanProgress", instance).Invoke(vm, null);
            vm.IsStatusOpen = false;
        }
    }

    private sealed class CapturedProgress : IProgress<AiTaskProgress>
    {
        public AiTaskProgress Value { get; private set; } = new(string.Empty, string.Empty, 0, 0);

        public string Message => Value.StatusMessage;

        public void Report(AiTaskProgress value) => Value = value;
    }

    private static async Task CheckAiHubPage(SettingsRepository<GeneralSettings> repository)
    {
        var store = new Kit.AiHub.Storage.AiHubSettingsStore();
        byte[] serviceSettings = File.ReadAllBytes(store.SettingsFilePath);
        byte[] secrets = File.ReadAllBytes(Path.Combine(store.DataDirectory, "secrets.dat"));
        int pluginWrites = 0;
        ShellPage.SetDefaultSndMessageCallback(message =>
        {
            using var json = JsonDocument.Parse(message);
            if (json.RootElement.TryGetProperty("kit", out var modules) && modules.TryGetProperty("AIHub", out var plugin))
            {
                // Runner dispatches the module object inside the canonical Kit envelope.
                // Reproduce the native module's actual settings-file writeback.
                SettingsUtils.Default.SaveSettings(plugin.GetRawText(), AIHubSettings.ModuleName);
                using var savedPlugin = JsonDocument.Parse(File.ReadAllText(SettingsUtils.Default.GetSettingsFilePath(AIHubSettings.ModuleName)));
                if (!JsonElement.DeepEquals(plugin, savedPlugin.RootElement))
                    throw new InvalidOperationException("AIHub/settings.json did not persist the dispatched module object.");
                pluginWrites++;
            }
        });
        ModuleHelper.SetIsModuleEnabled(repository.SettingsConfig, ModuleType.AIHub, true);
        NavigationService.Navigate(typeof(AIHubPage));
        await Task.Delay(200);
        var page = (AIHubPage)NavigationService.Frame.Content;
        var vm = page.ViewModel;
        vm.RefreshEnabledState();
        await CheckAuditWorkflowStates(page);
        await CheckSelectedAuditRange(page);
        await CheckAuditUxStates(page);
        await CheckOptimizationCleanup(page);
        var firstPolicySections = (Segmented)page.FindName("AiHubSections");
        firstPolicySections.SelectedIndex = 2;
        var firstTaskSelector = (Segmented)page.FindName("AiTaskPolicySegmented");
        var firstPolicyEditor = (TextBox)page.FindName("AiTaskPolicyContentBox");
        if (firstPolicyEditor == null) throw new InvalidOperationException("Selecting task policies did not materialize its editor.");
        page.UpdateLayout();
        for (int attempt = 0; attempt < 50 && (!vm.AiHub.PoliciesLoaded || vm.AiHub.IsBusy || !firstPolicyEditor.IsLoaded); attempt++) await Task.Delay(100);
        if (vm.ActiveTabIndex != 2 || ((FrameworkElement)page.FindName("TaskPolicyPanel")).Visibility != Visibility.Visible ||
            !firstPolicyEditor.IsLoaded || vm.AiHub.ActivePolicyIndex != 1 || firstTaskSelector.SelectedIndex != 0 ||
            firstPolicyEditor.Text.ReplaceLineEndings("\n") != vm.AiHub.SecurityAuditPolicyContent.ReplaceLineEndings("\n"))
            throw new InvalidOperationException("The displayed task policy editor did not initially select and display Security audit.");

        await CheckAiHubThemes(page);

        if (!_aiHubStoreWritable)
        {
            File.AppendAllText(Report, "CHECK-SKIP: task policy save and plugin settings writeback require host-writable %LOCALAPPDATA%; skipped.\n");
        }
        else
        {
            var sections = (Segmented)page.FindName("AiHubSections");
            sections.SelectedIndex = 2;
            for (int attempt = 0; attempt < 50 && (!vm.AiHub.PoliciesLoaded || vm.AiHub.IsBusy); attempt++) await Task.Delay(100);
            var policyEditor = (TextBox)page.FindName("AiTaskPolicyContentBox");
            if (vm.ActiveTabIndex != 2 || policyEditor == null || policyEditor.IsReadOnly)
                throw new InvalidOperationException("Selecting task policies did not load an editable draft.");
            vm.AiHub.TaskPolicyIndex = 0;
            vm.AiHub.CurrentPolicyContent += "\nSmoke test policy save.";
            if (!vm.AiHub.IsCurrentPolicyDirty || !vm.AiHub.SaveActivePolicyCommand.CanExecute(null))
                throw new InvalidOperationException("A changed task policy did not enable saving.");
            vm.AiHub.SaveActivePolicyCommand.Execute(null);
            for (int attempt = 0; attempt < 50 && vm.AiHub.IsBusy; attempt++) await Task.Delay(100);
            var policyStatus = (InfoBar)page.FindName("AiTaskPolicyStatus");
            if (!policyStatus.IsOpen || policyStatus.Severity != InfoBarSeverity.Success || vm.AiHub.IsCurrentPolicyDirty || vm.AiHub.SaveActivePolicyCommand.CanExecute(null))
                throw new InvalidOperationException("Task policy save feedback or clean-draft state is missing.");
            var taskPolicies = (Segmented)page.FindName("AiTaskPolicySegmented");
            if (taskPolicies.Items.Count != 2) throw new InvalidOperationException("Task policies must expose only Security audit and Optimization.");
            string savedAuditPolicy = vm.AiHub.CurrentPolicyContent;
            vm.AiHub.TaskPolicyIndex = 1;
            if (vm.AiHub.ActivePolicyIndex != 2 || !vm.AiHub.IsOptimizationPolicyTab || vm.AiHub.IsSecurityAuditPolicyTab)
                throw new InvalidOperationException("Optimization policy selection is incorrect.");
            string savedOptimizationPolicy = vm.AiHub.CurrentPolicyContent;
            string optimizationDraft = savedOptimizationPolicy + "\nIndependent optimization draft.";
            vm.AiHub.CurrentPolicyContent = optimizationDraft;
            vm.AiHub.TaskPolicyIndex = 0;
            if (vm.AiHub.ActivePolicyIndex != 1 || !vm.AiHub.IsSecurityAuditPolicyTab || vm.AiHub.IsOptimizationPolicyTab ||
                vm.AiHub.CurrentPolicyContent != savedAuditPolicy || vm.AiHub.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Switching from Optimization changed the saved Security audit policy.");
            string auditDraft = savedAuditPolicy + "\nIndependent audit draft.";
            vm.AiHub.CurrentPolicyContent = auditDraft;
            vm.AiHub.TaskPolicyIndex = 1;
            if (vm.AiHub.CurrentPolicyContent != optimizationDraft || !vm.AiHub.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Optimization did not preserve its independent draft.");
            vm.AiHub.DiscardActivePolicyCommand.Execute(null);
            if (vm.AiHub.CurrentPolicyContent != savedOptimizationPolicy || vm.AiHub.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Optimization discard did not restore only its saved policy.");
            vm.AiHub.TaskPolicyIndex = 0;
            if (vm.AiHub.CurrentPolicyContent != auditDraft || !vm.AiHub.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Discarding Optimization also discarded the Security audit draft.");
            vm.AiHub.DiscardActivePolicyCommand.Execute(null);
            if (vm.AiHub.CurrentPolicyContent != savedAuditPolicy || vm.AiHub.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Security audit discard did not restore its saved policy.");

            await CheckGlobalAndTaskPolicyIsolation(page);

            byte[] serviceSettingsAfter = File.ReadAllBytes(store.SettingsFilePath);
            byte[] secretsAfter = File.ReadAllBytes(Path.Combine(store.DataDirectory, "secrets.dat"));
            bool serviceUnchanged = serviceSettings.SequenceEqual(serviceSettingsAfter);
            bool secretsUnchanged = secrets.SequenceEqual(secretsAfter);
            string Hash(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            File.AppendAllText(Report, $"AI Hub plugin writeback: writes={pluginWrites}; service-settings.json unchanged={serviceUnchanged}, SHA256 before={Hash(serviceSettings)}, after={Hash(serviceSettingsAfter)}; secrets.dat unchanged={secretsUnchanged}, SHA256 before={Hash(secrets)}, after={Hash(secretsAfter)}.\n");
            if (pluginWrites < 3)
                throw new InvalidOperationException($"Expected at least 3 kit.AIHub module writebacks; observed {pluginWrites}.");
            if (!serviceUnchanged)
                throw new InvalidOperationException("Plugin settings writeback changed service-settings.json; see SHA256 diagnostics.");
            if (!secretsUnchanged)
                throw new InvalidOperationException("Plugin settings writeback changed secrets.dat; see SHA256 diagnostics.");
        }

        ModuleHelper.SetIsModuleEnabled(repository.SettingsConfig, ModuleType.AIHub, false);
        vm.RefreshEnabledState();
        await vm.RefreshAiReadinessAsync();
        var recheck = Descendants(page).OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == "AIHub_RecheckAiButton");
        if (recheck.IsEnabled || vm.IsCheckingAiReadiness) throw new InvalidOperationException("Disabled plugin allowed a readiness probe.");

        var open = Descendants(page).OfType<HyperlinkButton>().Single(button => AutomationProperties.GetAutomationId(button) == "AIHub_OpenServiceSettingsButton");
        new Microsoft.UI.Xaml.Automation.Peers.HyperlinkButtonAutomationPeer(open).Invoke();
        await Task.Delay(200);
        if (NavigationService.Frame.Content is not GeneralPage general || !general.ViewModel.AiServices.CanEdit)
            throw new InvalidOperationException("AI service settings navigation did not open an editable service.");
        File.AppendAllText(Report, "AI Hub: native-style plugin writeback, policy selection/save feedback, disabled re-check, service navigation, and themed layout renders passed.\n");
    }

    private static async Task CheckGlobalAndTaskPolicyIsolation(AIHubPage page)
    {
        var service = page.ViewModel.AiHub;
        string savedGlobal = service.SecurityPolicyContent;
        for (int taskIndex = 0; taskIndex < 2; taskIndex++)
        {
            var selector = (Segmented)page.FindName("AiTaskPolicySegmented");
            selector.SelectedIndex = taskIndex;
            await Task.Delay(50);
            var taskEditor = (TextBox)page.FindName("AiTaskPolicyContentBox");
            string savedTask = service.CurrentPolicyContent;
            string taskDraft = savedTask + "\nCross-page task draft " + taskIndex + ".";
            taskEditor.Text = taskDraft;
            if (service.ActivePolicyIndex != taskIndex + 1 || !service.IsCurrentPolicyDirty ||
                service.CurrentPolicyContent.ReplaceLineEndings("\n") != taskDraft.ReplaceLineEndings("\n"))
                throw new InvalidOperationException("The selected task editor did not update its own draft.");

            if (!NavigationService.Navigate(typeof(GeneralPage))) throw new InvalidOperationException("Could not open General for policy isolation.");
            await Task.Delay(100);
            var general = (GeneralPage)NavigationService.Frame.Content;
            var globalRules = (SettingsExpander)general.FindName("AiPolicyRulesExpander");
            globalRules.IsExpanded = true;
            globalRules.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            await Task.Delay(100);
            var globalEditor = (TextBox)general.FindName("AiPolicyContentBox");
            var globalDiscard = Descendants(globalRules).OfType<Button>()
                .Single(button => AutomationProperties.GetAutomationId(button) == "AiHub_DiscardPolicyButton");
            if (!ReferenceEquals(general.ViewModel.AiServices, service) || globalEditor.IsReadOnly ||
                globalEditor.Text.ReplaceLineEndings("\n") != savedGlobal.ReplaceLineEndings("\n") ||
                service.ActivePolicyIndex != taskIndex + 1 || !service.IsCurrentPolicyDirty)
                throw new InvalidOperationException("Opening General changed the task selection or displayed the task draft as the global policy.");

            string globalDraft = savedGlobal + "\nCross-page global draft " + taskIndex + ".";
            globalEditor.Text = globalDraft;
            if (!service.IsSecurityPolicyDirty || !globalDiscard.IsEnabled ||
                service.CurrentPolicyContent.ReplaceLineEndings("\n") != taskDraft.ReplaceLineEndings("\n"))
                throw new InvalidOperationException("Editing General's global policy changed the selected task draft.");
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(globalDiscard).Invoke();
            if (service.SecurityPolicyContent != savedGlobal || service.IsSecurityPolicyDirty ||
                service.CurrentPolicyContent.ReplaceLineEndings("\n") != taskDraft.ReplaceLineEndings("\n") || !service.IsCurrentPolicyDirty)
                throw new InvalidOperationException("General's Discard action did not isolate the global draft.");

            globalEditor.Text = globalDraft;
            if (!NavigationService.Navigate(typeof(AIHubPage))) throw new InvalidOperationException("Could not return to the task policy editor.");
            await Task.Delay(100);
            if (!ReferenceEquals(page, NavigationService.Frame.Content) || page.ViewModel.ActiveTabIndex != 2 ||
                selector.SelectedIndex != taskIndex || service.ActivePolicyIndex != taskIndex + 1 ||
                taskEditor.Text.ReplaceLineEndings("\n") != taskDraft.ReplaceLineEndings("\n"))
                throw new InvalidOperationException("Returning from General lost the selected task policy or its draft.");
            var taskDiscard = Descendants(page).OfType<Button>()
                .Single(button => ReferenceEquals(button.Command, service.DiscardActivePolicyCommand));
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(taskDiscard).Invoke();
            if (service.CurrentPolicyContent != savedTask || service.IsCurrentPolicyDirty ||
                service.SecurityPolicyContent.ReplaceLineEndings("\n") != globalDraft.ReplaceLineEndings("\n") || !service.IsSecurityPolicyDirty)
                throw new InvalidOperationException("The task Discard action changed General's global draft.");

            if (!NavigationService.Navigate(typeof(GeneralPage))) throw new InvalidOperationException("Could not verify the retained global draft.");
            await Task.Delay(100);
            if (globalEditor.Text.ReplaceLineEndings("\n") != globalDraft.ReplaceLineEndings("\n") || !globalDiscard.IsEnabled)
                throw new InvalidOperationException("Returning to General lost its independent global draft.");
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(globalDiscard).Invoke();
            if (service.SecurityPolicyContent != savedGlobal || service.HasUnsavedPolicyChanges)
                throw new InvalidOperationException("Cross-page draft cleanup did not restore both saved policies.");
            if (!NavigationService.Navigate(typeof(AIHubPage))) throw new InvalidOperationException("Could not restore the AI Hub page.");
            await Task.Delay(100);
            if (!ReferenceEquals(page, NavigationService.Frame.Content) || selector.SelectedIndex != taskIndex || service.ActivePolicyIndex != taskIndex + 1)
                throw new InvalidOperationException("Global discard changed the last selected task policy.");
        }

        File.AppendAllText(Report, "AI policies: global and both task drafts remain independent across page navigation and bound Discard actions; task selection is preserved.\n");
    }

    private static async Task CheckOptimizationCleanup(AIHubPage page)
    {
        var vm = page.ViewModel;
        string parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Kit.Optimization.UI.Tests"));
        string fixture = Path.Combine(parent, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        string old = Path.Combine(fixture, "old.tmp");
        string locked = Path.Combine(fixture, "locked.tmp");
        var refresh = typeof(AIHubPageViewModel).GetMethod("RecalculateCandidateMetrics", BindingFlags.Instance | BindingFlags.NonPublic);
        var observed = (List<TempFileInfo>)typeof(AIHubPageViewModel).GetField("_observedOptimizationItems", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(vm);
        var organizerField = typeof(AIHubPageViewModel).GetField("_downloadOrganizerService", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalOrganizer = organizerField.GetValue(vm);
        var executorField = typeof(AIHubPageViewModel).GetField("_optimizationExecutor", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalExecutor = executorField.GetValue(vm);
        var historyBefore = vm.OptimizationHistory.ToArray();
        var selectedHistoryBefore = vm.SelectedOptimizationRun;
        string fixtureHistory = Path.Combine(fixture, "History");
        try
        {
            vm.ActiveTabIndex = 1;
            organizerField.SetValue(vm, Activator.CreateInstance(typeof(Kit.AIHubLib.Services.DownloadOrganizerService), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { fixture }, null));
            executorField.SetValue(vm, new Kit.AIHubLib.Services.OptimizationExecutionService(
                ((Lazy<Kit.AIHubLib.Services.CacheCleanupService>)typeof(AIHubPageViewModel).GetField("_cacheCleanupService", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(vm)).Value,
                (Kit.AIHubLib.Services.DownloadOrganizerService)organizerField.GetValue(vm),
                new Kit.AIHubLib.Storage.OptimizationHistoryStorage(fixtureHistory)));
            foreach (string path in new[] { old, locked })
            {
                File.WriteAllText(path, "fixture");
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));
                var file = new FileInfo(path);
                vm.OptimizationCandidates.Add(new TempFileInfo { FilePath = path, FileName = file.Name, CacheRoot = fixture, Category = "Temporary files", Action = "delete", SizeInBytes = file.Length, LastModified = file.LastWriteTimeUtc, ReviewState = "approved" });
            }
            string reportPath = Path.Combine(fixture, "report.pdf");
            File.WriteAllText(reportPath, "fixture");
            File.SetLastWriteTimeUtc(reportPath, DateTime.UtcNow.AddDays(-10));
            var reportFile = new FileInfo(reportPath);
            var download = new TempFileInfo { FilePath = reportPath, FileName = "report.pdf", Category = "Documents", Action = "move", TargetRelativePath = "Documents", SizeInBytes = reportFile.Length, LastModified = reportFile.LastWriteTimeUtc, ReviewState = "approved", ReasonEn = "Document will be moved into Documents.", ReasonZh = "文档将移入 Documents 分类目录。" };
            vm.OptimizationCandidates.Add(download);
            observed.AddRange(vm.OptimizationCandidates);
            observed.Add(new TempFileInfo { FilePath = Path.Combine(fixture, "unreviewed.tmp"), FileName = "unreviewed.tmp", CacheRoot = fixture, Category = "NuGet packages", Action = "delete", ReviewState = "failed", SizeInBytes = 2000000000, ReasonEn = "Review timed out. This file cannot be cleaned." });
            foreach (var entry in new[] { ("C++ precompiled headers", "Example/x64/Debug", 18000000000L), ("VS Code CachedData", "Code/CachedData", 200000000L), ("Edge cache", "Edge/Default/Cache", 100000000L) })
            {
                string scope = Path.Combine(fixture, entry.Item2.Replace('/', Path.DirectorySeparatorChar));
                observed.Add(new TempFileInfo { FilePath = Path.Combine(scope, "cache"), FileName = "cache", CacheRoot = scope, Category = entry.Item1, DevelopmentRepository = entry.Item1.StartsWith("C++", StringComparison.Ordinal) ? Path.Combine(fixture, "Example") : string.Empty, Action = "delete", ReviewState = "skipped", SizeInBytes = entry.Item3 });
            }
            refresh.Invoke(vm, null);
            await Task.Delay(100);
            if (((TextBlock)page.FindName("OptimizationScannedCandidatesText")).Text != "7" ||
                ((TextBlock)page.FindName("OptimizationApprovedCandidatesText")).Text != "3" ||
                ((TextBlock)page.FindName("OptimizationCleanableCapacityText")).Text != vm.CleanableCapacityText ||
                vm.CleanableCapacityText != "14 B")
                throw new InvalidOperationException("Optimization metrics must separate scanned, approved, and deletable bytes; Downloads and unreviewed caches are not cleanable space.");
            if (vm.OptimizationCategories.Count != 6 || vm.DownloadCategories.Count != 1 || vm.CacheCategories.Count != 5 || !vm.CleanAllCommand.CanExecute(null)) throw new InvalidOperationException("Optimization category binding or clean-all availability failed.");
            if (!vm.CacheGroups.Select(group => group.Family).SequenceEqual(new[] { "development", "packages", "editors", "browsers", "system" })) throw new InvalidOperationException("The five broad cache groups are missing or unordered.");
            if (vm.CacheGroups.Sum(group => group.ApprovedCount) != 2 || vm.CacheGroups.Any(group => group.ApprovedCount == 0 && group.IsEnabled) || vm.CacheCategories.Any(group => group.ApprovedCount == 0 && group.IsEnabled)) throw new InvalidOperationException("AI failure enabled cleanup or group totals are incorrect.");
            if (!Descendants(page).OfType<Button>().Any(button => AutomationProperties.GetAutomationId(button) == "AIHub_ScanDownloads" && button.IsEnabled)) throw new InvalidOperationException("Independent Downloads scan is missing.");
            vm.UserDirectorySummaries.Add(@"C:\Users\Fixture\.dsh · 20 MB · State retained; no verified cache path.");
            typeof(AIHubPageViewModel).GetMethod("OnPropertyChanged", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string) }, null).Invoke(vm, new object[] { nameof(vm.HasUserDirectorySummaries) });
            await Task.Delay(100);
            var inventory = Descendants(page).OfType<Expander>().Single(item => item.Header as string == vm.UserDirectoryLabel);
            if (inventory.Visibility != Visibility.Visible) throw new InvalidOperationException("User-directory inventory was hidden.");
            inventory.IsExpanded = true;
            await Task.Delay(300);
            if (!Descendants(inventory).OfType<TextBlock>().Any(item => item.Text.Contains(".dsh"))) throw new InvalidOperationException("Protected user directory is missing from the inventory.");
            await RenderPage(page, "aihub-user-directory-inventory.png");
            inventory.IsExpanded = false;
            await RenderPage(page, "aihub-optimization-categories.png");
            var details = Descendants(page).OfType<Expander>().First(expander => expander.DataContext is OptimizationCategoryViewModel);
            details.IsExpanded = true;
            await Task.Delay(500);
            if (!Descendants(details).OfType<TextBlock>().Any(text => text.Text.Contains(" → Documents"))) throw new InvalidOperationException("Downloads target is missing from expanded details.");
            await RenderPage(page, "aihub-optimization-details.png");
            details.IsExpanded = false;
            var development = Descendants(page).OfType<Expander>().Single(expander => expander.DataContext is OptimizationGroupViewModel group && group.Family == "development");
            development.IsExpanded = true;
            await Task.Delay(150);
            var projectGroup = vm.CacheGroups.Single(group => group.Family == "development").Projects.Single();
            if (projectGroup.Name != "Example" || projectGroup.Categories.Count != 1 || projectGroup.IsEnabled) throw new InvalidOperationException("Project aggregation or approval scope is incorrect.");
            Descendants(development).OfType<Expander>().Single(item => item.DataContext is OptimizationGroupViewModel group && group.Family == "project").IsExpanded = true;
            await Task.Delay(200);
            if (!Descendants(development).OfType<TextBlock>().Any(text => text.Text.Contains("Example\\x64\\Debug"))) throw new InvalidOperationException("Development output location is missing from its broad group.");
            await RenderPage(page, "aihub-optimization-development.png");
            var window = App.GetSettingsWindow().AppWindow;
            var originalSize = window.Size;
            var presenter = window.Presenter as Microsoft.UI.Windowing.OverlappedPresenter;
            presenter?.Restore();
            try
            {
                foreach (int width in new[] { 1050, 850 })
                {
                    window.Resize(new Windows.Graphics.SizeInt32(width, 1100));
                    await Task.Delay(250);
                    await RenderPage(page, $"aihub-optimization-development-{width}.png");
                }
            }
            finally
            {
                window.Resize(originalSize);
            }
            var stress = Enumerable.Range(0, 267).Select(index => new TempFileInfo
            {
                FilePath = Path.Combine(fixture, "Example", $"Module{index}", "Debug", "cache.pch"),
                FileName = "cache.pch",
                CacheRoot = Path.Combine(fixture, "Example", $"Module{index}", "Debug"),
                DevelopmentRepository = Path.Combine(fixture, "Example"),
                Category = "C++ precompiled headers",
                Action = "delete",
                ReviewState = "failed",
                SizeInBytes = 100000,
            }).ToList();
            observed.AddRange(stress);
            // New snapshots preserve expansion. Start this lazy-construction assertion
            // from a deliberately collapsed view, as a user would before reopening it.
            foreach (var category in vm.OptimizationCategories) category.IsExpanded = false;
            foreach (var group in vm.CacheGroups.Concat(vm.CacheGroups.SelectMany(group => group.Projects))) group.IsExpanded = false;
            refresh.Invoke(vm, null);
            await Task.Delay(150);
            if (Descendants(page).OfType<Expander>().Count(item => item.DataContext is OptimizationCategoryViewModel) > 2)
                throw new InvalidOperationException("Collapsed cache groups eagerly created their child views.");
            var largeGroup = Descendants(page).OfType<Expander>().Single(item => item.DataContext is OptimizationGroupViewModel group && group.Family == "development");
            largeGroup.IsExpanded = true;
            await Task.Delay(150);
            var projectRow = Descendants(largeGroup).OfType<Expander>().Single(item => item.DataContext is OptimizationGroupViewModel group && group.Family == "project");
            if (((OptimizationGroupViewModel)projectRow.DataContext).Categories.Count != 268) throw new InvalidOperationException("Development locations were not consolidated by project.");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            projectRow.IsExpanded = true;
            await Task.Delay(150);
            int realized = Descendants(largeGroup).OfType<Expander>().Count(item => item.DataContext is OptimizationCategoryViewModel);
            if (realized == 0 || realized > 30 || timer.ElapsedMilliseconds > 5000)
                throw new InvalidOperationException($"Cache virtualization failed: {realized} rows, {timer.ElapsedMilliseconds} ms.");
            if (Descendants(largeGroup).OfType<ListView>().Count() != 2)
                throw new InvalidOperationException("Collapsed child rows eagerly created file lists.");
            File.AppendAllText(Report, $"Optimization virtualization: 268 locations, {realized} realized rows, {timer.ElapsedMilliseconds} ms including 150 ms settle.\n");
            await RenderPage(page, "aihub-optimization-many-projects.png");
            await CheckOptimizationExpanderReuse(projectRow, "development project");
            await CheckOptimizationExpanderReuse(largeGroup, "development group");
            observed.RemoveAll(stress.Contains);
            refresh.Invoke(vm, null);
            await Task.Delay(100);
            foreach (var entry in new[] { ("packages", "NuGet packages"), ("browsers", "Edge cache"), ("system", "Temporary files") })
            {
                var files = Enumerable.Range(0, 8192).Select(index => new TempFileInfo
                {
                    FilePath = Path.Combine(fixture, entry.Item1, $"cache{index}.tmp"),
                    FileName = $"cache{index}.tmp",
                    CacheRoot = Path.Combine(fixture, entry.Item1),
                    Category = entry.Item2,
                    Action = "delete",
                    ReviewState = "failed",
                    SizeInBytes = 100000,
                }).ToList();
                observed.AddRange(files);
                foreach (var category in vm.OptimizationCategories) category.IsExpanded = false;
                foreach (var group in vm.CacheGroups.Concat(vm.CacheGroups.SelectMany(group => group.Projects))) group.IsExpanded = false;
                refresh.Invoke(vm, null);
                await Task.Delay(100);
                var cacheGroup = Descendants(page).OfType<Expander>().Single(item => item.DataContext is OptimizationGroupViewModel group && group.Family == entry.Item1);
                if (Descendants(cacheGroup).OfType<ListView>().Any()) throw new InvalidOperationException("An unopened cache group eagerly loaded its lists.");
                cacheGroup.IsExpanded = true;
                await Task.Delay(100);
                var categoryRow = Descendants(cacheGroup).OfType<Expander>().Single(item => item.DataContext is OptimizationCategoryViewModel category && category.Items.Count == files.Count);
                if (Descendants(categoryRow).OfType<ListView>().Any()) throw new InvalidOperationException("An unopened cache category eagerly loaded its file list.");
                categoryRow.IsExpanded = true;
                await Task.Delay(100);
                var fileList = Descendants(categoryRow).OfType<ListView>().Single();
                int fileRows = Descendants(fileList).OfType<ListViewItem>().Count();
                if (fileList.Items.Count != files.Count || fileRows == 0 || fileRows > 100)
                    throw new InvalidOperationException($"Cache file virtualization failed for {entry.Item1}: {fileRows} realized rows.");
                await CheckOptimizationExpanderReuse(categoryRow, $"{entry.Item1} category ({files.Count} files, {fileRows} realized)");
                await CheckOptimizationExpanderReuse(cacheGroup, $"{entry.Item1} group");
                if (!categoryRow.IsExpanded || !ReferenceEquals(fileList, Descendants(categoryRow).OfType<ListView>().Single()))
                    throw new InvalidOperationException($"Collapsing {entry.Item1} lost the expanded child file list.");
                observed.RemoveRange(observed.Count - files.Count, files.Count);
            }
            refresh.Invoke(vm, null);
            await Task.Delay(100);
            var editors = Descendants(page).OfType<Expander>().Single(item => item.DataContext is OptimizationGroupViewModel group && group.Family == "editors");
            editors.IsExpanded = true;
            await Task.Delay(500);
            if (!Descendants(editors).OfType<Expander>().All(item => item.IsEnabled)) throw new InvalidOperationException("Unreviewed cache details cannot be inspected.");
            await RenderPage(page, "aihub-optimization-editors.png");
            using (var held = File.Open(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                await ConfirmFixtureOptimization(page, fixture, () => vm.CleanAllCommand.Execute(null));
                if (vm.IsOptimizing || vm.OptimizationProgress != 100 || File.Exists(old) || !File.Exists(locked)) throw new InvalidOperationException("Cleanup did not delete only the available snapshot.");
            }
            if (!vm.OptimizationCandidates.Contains(download) || vm.OptimizationCandidates.Count != 2) throw new InvalidOperationException("Clean all touched Downloads or discarded a failed candidate.");
            await ConfirmFixtureOptimization(page, fixture, () => vm.CacheGroups.Single(group => group.Family == "system").ExecuteCommand.Execute(null));
            if (vm.IsOptimizing || File.Exists(locked)) throw new InvalidOperationException("Per-category cleanup retry failed.");
            await ConfirmFixtureOptimization(page, fixture, () => vm.OrganizeDownloadsCommand.Execute(null));
            if (vm.IsOptimizing || File.Exists(reportPath) || !File.Exists(Path.Combine(fixture, "Documents", "report.pdf"))) throw new InvalidOperationException("Downloads organization failed.");
            if (vm.CacheCategories.Count != 4 || vm.CacheGroups.Any(group => group.IsEnabled) || vm.CleanAllCommand.CanExecute(null)) throw new InvalidOperationException("Unapproved results disappeared or enabled a write.");
            var persisted = await new Kit.AIHubLib.Storage.OptimizationHistoryStorage(fixtureHistory).LoadAsync();
            if (persisted.Count != 3 || persisted.Sum(record => record.DeletedCount) != 2 || persisted.Sum(record => record.MovedCount) != 1 || persisted.Sum(record => record.FailedCount) != 1)
                throw new InvalidOperationException("Fixture execution history did not retain accurate per-run results.");
            File.AppendAllText(Report, "Optimization: five broad groups, Debug output location, real confirmation on fixture-only cleanup/move, clean-all excludes Downloads, progress, failed-item retention/group retry, and isolated history passed.\n");
        }
        finally
        {
            vm.CancelOptimizationCommand.Execute(null);
            for (int attempt = 0; attempt < 100 && vm.IsOptimizing; attempt++) await Task.Delay(50);
            if (vm.IsOptimizing) throw new InvalidOperationException("Fixture optimization did not stop; preserving its directory for diagnosis.");
            vm.UserDirectorySummaries.Clear();
            vm.OptimizationCandidates.Clear();
            observed.Clear();
            organizerField.SetValue(vm, originalOrganizer);
            executorField.SetValue(vm, originalExecutor);
            vm.OptimizationHistory.Clear();
            foreach (var run in historyBefore) vm.OptimizationHistory.Add(run);
            vm.SelectedOptimizationRun = selectedHistoryBefore;
            refresh.Invoke(vm, null);
            vm.ActiveTabIndex = 0;
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(fixture)), parent, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Invalid cleanup fixture boundary.");
            foreach (string path in new[] { old, locked, Path.Combine(fixture, "report.pdf"), Path.Combine(fixture, "Documents", "report.pdf") }) if (File.Exists(path)) File.Delete(path);
            string historyFile = Path.Combine(fixtureHistory, "optimization_history.json");
            if (File.Exists(historyFile)) File.Delete(historyFile);
            if (Directory.Exists(fixtureHistory)) Directory.Delete(fixtureHistory, recursive: false);
            if (Directory.Exists(Path.Combine(fixture, "Documents"))) Directory.Delete(Path.Combine(fixture, "Documents"), recursive: false);
            Directory.Delete(fixture, recursive: false);
        }
    }

    private static async Task ConfirmFixtureOptimization(AIHubPage page, string fixture, Action request)
    {
        var vm = page.ViewModel;
        string allowedRoot = Path.GetFullPath(fixture) + Path.DirectorySeparatorChar;
        if (vm.OptimizationCandidates.Any(item => !Path.GetFullPath(item.FilePath).StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Refusing to confirm an optimization candidate outside the smoke fixture.");
        var dialogField = typeof(AIHubPage).GetField("_activeDialog", BindingFlags.Instance | BindingFlags.NonPublic);
        var confirmingField = typeof(AIHubPageViewModel).GetField("_isConfirmingOptimization", BindingFlags.Instance | BindingFlags.NonPublic);
        bool sawExecution = false;
        System.ComponentModel.PropertyChangedEventHandler changed = (_, args) =>
        {
            if (args.PropertyName == nameof(vm.IsExecutingOptimization) && vm.IsExecutingOptimization) sawExecution = true;
        };
        vm.PropertyChanged += changed;
        try
        {
            request();
            for (int attempt = 0; attempt < 100 && dialogField.GetValue(page) == null; attempt++) await Task.Delay(50);
            var dialog = (ContentDialog)dialogField.GetValue(page);
            if (dialog == null || vm.IsOptimizing || vm.CanSelectOptimizationItems)
                throw new InvalidOperationException("The requested fixture operation did not stop for review.");

            // ContentDialog can move its template into a Popup when shown. Only
            // inspect a popup that contains this exact dialog's content, so a
            // different open dialog can never supply the confirmation button.
            Button[] DialogButtons()
            {
                var roots = new List<DependencyObject> { dialog };
                foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(page.XamlRoot))
                {
                    if (popup.Child != null && (ReferenceEquals(popup.Child, dialog.Content)
                        || Descendants(popup.Child).Any(element => ReferenceEquals(element, dialog.Content))))
                    {
                        roots.Add(popup.Child);
                    }
                }

                return roots.SelectMany(root => Descendants(root)).OfType<Button>().Distinct().ToArray();
            }

            string DescribeDialog() => $"title={dialog.Title}, primaryText={dialog.PrimaryButtonText}, loaded={dialog.IsLoaded}, directChildren={VisualTreeHelper.GetChildrenCount(dialog)}, buttons=[{string.Join("; ", DialogButtons().Select(button => $"{button.Name}: text={button.Content}, loaded={button.IsLoaded}, visible={button.Visibility}, enabled={button.IsEnabled}, size={button.ActualWidth:F1}x{button.ActualHeight:F1}"))}]";
            Button accept = null;
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var matches = DialogButtons().Where(button => button.Name == "PrimaryButton").ToArray();
                if (matches.Length > 1) throw new InvalidOperationException("The fixture confirmation has multiple primary buttons: " + DescribeDialog());
                accept = matches.SingleOrDefault();
                if (accept?.IsLoaded == true && accept.Visibility == Visibility.Visible && accept.IsEnabled
                    && accept.IsHitTestVisible && accept.ActualWidth > 0 && accept.ActualHeight > 0)
                {
                    break;
                }

                accept = null;
                await Task.Delay(50);
            }

            File.AppendAllText(Report, "Fixture optimization confirmation: " + DescribeDialog() + "\n");
            if (accept == null || !Equals(accept.Content, dialog.PrimaryButtonText)
                || dialog.Content is not DependencyObject content
                || !Descendants(content).OfType<TextBlock>().Any(text => text.Text.Contains(allowedRoot, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("The fixture review did not expose its own ready primary action and fixture paths: " + DescribeDialog());
            }

            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(accept).Invoke();
            for (int attempt = 0; attempt < 200 && ((bool)confirmingField.GetValue(vm) || vm.IsOptimizing); attempt++) await Task.Delay(50);
            if (!sawExecution || (bool)confirmingField.GetValue(vm) || vm.IsOptimizing)
                throw new InvalidOperationException("Confirmed fixture operation did not execute and settle.");
        }
        finally
        {
            vm.PropertyChanged -= changed;
            ((ContentDialog)dialogField.GetValue(page))?.Hide();
        }
    }

    private static async Task CheckOptimizationExpanderReuse(Expander expander, string label)
    {
        object content = expander.Content;
        if (content == null || !expander.IsExpanded) throw new InvalidOperationException($"Missing expanded content for {label}.");
        long maxCollapse = 0;
        long maxExpand = 0;
        for (int cycle = 0; cycle < 3; cycle++)
        {
            var timer = Stopwatch.StartNew();
            expander.IsExpanded = false;
            expander.UpdateLayout();
            maxCollapse = Math.Max(maxCollapse, timer.ElapsedMilliseconds);
            if (!ReferenceEquals(content, expander.Content)) throw new InvalidOperationException($"Collapsing {label} unloaded its content on the UI thread ({maxCollapse} ms).");
            await Task.Delay(100);
            timer.Restart();
            expander.IsExpanded = true;
            expander.UpdateLayout();
            maxExpand = Math.Max(maxExpand, timer.ElapsedMilliseconds);
            await Task.Delay(100);
            if (!ReferenceEquals(content, expander.Content)) throw new InvalidOperationException($"Reopening {label} recreated its content.");
        }
        if (maxCollapse > 1000 || maxExpand > 1000) throw new InvalidOperationException($"Slow cache toggle for {label}: collapse {maxCollapse} ms, expand {maxExpand} ms.");
        File.AppendAllText(Report, $"Optimization toggle reuse: {label}, 3 cycles, max synchronous collapse {maxCollapse} ms / expand {maxExpand} ms.\n");
    }

    private static async Task CheckAiHubThemes(AIHubPage page)
    {
        var root = (FrameworkElement)App.GetSettingsWindow().Content;
        var previousTheme = root.RequestedTheme;
        var presenter = App.GetSettingsWindow().AppWindow.Presenter as Microsoft.UI.Windowing.OverlappedPresenter;
        presenter?.Restore();
        try
        {
            Windows.UI.Color[] firstDarkPalette = null;
            foreach (var theme in new[] { ElementTheme.Dark, ElementTheme.Light, ElementTheme.Dark })
            {
                root.RequestedTheme = theme;
                page.ViewModel.ActiveTabIndex = 0;
                await Task.Delay(100);
                var palette = await CheckAiHubPalette(page, theme);
                if (theme == ElementTheme.Dark && firstDarkPalette != null)
                {
                    if (!palette.SequenceEqual(firstDarkPalette))
                        throw new InvalidOperationException("Cached AI Hub colors did not return to the original dark palette.");
                    NavigationService.Navigate(typeof(DashboardPage));
                    NavigationService.Navigate(typeof(AIHubPage));
                    await Task.Delay(100);
                    if (!ReferenceEquals(page, NavigationService.Frame.Content) || page.ActualTheme != theme)
                        throw new InvalidOperationException("Cached AI Hub lost its inherited theme on navigation.");
                    break;
                }
                if (theme == ElementTheme.Dark) firstDarkPalette = palette;
                foreach (int width in new[] { 1350, 1050, 850 })
                {
                    App.GetSettingsWindow().AppWindow.Resize(new Windows.Graphics.SizeInt32(width, 1000));
                    for (int tab = 0; tab < 3; tab++)
                    {
                        page.ViewModel.ActiveTabIndex = tab;
                        await Task.Delay(150);
                        foreach (var viewer in Descendants(page).OfType<ScrollViewer>()) viewer.ChangeView(null, 0, null, true);
                        await Task.Delay(100);
                        if (tab == 1)
                        {
                            var header = (Grid)page.FindName("OptimizationCommandHeader");
                            if (Grid.GetRow((FrameworkElement)header.Children[1]) != (header.ActualWidth < 960 ? 1 : 0) ||
                                ((FrameworkElement)header.Children[0]).ActualWidth < 280)
                                throw new InvalidOperationException("Command actions must wrap below the title before squeezing it.");
                        }
                        var overview = (Grid)page.FindName("AuditOverviewGrid");
                        var summary = (FrameworkElement)page.FindName("AuditScoreSummary");
                        if (tab == 0 && Grid.GetRow(summary) != (overview.ActualWidth < 480 ? 1 : 0))
                            throw new InvalidOperationException("Audit summary did not adapt to its content width.");
                        var scoreCard = (FrameworkElement)page.FindName("AuditScoreCard");
                        if (tab == 0 && (Grid.GetColumnSpan(scoreCard) != (overview.ActualWidth < 480 ? 2 : 1) ||
                            !ReferenceEquals(VisualTreeHelper.GetParent(scoreCard), overview)))
                            throw new InvalidOperationException("The audit score card must span the actual overview grid at narrow widths.");
                        var contentScroll = (ScrollViewer)page.FindName("AiHubContentScroll");
                        if (contentScroll.ExtentWidth > contentScroll.ViewportWidth + 2)
                            throw new InvalidOperationException("AI Hub content introduced horizontal overflow.");
                        await RenderPage(page, $"aihub-{theme}-tab-{tab}-{width}.png");
                    }
                }
            }
            File.AppendAllText(Report, "AI Hub theme: Dark/Light/Dark, cached navigation, severity contrast, all readiness/health states, detail badges, and 18 layout renders passed.\n");
        }
        finally
        {
            root.RequestedTheme = previousTheme;
        }
    }

    private static async Task<Windows.UI.Color[]> CheckAiHubPalette(AIHubPage page, ElementTheme theme)
    {
        if (page.RequestedTheme != ElementTheme.Default || page.ActualTheme != theme)
            throw new InvalidOperationException("AI Hub does not inherit the window theme.");
        var vm = page.ViewModel;
        var score = (TextBlock)page.FindName("AuditScoreText");
        var summary = (FrameworkElement)page.FindName("AuditFindingsCard");
        var surface = VisualTreeHelper.GetParent((DependencyObject)page.FindName("AuditOverviewGrid"));
        while (surface != null && surface is not Border) surface = VisualTreeHelper.GetParent(surface);
        if (surface is not Border overviewSurface || summary is not Border findingsSurface)
            throw new InvalidOperationException("AI Hub overview and findings must expose their actual card surfaces.");
        byte value = theme == ElementTheme.Dark ? (byte)32 : (byte)243;
        var backdrop = Windows.UI.Color.FromArgb(255, value, value, value);
        // The hero is now a translucent gradient. Check every stop and samples
        // inside every segment rather than treating it as one solid-color card.
        var backgrounds = SampleBrushBackgrounds(overviewSurface.Background, backdrop).ToArray();
        foreach (var background in backgrounds)
            AssertContrast(BrushColor(score.Foreground), background, 4.5, "health score");
        var findingsBackgrounds = SampleBrushBackgrounds(findingsSurface.Background, backdrop).ToArray();
        var palette = new List<Windows.UI.Color>(backgrounds.Concat(findingsBackgrounds));
        var previousFindingsVisibility = findingsSurface.Visibility;
        if (previousFindingsVisibility != Visibility.Visible)
        {
            findingsSurface.Visibility = Visibility.Visible;
            page.UpdateLayout();
            await Task.Delay(30);
        }
        try
        {
            foreach (string label in new[] { vm.HighLabel, vm.MediumLabel, vm.LowLabel })
            {
                var text = Descendants(summary).OfType<TextBlock>().First(item => item.Text.StartsWith(label + " ", StringComparison.Ordinal));
                var color = BrushColor(text.Foreground);
                foreach (var background in backgrounds.Concat(findingsBackgrounds))
                    AssertContrast(color, background, 4.5, "severity label");
                palette.Add(color);
            }
        }
        finally
        {
            if (previousFindingsVisibility != Visibility.Visible)
            {
                findingsSurface.Visibility = previousFindingsVisibility;
            }
        }

        var readiness = (FontIcon)page.FindName("AiReadinessIcon");
        var indicator = Descendants((DependencyObject)page.FindName("AuditScoreCard")).OfType<ProgressRing>().Single();
        var originalLevel = vm.AiReadinessLevel;
        int originalScore = vm.HealthScore;
        var readinessColors = new Dictionary<AiReadinessLevel, Windows.UI.Color>();
        try
        {
            foreach (var level in Enum.GetValues<AiReadinessLevel>())
            {
                typeof(AIHubPageViewModel).GetProperty(nameof(vm.AiReadinessLevel)).SetValue(vm, level);
                await Task.Delay(20);
                var color = ((SolidColorBrush)readiness.Foreground).Color;
                AssertContrast(color, backdrop, 3, "readiness " + level);
                readinessColors[level] = color;
                palette.Add(color);
            }
            foreach (var entry in new[] { (0, AiReadinessLevel.NotConfigured), (59, AiReadinessLevel.NotConfigured), (60, AiReadinessLevel.Degraded), (79, AiReadinessLevel.Degraded), (80, AiReadinessLevel.Ready), (100, AiReadinessLevel.Ready) })
            {
                typeof(AIHubPageViewModel).GetProperty(nameof(vm.HealthScore)).SetValue(vm, entry.Item1);
                await Task.Delay(20);
                if (((SolidColorBrush)indicator.Foreground).Color != readinessColors[entry.Item2] || indicator.Value != entry.Item1)
                    throw new InvalidOperationException("Health indicator does not match score " + entry.Item1);
            }
        }
        finally
        {
            typeof(AIHubPageViewModel).GetProperty(nameof(vm.HealthScore)).SetValue(vm, originalScore);
            typeof(AIHubPageViewModel).GetProperty(nameof(vm.AiReadinessLevel)).SetValue(vm, originalLevel);
        }

        var detailsHost = (SplitView)page.FindName("AiHubDetailsHost");
        var details = (FindingDetailsPane)page.FindName("AiHubFindingDetails");
        detailsHost.IsPaneOpen = true;
        try
        {
            await Task.Delay(100);
            foreach (string severity in new[] { "High", "Medium", "Low" })
            {
                details.SetFinding(new AuditIssueEnhanced { Title = "Synthetic finding", Severity = severity, LogName = "Application", EventId = "1000" }, "Synthetic range", 0, 1, false, "Synthetic test");
                details.UpdateLayout();
                var badge = (Border)details.FindName("SeverityBadge");
                var text = (TextBlock)details.FindName("SeverityText");
                AssertContrast(((SolidColorBrush)text.Foreground).Color, Composite(((SolidColorBrush)badge.Background).Color, backdrop), 4.5, "detail badge " + severity);
                if (severity == "Medium") await RenderPage(page, $"aihub-{theme}-detail.png");
            }
        }
        finally
        {
            detailsHost.IsPaneOpen = false;
            await Task.Delay(50);
        }
        File.AppendAllText(Report, $"AI Hub {theme}: theme inheritance, text contrast >= 4.5, status contrast >= 3, and score thresholds passed.\n");
        return palette.ToArray();
    }

    private static Windows.UI.Color BrushColor(Brush brush)
    {
        if (brush is not SolidColorBrush solid)
            throw new InvalidOperationException("AI Hub foreground must resolve to a solid brush.");
        var color = solid.Color;
        return Windows.UI.Color.FromArgb((byte)Math.Round(color.A * brush.Opacity), color.R, color.G, color.B);
    }

    private static IEnumerable<Windows.UI.Color> SampleBrushBackgrounds(Brush brush, Windows.UI.Color backdrop)
    {
        if (brush == null)
        {
            yield return backdrop;
            yield break;
        }
        if (brush is SolidColorBrush)
        {
            yield return Composite(BrushColor(brush), backdrop);
            yield break;
        }
        if (brush is not LinearGradientBrush gradient || gradient.GradientStops.Count == 0)
            throw new InvalidOperationException("AI Hub card background must resolve to a solid brush or a nonempty linear gradient.");

        var stops = gradient.GradientStops.OrderBy(stop => stop.Offset).ToArray();
        for (int index = 0; index < stops.Length; index++)
        {
            yield return Composite(WithOpacity(stops[index].Color), backdrop);
            if (index + 1 == stops.Length || stops[index + 1].Offset <= stops[index].Offset) continue;
            foreach (double amount in new[] { 0.25, 0.5, 0.75 })
            {
                var first = stops[index].Color;
                var second = stops[index + 1].Color;
                yield return Composite(WithOpacity(Windows.UI.Color.FromArgb(
                    Mix(first.A, second.A, amount), Mix(first.R, second.R, amount),
                    Mix(first.G, second.G, amount), Mix(first.B, second.B, amount))), backdrop);
            }
        }

        Windows.UI.Color WithOpacity(Windows.UI.Color color) => Windows.UI.Color.FromArgb(
            (byte)Math.Round(color.A * gradient.Opacity), color.R, color.G, color.B);
        static byte Mix(byte first, byte second, double amount) => (byte)Math.Round(first + ((second - first) * amount));
    }

    private static Windows.UI.Color Composite(Windows.UI.Color foreground, Windows.UI.Color background)
    {
        double alpha = foreground.A / 255.0;
        return Windows.UI.Color.FromArgb(255,
            (byte)((foreground.R * alpha) + (background.R * (1 - alpha))),
            (byte)((foreground.G * alpha) + (background.G * (1 - alpha))),
            (byte)((foreground.B * alpha) + (background.B * (1 - alpha))));
    }

    private static void AssertContrast(Windows.UI.Color foreground, Windows.UI.Color background, double minimum, string label)
    {
        static double Linear(byte value) => value <= 10 ? value / 3294.6 : Math.Pow(((value / 255.0) + 0.055) / 1.055, 2.4);
        static double Luminance(Windows.UI.Color color) => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
        double first = Luminance(Composite(foreground, background));
        double second = Luminance(background);
        double contrast = (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
        if (contrast < minimum) throw new InvalidOperationException($"{label} contrast {contrast:F2} is below {minimum}: {foreground} on {background}");
    }

    private static async Task CheckAuditUxStates(AIHubPage page)
    {
        var vm = page.ViewModel;
        var field = typeof(AIHubPageViewModel).GetField("_hasAuditResult", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalIssues = vm.AllIssues.ToArray();
        bool originalResult = (bool)field.GetValue(vm);
        bool originalReport = vm.HasAiReport;
        int originalTab = vm.ActiveTabIndex;
        try
        {
            vm.ActiveTabIndex = 0;
            vm.AllIssues.Clear();
            field.SetValue(vm, false);
            vm.ResetFindingFilters();
            await Task.Delay(50);
            if (!vm.ShowNoAudit || vm.ShowEmptyIssues || vm.HealthScoreText != "—" ||
                ((TextBlock)page.FindName("AuditScoreText")).Text != "—")
                throw new InvalidOperationException("An unscanned audit claims a health score.");

            field.SetValue(vm, true);
            vm.ResetFindingFilters();
            if (vm.ShowNoAudit || !vm.HasAuditData || !vm.ShowEmptyIssues || vm.HealthScoreText == "—")
                throw new InvalidOperationException("A completed audit with no findings is shown as unscanned.");

            var important = new AuditIssueEnhanced { Title = "Synthetic security finding", Severity = "High", LogName = "Security", EventId = "4625" };
            vm.AllIssues.Add(important);
            vm.AllIssues.Add(new AuditIssueEnhanced { Title = "Synthetic application finding", Severity = "Low", LogName = "Application" });
            vm.SetSourceFilter("Security");
            if (vm.FilteredIssues.Count != 1 || vm.FilteredIssues[0] != important)
                throw new InvalidOperationException("Security channel filter is incorrect.");
            vm.SetSeverityFilter("Low");
            vm.FindingSearchText = "no-such-finding";
            await Task.Delay(50);
            if (!vm.ShowNoFilterMatches || !vm.HasFindingFilters || vm.AuditPriorityFinding != important)
                throw new InvalidOperationException("Filtering changed the audit overview or hid the empty-filter state.");
            var reset = Descendants(page).OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == "AIHub_ResetFindingFiltersButton");
            if (reset.Visibility != Visibility.Visible) throw new InvalidOperationException("Filter reset action is hidden.");
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(reset).Invoke();
            await Task.Delay(50);
            if (vm.HasFindingFilters || vm.FilteredIssues.Count != 2 || vm.FindingSearchText.Length != 0 || vm.ShowNoFilterMatches)
                throw new InvalidOperationException("Clear filters did not restore all findings.");

            typeof(AIHubPageViewModel).GetProperty(nameof(vm.HasAiReport)).SetValue(vm, true);
            foreach (int tab in new[] { 0, 1, 2 })
            {
                vm.ActiveTabIndex = tab;
                await Task.Delay(50);
                bool visible = true;
                for (DependencyObject element = (DependencyObject)page.FindName("AuditAiReport"); element != null; element = VisualTreeHelper.GetParent(element))
                    if (element is UIElement ui && ui.Visibility == Visibility.Collapsed) visible = false;
                if (visible != (tab == 0)) throw new InvalidOperationException("AI report appeared outside the audit tab.");
            }
            File.AppendAllText(Report, "AI Hub UX: unscanned/completed-empty states, Security filter, one-click reset, stable overview, and report tab isolation passed.\n");
        }
        finally
        {
            vm.AllIssues.Clear();
            foreach (var issue in originalIssues) vm.AllIssues.Add(issue);
            field.SetValue(vm, originalResult);
            typeof(AIHubPageViewModel).GetProperty(nameof(vm.HasAiReport)).SetValue(vm, originalReport);
            vm.ResetFindingFilters();
            vm.ActiveTabIndex = originalTab;
        }
    }

    private static async Task RenderPage(FrameworkElement page, string name)
    {
        page.UpdateLayout();
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await bitmap.RenderAsync(page);
        var buffer = await bitmap.GetPixelsAsync();
        byte[] pixels = new byte[buffer.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
        // RenderTargetBitmap omits the window's Mica backdrop. Composite onto its solid theme fallback.
        byte backdrop = page.ActualTheme == ElementTheme.Dark ? (byte)32 : (byte)243;
        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            double transparent = (255 - pixels[offset + 3]) / 255.0;
            for (int channel = 0; channel < 3; channel++)
                pixels[offset + channel] = (byte)Math.Min(255, pixels[offset + channel] + (backdrop * transparent));
            pixels[offset + 3] = 255;
        }
        // Encode in memory and save through System.IO: WinRT StorageFolder/CreateFileAsync
        // can fail with access-denied in host environments that restrict freshly built test executables.
        var encoded = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, encoded);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync();
        var png = new byte[encoded.Size];
        using (var reader = new Windows.Storage.Streams.DataReader(encoded.GetInputStreamAt(0)))
        {
            await reader.LoadAsync((uint)encoded.Size);
            reader.ReadBytes(png);
        }

        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Report), name), png);
    }

    private static async Task CheckAiServiceControls(GeneralPage page)
    {
        if (!_aiHubStoreWritable)
        {
            File.AppendAllText(Report, "CHECK-SKIP: AI service controls require a writable AI Hub store (host denies writes); toggle persistence cannot be verified.\n");
            return;
        }

        var service = page.ViewModel.AiServices;
        var toggle = Descendants(page).OfType<ToggleSwitch>().Single(control => AutomationProperties.GetAutomationId(control) == "Toggle_AiHub");
        var status = (SettingsCard)page.FindName("AiServiceStatusCard");
        var kernel = (SettingsExpander)page.FindName("AiKernelSettingsExpander");
        var main = (SettingsExpander)page.FindName("AiMainEndpointExpander");
        var fallback = (SettingsExpander)page.FindName("AiFallbackEndpointExpander");
        var policy = (SettingsExpander)page.FindName("AiPolicyRulesExpander");

        // Do this before assigning Text or toggling the service: those actions can mask
        // a template-initialization bug that only blanks the visible editable TextBox.
        await service.Initialization;
        await CheckEndpointEditorPresentation(page, "first expansion", new[] { ("responses", "max"), ("chat", "low") });
        if (service.HasUnsavedEndpointChanges) throw new InvalidOperationException("Displaying saved native settings must not create an endpoint draft.");

        for (int cycle = 0; cycle < 2; cycle++)
        {
            toggle.IsOn = false;
            await Task.Delay(200);
            if (service.IsEnabled || service.HubContentVisibility != Visibility.Collapsed) throw new InvalidOperationException("AI service did not switch off.");
            if (service.MainEndpoint.TestCommand.CanExecute(null) || service.FallbackEndpoint.TestCommand.CanExecute(null)) throw new InvalidOperationException("AI endpoint tests remain enabled while the service is off.");
            policy.IsExpanded = true;
            service.EnsurePoliciesLoaded();
            for (int attempt = 0; attempt < 50 && (!service.PoliciesLoaded || service.IsBusy); attempt++) await Task.Delay(100);
            var globalEditor = (TextBox)page.FindName("AiPolicyContentBox");
            if (!service.CanEditPolicies || globalEditor == null || globalEditor.IsReadOnly ||
                Ancestors(policy).OfType<UIElement>().Any(element => element.Visibility == Visibility.Collapsed))
                throw new InvalidOperationException("Global policy must remain visible and editable while AI is off.");
            int selectedPolicy = service.ActivePolicyIndex;
            string savedPolicy = service.SecurityPolicyContent;
            globalEditor.Text = savedPolicy + "\nSmoke draft without enabling AI.";
            if (!service.IsSecurityPolicyDirty || !service.SavePolicyCommand.CanExecute(null) || !service.DiscardPolicyCommand.CanExecute(null))
                throw new InvalidOperationException("Offline global policy edits did not enable Save and Discard.");
            service.DiscardPolicyCommand.Execute(null);
            if (service.SecurityPolicyContent != savedPolicy || service.IsSecurityPolicyDirty || service.SavePolicyCommand.CanExecute(null) ||
                service.ActivePolicyIndex != selectedPolicy)
                throw new InvalidOperationException("Discard did not restore the global policy's saved state.");
            var toggled = new TaskCompletionSource();
            page.DispatcherQueue.TryEnqueue(() =>
            {
                var previousContext = SynchronizationContext.Current;
                try
                {
                    // Native UI callbacks must also work without an ambient managed context.
                    if (cycle == 1) SynchronizationContext.SetSynchronizationContext(null);
                    File.AppendAllText(Report, "Toggle callback context=" + (SynchronizationContext.Current?.GetType().Name ?? "null") + "\n");
                    toggle.IsOn = true;
                    toggled.SetResult();
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previousContext);
                }
            });
            await toggled.Task;
            for (int attempt = 0; attempt < 50 && service.IsBusy; attempt++) await Task.Delay(100);
            await Task.Delay(200);
            foreach (var expander in new[] { kernel, main, fallback, policy }) expander.IsExpanded = true;
            await Task.Delay(200);
            File.AppendAllText(Report, $"AI service cycle={cycle} enabled={service.IsEnabled} busy={service.IsBusy} canEdit={service.CanEdit}\n");
            var required = new List<Control>();
            foreach (var root in new DependencyObject[] { status, kernel, main, fallback, policy })
            {
                ((FrameworkElement)root).StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
                page.UpdateLayout();
                await Task.Delay(250);
                required.AddRange(Descendants(root).OfType<Control>().Where(control =>
                    control is TextBox or PasswordBox or ComboBox or NumberBox ||
                    control is Button button && button.Command != null && button.Command.CanExecute(button.CommandParameter) && button.Visibility == Visibility.Visible));
            }

            foreach (var control in required)
            {
                File.AppendAllText(Report, $"  {control.GetType().Name} {control.Name} enabled={control.IsEnabled}\n");
            }

            if (!service.CanEdit || required.Count == 0 || required.Any(control => !control.IsEnabled)) throw new InvalidOperationException("AI service settings contain disabled editable controls or executable actions after enabling.");
            if (!Descendants(policy).OfType<TextBox>().Any()) throw new InvalidOperationException("Policy editor was not checked.");

            var endpointControls = new[] { (Expander: main, Endpoint: service.MainEndpoint), (Expander: fallback, Endpoint: service.FallbackEndpoint) }
                .Select(entry => new
                {
                    entry.Endpoint,
                    Original = entry.Endpoint.Settings.Clone(),
                    Model = entry.Expander.Items.OfType<SettingsCard>().Select(card => card.Content).OfType<TextBox>()
                        .Single(box => box.PlaceholderText == Kit.AiHub.Models.AiTargetSettings.DefaultLunaModel),
                    Mode = entry.Expander.Items.OfType<SettingsCard>().Select(card => card.Content).OfType<ComboBox>()
                        .Single(box => AutomationProperties.GetAutomationId(box).EndsWith("_ApiModeComboBox", StringComparison.Ordinal)),
                    Effort = entry.Expander.Items.OfType<SettingsCard>().Select(card => card.Content).OfType<ComboBox>()
                        .Single(box => AutomationProperties.GetAutomationId(box).EndsWith("_EffortComboBox", StringComparison.Ordinal)),
                    Context = entry.Expander.Items.OfType<SettingsCard>().Select(card => card.Content).OfType<StackPanel>()
                        .SelectMany(panel => panel.Children.OfType<NumberBox>()).Single(),
                }).ToArray();
            for (int index = 0; index < endpointControls.Length; index++)
            {
                var entry = endpointControls[index];
                if (!entry.Mode.IsEditable || !entry.Effort.IsEditable) throw new InvalidOperationException("Native mode and effort controls must allow custom identifiers.");
                entry.Model.Text = cycle == 0 ? "gpt-6-luna" : "gpt-6.1-sol";
                if (cycle == 0)
                {
                    if (index == 0)
                    {
                        entry.Endpoint.Mode = "fixture-native-api.v2";
                        await CheckFocusedNativeIdentifier(entry.Mode, entry.Model, "fixture-native-api.v2");
                    }
                    else entry.Mode.Text = "fixture-fallback-api.v3";
                    entry.Effort.Text = index == 0 ? "fixture-native-effort" : "fixture-fallback-effort";
                }
                else
                {
                    // Exercise real suggestion selection in addition to freeform text.
                    entry.Mode.SelectedItem = index == 0 ? "responses" : "openai-completions";
                    entry.Effort.SelectedItem = index == 0 ? "xhigh" : "medium";
                }
                entry.Context.Value = index == 0 ? 512000 - (cycle * 128000) : 128000 - (cycle * 64000);
            }

            await Task.Delay(100);
            var editedIdentifiers = cycle == 0
                ? new[] { ("fixture-native-api.v2", "fixture-native-effort"), ("fixture-fallback-api.v3", "fixture-fallback-effort") }
                : new[] { ("responses", "xhigh"), ("openai-completions", "medium") };
            await CheckEndpointEditorPresentation(page, cycle == 0 ? "custom draft" : "suggested draft", editedIdentifiers);
            if (!service.SaveEndpointsCommand.CanExecute(null)) throw new InvalidOperationException("Native endpoint edits did not enable saving.");
            service.SaveEndpointsCommand.Execute(null);
            var savedEndpoints = new Kit.AiHub.Storage.AiHubSettingsStore().Load().Targets;
            await CheckEndpointEditorReload(page, editedIdentifiers, verifyThemes: cycle == 0);
            foreach (var entry in endpointControls)
            {
                var savedEndpoint = savedEndpoints.Single(target => target.Name == entry.Endpoint.Settings.Name);
                if (savedEndpoint.Model != entry.Model.Text || savedEndpoint.Mode != entry.Mode.Text ||
                    savedEndpoint.Effort != entry.Effort.Text || savedEndpoint.ContextWindowTokens != entry.Context.Value)
                    throw new InvalidOperationException("A native endpoint field was coerced or its independent context window was not saved.");
                entry.Mode.Text = "discard-api";
                entry.Effort.Text = "discard-effort";
                entry.Context.Value += 8192;
            }

            await Task.Delay(100);
            if (!service.DiscardEndpointChangesCommand.CanExecute(null)) throw new InvalidOperationException("Endpoint context drafts did not enable discard.");
            service.DiscardEndpointChangesCommand.Execute(null);
            await Task.Delay(100);
            await CheckEndpointEditorPresentation(page, "discard to saved values", editedIdentifiers);
            foreach (var entry in endpointControls)
            {
                var savedEndpoint = savedEndpoints.Single(target => target.Name == entry.Endpoint.Settings.Name);
                if (entry.Mode.Text != savedEndpoint.Mode || entry.Effort.Text != savedEndpoint.Effort ||
                    entry.Context.Value != savedEndpoint.ContextWindowTokens || service.HasUnsavedEndpointChanges)
                    throw new InvalidOperationException("Discard did not restore both native identifiers and each route's context control.");
            }

            foreach (var entry in endpointControls)
            {
                entry.Model.Text = entry.Original.Model;
                entry.Mode.Text = entry.Original.Mode;
                entry.Effort.Text = entry.Original.Effort;
                entry.Context.Value = entry.Original.ContextWindowTokens;
            }

            await Task.Delay(100);
            service.SaveEndpointsCommand.Execute(null);
            if (service.HasUnsavedEndpointChanges) throw new InvalidOperationException("Endpoint restore was not saved.");

            var completion = new TaskCompletionSource();
            Task operation;
            var operationContext = SynchronizationContext.Current;
            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                operation = (Task)typeof(AiHubViewModel).GetMethod("RunOperationAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(service, new object[] { new Func<CancellationToken, Task>(_ => completion.Task), false });
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(operationContext);
            }
            if (!service.IsBusy || service.MainEndpoint.TestCommand.CanExecute(null) || service.FallbackEndpoint.TestCommand.CanExecute(null)) throw new InvalidOperationException("AI endpoint tests remain enabled while an operation is running.");
            await Task.Run(() => completion.SetResult());
            await operation;
            if (required.Any(control => !control.IsEnabled)) throw new InvalidOperationException("AI service controls did not recover after the operation.");

            NavigationService.Navigate(typeof(DashboardPage));
            await Task.Delay(150);
            NavigationService.Navigate(typeof(GeneralPage));
            await Task.Delay(150);
            if (!ReferenceEquals(page, NavigationService.Frame.Content)) throw new InvalidOperationException("General page was not retained during cached navigation.");
            await CheckEndpointEditorPresentation(page, "cached navigation", endpointControls.Select(entry => (entry.Original.Mode, entry.Original.Effort)).ToArray());
        }
        File.AppendAllText(Report, "AI service controls: initial visible native settings, focused display and selection stability, custom/suggested mode and effort, unfocused fresh-page reload and light/dark display without dirty state, discard and cached navigation, off/on twice, offline policy drafts, independent context save/discard, statistics layouts at 1350/850 px and busy recovery passed.\n");
    }

    private static async Task CheckFocusedNativeIdentifier(ComboBox combo, Control nextFocus, string value)
    {
        // The binding source already contains the fixture value. This verifies its
        // focus/selection lifetime; it does not simulate physical keyboard input.
        combo.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        if (!combo.Focus(FocusState.Keyboard)) throw new InvalidOperationException("Native identifier control could not receive keyboard focus.");
        await Task.Delay(40);
        var editor = Descendants(combo).OfType<TextBox>().Single();
        if (!editor.Focus(FocusState.Keyboard)) throw new InvalidOperationException("Native identifier TextBox could not receive keyboard focus.");
        var elapsed = Stopwatch.StartNew();
        var quiet = Stopwatch.StartNew();
        string Describe() => $"elapsedMs={elapsed.ElapsedMilliseconds}, expectedLength={value.Length}, editorLength={editor.Text.Length}, editorMatches={editor.Text == value}, comboLength={combo.Text.Length}, comboMatches={combo.Text == value}, selection={editor.SelectionStart}+{editor.SelectionLength}, editorFocus={editor.FocusState}, comboFocus={combo.FocusState}";
        void TextChanged(object sender, TextChangedEventArgs args) => quiet.Restart();
        void SelectionChanged(object sender, RoutedEventArgs args) => quiet.Restart();
        async Task WaitForNativeEditingToSettle(string phase)
        {
            var timeout = Stopwatch.StartNew();
            quiet.Restart();
            var previous = (editor.Text, editor.SelectionStart, editor.SelectionLength, editor.FocusState);
            while (timeout.ElapsedMilliseconds < 800)
            {
                await Task.Delay(15);
                var current = (editor.Text, editor.SelectionStart, editor.SelectionLength, editor.FocusState);
                if (current != previous) { quiet.Restart(); previous = current; }
                if (quiet.ElapsedMilliseconds >= 60)
                {
                    return;
                }
            }
            throw new InvalidOperationException("Native editing did not settle during " + phase + ": " + Describe());
        }
        editor.TextChanged += TextChanged;
        editor.SelectionChanged += SelectionChanged;
        try
        {
            // Native focus processing selects all. Establish the explicit selection
            // only after that setup finishes, as a subsequent user selection would.
            await WaitForNativeEditingToSettle("focus");
            if (editor.Text != value || combo.Text != value)
                throw new InvalidOperationException("Focusing the native identifier lost its bound value: " + Describe());
            editor.Select(7, 3);
            await Task.Delay(40);
            if (editor.Text != value || editor.SelectionStart != 7 || editor.SelectionLength != 3)
                throw new InvalidOperationException("The focused native identifier reset its text or selection: " + Describe());
            if (!nextFocus.Focus(FocusState.Keyboard)) throw new InvalidOperationException("Could not move focus out of the native identifier control.");
            await Task.Delay(40);
            if (combo.Text != value) throw new InvalidOperationException("Leaving the native editor did not retain its bound identifier: " + Describe());
        }
        finally
        {
            editor.TextChanged -= TextChanged;
            editor.SelectionChanged -= SelectionChanged;
        }
    }

    private static async Task CheckEndpointEditorPresentation(GeneralPage page, string phase, (string Mode, string Effort)[] expected)
    {
        await WaitForAiSettingsPresentation(page, phase);
        var service = page.ViewModel.AiServices;
        var routes = new[]
        {
            (Expander: (SettingsExpander)page.FindName("AiMainEndpointExpander"), Endpoint: service.MainEndpoint),
            (Expander: (SettingsExpander)page.FindName("AiFallbackEndpointExpander"), Endpoint: service.FallbackEndpoint),
        };
        for (int index = 0; index < routes.Length; index++)
        {
            var route = routes[index];
            route.Expander.IsExpanded = true;
            route.Expander.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            page.UpdateLayout();
            await Task.Delay(100);
            page.UpdateLayout();
            var editors = route.Expander.Items.OfType<SettingsCard>().Select(card => card.Content).OfType<ComboBox>().ToArray();
            var mode = editors.Single(box => AutomationProperties.GetAutomationId(box).EndsWith("_ApiModeComboBox", StringComparison.Ordinal));
            var effort = editors.Single(box => AutomationProperties.GetAutomationId(box).EndsWith("_EffortComboBox", StringComparison.Ordinal));
            string capturePhase = phase == "first expansion" ? "initial" :
                phase == "fresh saved-page reload" && expected[0].Mode == "fixture-native-api.v2" ? "custom-reload" : null;
            if (capturePhase is not null)
            {
                // Capture the actual field, not a tall expander partly clipped by its
                // scroll viewport. Bringing it into view must not focus or edit it.
                foreach (var field in new[] { (Control: mode, Name: "mode"), (Control: effort, Name: "effort") })
                {
                    field.Control.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
                    await Task.Delay(60);
                    page.UpdateLayout();
                    await RenderPage(field.Control, $"ai-service-{capturePhase}-{route.Endpoint.Settings.Name}-{field.Name}.png");
                }
            }
            CheckEditor(mode, expected[index].Mode, route.Endpoint.Mode, phase + "/" + route.Endpoint.Settings.Name + "/mode");
            CheckEditor(effort, expected[index].Effort, route.Endpoint.Effort, phase + "/" + route.Endpoint.Settings.Name + "/effort");
        }

        static void CheckEditor(ComboBox combo, string expectedValue, string viewModelValue, string context)
        {
            var visibleEditor = Descendants(combo).OfType<TextBox>().SingleOrDefault();
            bool hasRenderedText = Descendants(combo).OfType<TextBlock>().Any(block =>
                block.Text == expectedValue && IsRendered(block) &&
                !Ancestors(block).Any(element => element is ComboBoxItem or Microsoft.UI.Xaml.Controls.Primitives.Popup ||
                    element is FrameworkElement named && named.Name.Contains("Placeholder", StringComparison.OrdinalIgnoreCase)));
            bool hasFocusedEditor = visibleEditor is not null && visibleEditor.Text == expectedValue &&
                visibleEditor.FocusState != FocusState.Unfocused && IsRendered(visibleEditor);
            string editorState = visibleEditor is null ? "<missing>" :
                $"name={visibleEditor.Name}, visibility={visibleEditor.Visibility}, effectiveVisible={Ancestors(visibleEditor).OfType<UIElement>().All(item => item.Visibility == Visibility.Visible)}, opacity={visibleEditor.Opacity:F2}, size={visibleEditor.ActualWidth:F1}x{visibleEditor.ActualHeight:F1}, focus={visibleEditor.FocusState}";
            string hiddenAncestors = string.Join(", ", Ancestors(combo).OfType<FrameworkElement>()
                .Where(element => element.Visibility != Visibility.Visible || element.Opacity <= 0)
                .Select(element => $"{element.GetType().Name}({element.Name}) visibility={element.Visibility}, opacity={element.Opacity:F2}"));
            string templateState = string.Join("; ", Descendants(combo).OfType<FrameworkElement>()
                .Where(element => element is ContentPresenter or TextBlock)
                .Select(element => $"{element.GetType().Name}({element.Name}) visibility={element.Visibility}, effectiveVisible={Ancestors(element).OfType<UIElement>().All(item => item.Visibility == Visibility.Visible)}, opacity={element.Opacity:F2}, size={element.ActualWidth:F1}x{element.ActualHeight:F1}, text='{(element is TextBlock block ? block.Text : (element as ContentPresenter)?.Content as string ?? "<non-string>")}'"));
            File.AppendAllText(Report, $"Native editor {context}: expected='{expectedValue}', model='{viewModelValue}', combo='{combo.Text}', selected='{combo.SelectedItem as string ?? "<none>"}', selectedIndex={combo.SelectedIndex}, comboFocus={combo.FocusState}, renderedText={hasRenderedText}, focusedEditor={hasFocusedEditor}, editorText='{visibleEditor?.Text ?? "<missing>"}', {editorState}; hiddenAncestors=[{hiddenAncestors}]; template=[{templateState}]\n");
            // An unfocused editable ComboBox intentionally sizes its TextBox to zero;
            // its selection presenter must display the same value until editing begins.
            if (!combo.IsEditable || visibleEditor is null || combo.Text != expectedValue ||
                viewModelValue != expectedValue || visibleEditor.Text != expectedValue ||
                (!hasRenderedText && !hasFocusedEditor) ||
                ((context.StartsWith("first expansion/", StringComparison.Ordinal) || context.StartsWith("fresh saved-page reload/", StringComparison.Ordinal) || context.StartsWith("saved theme/", StringComparison.Ordinal)) &&
                    (combo.FocusState != FocusState.Unfocused || visibleEditor.FocusState != FocusState.Unfocused)))
            {
                // Fixture identifiers only; never print endpoint URLs or API keys.
                throw new InvalidOperationException($"Native editor {context}: expected='{expectedValue}', model='{viewModelValue}', combo='{combo.Text}', visible='{visibleEditor?.Text ?? "<missing>"}', selected='{combo.SelectedItem as string ?? "<none>"}', selectedIndex={combo.SelectedIndex}, comboFocus={combo.FocusState}; {editorState}; template=[{templateState}].");
            }

            static bool IsRendered(FrameworkElement element) => element.ActualWidth > 0 && element.ActualHeight > 0 &&
                Ancestors(element).OfType<UIElement>().All(ancestor => ancestor.Visibility == Visibility.Visible && ancestor.Opacity > 0);
        }
    }

    private static async Task WaitForAiSettingsPresentation(GeneralPage page, string phase)
    {
        var surface = (Control)page.FindName("AiServiceSettingsSurface");
        var presented = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check()
        {
            if (page.IsLoaded && surface.Opacity > 0 && surface.IsHitTestVisible &&
                surface.IsEnabled && surface.Visibility == Visibility.Visible && ReferenceEquals(NavigationService.Frame.Content, page))
                presented.TrySetResult();
        }
        void Loaded(object sender, RoutedEventArgs args) => Check();
        page.Loaded += Loaded;
        long opacityToken = surface.RegisterPropertyChangedCallback(UIElement.OpacityProperty, (_, _) => Check());
        long hitTestToken = surface.RegisterPropertyChangedCallback(UIElement.IsHitTestVisibleProperty, (_, _) => Check());
        try
        {
            Check();
            if (await Task.WhenAny(presented.Task, Task.Delay(3000)) != presented.Task)
                throw new InvalidOperationException($"AI settings presentation timed out before {phase}: loaded={page.IsLoaded}, opacity={surface.Opacity}, hitTest={surface.IsHitTestVisible}, mounted={ReferenceEquals(NavigationService.Frame.Content, page)}.");
            await presented.Task;
            File.AppendAllText(Report, $"AI settings presentation ready before {phase}: loaded=True, opacity={surface.Opacity}, hitTest={surface.IsHitTestVisible}.\n");
        }
        finally
        {
            page.Loaded -= Loaded;
            surface.UnregisterPropertyChangedCallback(UIElement.OpacityProperty, opacityToken);
            surface.UnregisterPropertyChangedCallback(UIElement.IsHitTestVisibleProperty, hitTestToken);
        }
    }

    private static async Task CheckEndpointEditorReload(GeneralPage original, (string Mode, string Effort)[] expected, bool verifyThemes)
    {
        // A newly constructed page and view model must populate template children from
        // persisted values without requiring focus, a selection change or an edit.
        var fresh = new GeneralPage();
        try
        {
            NavigationService.Frame.Content = fresh;
            await fresh.ViewModel.AiServices.Initialization;
            await CheckEndpointEditorPresentation(fresh, "fresh saved-page reload", expected);
            if (fresh.ViewModel.AiServices.HasUnsavedEndpointChanges) throw new InvalidOperationException("Loading persisted native identifiers created an unsaved draft.");
            if (verifyThemes)
            {
                foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
                {
                    fresh.RequestedTheme = theme;
                    await Task.Delay(100);
                    fresh.UpdateLayout();
                    await CheckEndpointEditorPresentation(fresh, "saved theme/" + theme, expected);
                    if (fresh.ViewModel.AiServices.HasUnsavedEndpointChanges) throw new InvalidOperationException("Changing theme dirtied the saved native identifiers.");
                    await RenderPage((FrameworkElement)fresh.FindName("AiMainEndpointExpander"), $"ai-service-custom-{theme}.png");
                }
            }
        }
        finally
        {
            NavigationService.Frame.Content = original;
            fresh.Dispose();
        }
        await CheckEndpointEditorPresentation(original, "return from fresh page", expected);
    }

    private static IEnumerable<DependencyObject> Ancestors(DependencyObject element)
    {
        for (var current = element; current != null; current = VisualTreeHelper.GetParent(current)) yield return current;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static async Task NavigateAndCheck(Type pageType, bool expected)
    {
        if (!NavigationService.Navigate(pageType)) throw new InvalidOperationException("Navigation failed: " + pageType.Name);
        await Task.Delay(200);
        var page = (Page)NavigationService.Frame.Content;
        var viewModel = page.DataContext;
        bool actual = (bool)viewModel.GetType().GetProperty("IsEnabled").GetValue(viewModel);
        File.AppendAllText(Report, pageType.Name + " expected=" + expected + " actual=" + actual + " cache=" + page.NavigationCacheMode + "\n");
        if (actual != expected) throw new InvalidOperationException("Stale enabled state: " + pageType.Name);
    }
}
