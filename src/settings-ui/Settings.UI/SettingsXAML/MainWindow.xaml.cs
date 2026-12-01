// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Threading.Tasks;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using ManagedCommon;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Data.Json;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinRT.Interop;
using WinUIEx;

namespace Kit.Settings.UI
{
    public sealed partial class MainWindow : WindowEx
    {
        private bool _closePending;
        private bool _closeApproved;
        private bool _shutdownCloseRequested;
        private DispatcherTimer _placementDebounceTimer;

        internal Func<Task<bool>> FlushPendingSettingsAsync { get; set; }

        internal Func<bool> KeepAliveForBackgroundWork { get; set; }

        // Runner owns this resident window. Standalone/debug harnesses retain the
        // normal close-to-exit behavior; Runner shutdown always overrides residency.
        internal bool RetainForTray { get; set; } = App.PowerToysPID > 0;

        internal void CloseForShutdown()
        {
            _shutdownCloseRequested = true;
            Close();
        }

        public MainWindow(bool createHidden = false)
        {
            App.LogStartupTiming("MainWindow: ctor enter");
            this.Activated += Window_Activated_SetIcon;

            App.ThemeService.ThemeChanged += OnThemeChanged;
            App.ThemeService.ApplyTheme();
            App.LogStartupTiming("MainWindow: theme applied");

            this.ExtendsContentIntoTitleBar = true;
            App.LogStartupTiming("MainWindow: titlebar extended");

            ShellPage.SetElevationStatus(App.IsElevated);
            ShellPage.SetIsUserAnAdmin(App.IsUserAnAdmin);

            var hWnd = WindowNative.GetWindowHandle(this);
            var placement = WindowHelper.DeserializePlacementOrDefault(hWnd);
            App.LogStartupTiming("MainWindow: placement deserialized");
            if (createHidden)
            {
                placement.ShowCmd = NativeMethods.SW_HIDE;
            }

            // Restore the last known placement on the first activation
            this.Activated += Window_Activated;
            NativeMethods.SetWindowPlacement(hWnd, ref placement);
            App.LogStartupTiming("MainWindow: placement set");
            this.AppWindow.Changed += OnAppWindowChanged;
            this.AppWindow.IsShownInSwitchers = true;
            App.LogStartupTiming("MainWindow: placement restored");

            var loader = ResourceLoaderInstance.ResourceLoader;
            Title = App.IsElevated ? loader.GetString("SettingsWindow_AdminTitle") : loader.GetString("SettingsWindow_Title");

            // send IPC Message
            ShellPage.SetDefaultSndMessageCallback(msg =>
            {
                // IPC Manager is null when launching runner directly
                App.GetTwoWayIPCManager()?.Send(msg);
            });

            // send IPC Message
            ShellPage.SetRestartAdminSndMessageCallback(msg =>
            {
                var ipcManager = App.GetTwoWayIPCManager();
                if (ipcManager != null)
                {
                    ipcManager.Send(msg);

                    // Send queues asynchronously. Keep the IPC process alive until
                    // the runner accepts the request and closes the old Settings instance.
                    return;
                }
                else
                {
                    var processPath = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(processPath))
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = processPath,
                            UseShellExecute = true,
                        });
                    }
                }

                Environment.Exit(0); // Standalone mode has no runner to own shutdown.
            });

            // send IPC Message
            ShellPage.SetCheckForUpdatesMessageCallback(msg =>
            {
                App.GetTwoWayIPCManager()?.Send(msg);
            });

            // open main window
            ShellPage.SetOpenMainWindowCallback(type =>
            {
                DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () =>
                     App.OpenSettingsWindow(type));
            });

            // open main window
            ShellPage.SetUpdatingGeneralSettingsCallback((ModuleType moduleType, bool isEnabled) =>
            {
                SettingsRepository<GeneralSettings> repository = SettingsRepository<GeneralSettings>.GetInstance(SettingsUtils.Default);
                GeneralSettings generalSettingsConfig = repository.SettingsConfig;
                bool needToUpdate = ModuleHelper.GetIsModuleEnabled(generalSettingsConfig, moduleType) != isEnabled;

                if (needToUpdate)
                {
                    ModuleHelper.SetIsModuleEnabled(generalSettingsConfig, moduleType, isEnabled);
                    var outgoing = new OutGoingGeneralSettings(generalSettingsConfig);

                    // Save settings to file
                    SettingsUtils.Default.SaveSettings(generalSettingsConfig.ToJsonString());

                    // Send IPC message asynchronously to avoid blocking UI and potential recursive calls
                    Task.Run(() =>
                    {
                        ShellPage.SendDefaultIPCMessage(outgoing.ToString());
                    });

                    ShellPage.ShellHandler?.SignalGeneralDataUpdate();
                }

                return needToUpdate;
            });

            App.LogStartupTiming("MainWindow: callbacks registered");

            this.InitializeComponent();
            WindowHelper.SetTheme(this, App.ThemeService.Theme);
            AppearanceService.Attach(this);
            App.LogStartupTiming("MainWindow: InitializeComponent completed");
            SetTitleBar();
            App.LogStartupTiming("MainWindow: SetTitleBar completed");

            // receive IPC Message
            App.IPCMessageReceivedCallback = (string msg) =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (App.GetSettingsWindow() != this || ShellPage.ShellHandler?.IPCResponseHandleList == null)
                    {
                        return;
                    }

                    var success = JsonObject.TryParse(msg, out JsonObject json);
                    if (success)
                    {
                        foreach (Action<JsonObject> handle in ShellPage.ShellHandler.IPCResponseHandleList.ToArray())
                        {
                            handle(json);
                        }
                    }
                    else
                    {
                        Logger.LogError("Failed to parse JSON from IPC message.");
                    }
                });
            };
        }

        private void SetTitleBar()
        {
            this.ExtendsContentIntoTitleBar = true;
            this.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            this.SetTitleBar(shellPage.TitleBar);
            shellPage.ActualThemeChanged -= OnShellActualThemeChanged;
            shellPage.ActualThemeChanged += OnShellActualThemeChanged;
            UpdateTitleBarCaptionButtons(shellPage.ActualTheme);
            WindowHelpers.ForceTopBorder1PixelInsetOnWindows10(WindowNative.GetWindowHandle(this));
            EnsureSupportedBackdrop();
        }

        private void OnShellActualThemeChanged(FrameworkElement sender, object args)
        {
            UpdateTitleBarCaptionButtons(sender.ActualTheme);
        }

        private void UpdateTitleBarCaptionButtons(ElementTheme actualTheme)
        {
            var titleBar = this.AppWindow?.TitleBar;
            if (titleBar == null)
            {
                return;
            }

            var accessibilitySettings = new AccessibilitySettings();
            if (accessibilitySettings.HighContrast)
            {
                titleBar.ButtonBackgroundColor = null;
                titleBar.ButtonForegroundColor = null;
                titleBar.ButtonHoverBackgroundColor = null;
                titleBar.ButtonHoverForegroundColor = null;
                titleBar.ButtonPressedBackgroundColor = null;
                titleBar.ButtonPressedForegroundColor = null;
                titleBar.ButtonInactiveBackgroundColor = null;
                titleBar.ButtonInactiveForegroundColor = null;
                return;
            }

            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            if (actualTheme == ElementTheme.Dark)
            {
                titleBar.ButtonForegroundColor = Colors.White;
                titleBar.ButtonHoverForegroundColor = Colors.White;
                titleBar.ButtonPressedForegroundColor = Color.FromArgb(0xC5, 0xFF, 0xFF, 0xFF);
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
            }
            else
            {
                titleBar.ButtonForegroundColor = Color.FromArgb(0xE4, 0x00, 0x00, 0x00);
                titleBar.ButtonHoverForegroundColor = Colors.Black;
                titleBar.ButtonPressedForegroundColor = Color.FromArgb(0x9E, 0x00, 0x00, 0x00);
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x09, 0x00, 0x00, 0x00);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x06, 0x00, 0x00, 0x00);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0x5C, 0x00, 0x00, 0x00);
            }
        }

        // Mica requires Windows 11. On older systems fall back to desktop acrylic so the
        // shell keeps a translucent material instead of a flat solid fill.
        private void EnsureSupportedBackdrop()
        {
            if (Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
            {
                return;
            }

            SystemBackdrop = Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported()
                ? new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop()
                : null;
        }

        public void NavigateToSection(Type type)
        {
            ShellPage.Navigate(type);
        }

        internal void RefreshLocalization()
        {
            var loader = ResourceLoaderInstance.ResourceLoader;
            Title = App.IsElevated ? loader.GetString("SettingsWindow_AdminTitle") : loader.GetString("SettingsWindow_Title");
        }

        public void CloseHiddenWindow()
        {
            var hWnd = WindowNative.GetWindowHandle(this);
            if (!NativeMethods.IsWindowVisible(hWnd))
            {
                Close();
            }
        }

        private const string KitTrayIconWindowClass = "KitTrayIconWindow";

        private void Window_Closed(object sender, WindowEventArgs args)
        {
            if (!_closeApproved && FlushPendingSettingsAsync is { } flush)
            {
                args.Handled = true;
                if (!_closePending)
                {
                    _ = FlushSettingsAndCloseAsync(flush);
                }

                return;
            }

            _placementDebounceTimer?.Stop();
            var hWnd = WindowNative.GetWindowHandle(this);
            WindowHelper.SerializePlacement(hWnd);

            if (_shutdownCloseRequested || (!RetainForTray && KeepAliveForBackgroundWork?.Invoke() != true))
            {
                AppearanceService.Detach(this);
                this.AppWindow.Changed -= OnAppWindowChanged;
                App.ThemeService.ThemeChanged -= OnThemeChanged;
                shellPage.ActualThemeChanged -= OnShellActualThemeChanged;
                App.IPCMessageReceivedCallback = null;
                shellPage.Dispose();
                App.ClearSettingsWindow();
                Application.Current.Exit();
            }
            else
            {
                args.Handled = true;
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_HIDE);
            }
        }

        private async Task FlushSettingsAndCloseAsync(Func<Task<bool>> flush)
        {
            _closePending = true;
            try
            {
                if (await flush() && DispatcherQueue.TryEnqueue(() =>
                {
                    _closeApproved = true;
                    try
                    {
                        Close();
                    }
                    finally
                    {
                        _closeApproved = false;
                        _closePending = false;
                    }
                }))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to save settings before closing: {ex.GetType().Name}");
            }

            _closePending = false;
        }

        private void Window_Activated_SetIcon(object sender, WindowActivatedEventArgs args)
        {
            // Set window icon
            this.SetIcon("Assets\\Settings\\icon.ico");
        }

        private void Window_Activated(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                this.Activated -= Window_Activated;
                var hWnd = WindowNative.GetWindowHandle(this);
                var placement = WindowHelper.DeserializePlacementOrDefault(hWnd);
                NativeMethods.SetWindowPlacement(hWnd, ref placement);
            }
        }

        private void OnThemeChanged(object sender, ElementTheme theme)
        {
            WindowHelper.SetTheme(this, theme);
        }

        internal void EnsurePageIsSelected()
        {
            ShellPage.EnsurePageIsSelected();
        }

        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            if (args.DidPositionChange || args.DidSizeChange)
            {
                var hWnd = WindowNative.GetWindowHandle(this);
                if (NativeMethods.IsIconic(hWnd))
                {
                    return;
                }

                if (_placementDebounceTimer == null)
                {
                    _placementDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                    _placementDebounceTimer.Tick += (s, e) =>
                    {
                        _placementDebounceTimer.Stop();
                        var currentHWnd = WindowNative.GetWindowHandle(this);
                        if (!NativeMethods.IsIconic(currentHWnd))
                        {
                            WindowHelper.SerializePlacement(currentHWnd);
                        }
                    };
                }

                _placementDebounceTimer.Stop();
                _placementDebounceTimer.Start();
            }
        }
    }
}
