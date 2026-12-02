// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Abstractions;
using System.Threading;
using System.Threading.Tasks;
using Common.UI;
using Kit.GPOWrapper;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Library.Interfaces;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.ViewModels;
using ManagedCommon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Devices.Geolocation;

namespace Kit.Settings.UI.Views
{
    public sealed partial class LightSwitchPage : NavigablePage, IRefreshablePage, ILiveLocalizable
    {
        private static readonly TimeSpan GeoLocationTimeout = TimeSpan.FromSeconds(10);

        private readonly string appName = "LightSwitch";
        private readonly SettingsUtils settingsUtils;
        private readonly Func<string, int> sendConfigMsg = ShellPage.SendDefaultIPCMessage;

        private readonly SettingsRepository<GeneralSettings> generalSettingsRepository;
        private readonly SettingsRepository<LightSwitchSettings> moduleSettingsRepository;

        private readonly IFileSystem fileSystem;
        private readonly IFileSystemWatcher fileSystemWatcher;
        private readonly DispatcherQueue dispatcherQueue;
        private readonly MainWindow settingsWindow;
        private (long Started, long ConfigurationReady, double ReloadMs, long ViewModelReady, long XamlReady)? firstLoad;
        private bool suppressViewModelUpdates;
        private bool disposed;
        private string locationErrorResourceKey;

        private LightSwitchViewModel ViewModel { get; set; }

        public LightSwitchPage()
        {
            long started = Stopwatch.GetTimestamp();
            this.settingsUtils = SettingsUtils.Default;
            this.sendConfigMsg = ShellPage.SendDefaultIPCMessage;

            this.generalSettingsRepository = SettingsRepository<GeneralSettings>.GetInstance(this.settingsUtils);
            this.moduleSettingsRepository = SettingsRepository<LightSwitchSettings>.GetInstance(this.settingsUtils);

            var settingsPath = this.settingsUtils.GetSettingsFilePath(this.appName);
            this.dispatcherQueue = DispatcherQueue.GetForCurrentThread();
            this.fileSystem = new FileSystem();

            var initialization = InitializeSettings(
                this.fileSystem, settingsPath, this.moduleSettingsRepository, OnSettingsChanged);
            this.fileSystemWatcher = initialization.Watcher;
            long configurationReady = Stopwatch.GetTimestamp();

            // Pass them into the ViewModel
            this.ViewModel = new LightSwitchViewModel(this.generalSettingsRepository, initialization.Settings, ShellPage.SendDefaultIPCMessage);
            this.ViewModel.PropertyChanged += ViewModel_PropertyChanged;

            this.LoadSettings(this.generalSettingsRepository, this.moduleSettingsRepository);

            DataContext = this.ViewModel;

            long viewModelReady = Stopwatch.GetTimestamp();
            this.InitializeComponent();
            this.firstLoad = (started, configurationReady, initialization.ReloadMs, viewModelReady, Stopwatch.GetTimestamp());
            Loaded += LightSwitchPage_Loaded;
            this.settingsWindow = App.GetSettingsWindow();
            this.settingsWindow.Closed += OnSettingsWindowClosed;
        }

        protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            RefreshEnabledState();
        }

        private void OnSettingsWindowClosed(object sender, WindowEventArgs args)
        {
            if (args.Handled || this.disposed)
            {
                return;
            }

            this.disposed = true;
            this.settingsWindow.Closed -= OnSettingsWindowClosed;
            this.fileSystemWatcher.EnableRaisingEvents = false;
            this.fileSystemWatcher.Dispose();
            this.ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            this.ViewModel.Dispose();
        }

        public void RefreshEnabledState()
        {
            this.ViewModel.RefreshEnabledState();
        }

        public void RefreshLocalization()
        {
            if (!string.IsNullOrEmpty(this.locationErrorResourceKey))
            {
                this.LocationErrorText.Text = ResourceLoaderInstance.ResourceLoader.GetString(this.locationErrorResourceKey);
            }
        }

        internal static (IFileSystemWatcher Watcher, LightSwitchSettings Settings, double ReloadMs) InitializeSettings(
            IFileSystem fileSystem,
            string settingsPath,
            ISettingsRepository<LightSwitchSettings> settingsRepository,
            Action onChanged)
        {
            // Dashboard can have cached this repository before a CLI file replacement.
            // Subscribe first so an edit during the initial read also triggers a reload.
            var watcher = CreateSettingsWatcher(fileSystem, settingsPath, onChanged);
            try
            {
                long reloadStarted = Stopwatch.GetTimestamp();
                settingsRepository.ReloadSettings();

                // Preserve the repository's cached/default fallback if reading fails.
                var settings = settingsRepository.SettingsConfig;
                return (watcher, settings, Stopwatch.GetElapsedTime(reloadStarted).TotalMilliseconds);
            }
            catch
            {
                watcher.Dispose();
                throw;
            }
        }

        internal static IFileSystemWatcher CreateSettingsWatcher(IFileSystem fileSystem, string settingsPath, Action onChanged)
        {
            var watcher = fileSystem.FileSystemWatcher.New();
            watcher.Path = fileSystem.Path.GetDirectoryName(settingsPath);
            watcher.Filter = fileSystem.Path.GetFileName(settingsPath);

            // CLI saves replace the file. FileName enables the rename/create notifications.
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.FileName;
            watcher.Changed += SettingsChanged;
            watcher.Created += SettingsChanged;
            watcher.Renamed += SettingsChanged;
            watcher.EnableRaisingEvents = true;
            return watcher;

            void SettingsChanged(object sender, FileSystemEventArgs e) => onChanged();
        }

        private void LightSwitchPage_Loaded(object sender, RoutedEventArgs e)
        {
            long loadedStarted = Stopwatch.GetTimestamp();
            if (this.ViewModel.SearchLocations.Count == 0)
            {
                foreach (var city in SearchLocationLoader.GetAll())
                {
                    this.ViewModel.SearchLocations.Add(city);
                }
            }

            this.ViewModel.InitializeScheduleMode();
            this.ViewModel.OnPageLoaded();

            if (this.firstLoad is { } load)
            {
                this.firstLoad = null;
                long finished = Stopwatch.GetTimestamp();

                // Capture timestamps on the UI thread, then format and write once per page instance.
                _ = Task.Run(() => Logger.LogInfo(string.Create(
                    CultureInfo.InvariantCulture,
                    $"LIGHTSWITCH_LOADING: stage=first-loaded; configurationMs={Ms(load.Started, load.ConfigurationReady):F1}; reloadWithinConfigurationMs={load.ReloadMs:F1}; viewModelMs={Ms(load.ConfigurationReady, load.ViewModelReady):F1}; xamlMs={Ms(load.ViewModelReady, load.XamlReady):F1}; xamlToLoadedHandlerMs={Ms(load.XamlReady, loadedStarted):F1}; loadedHandlerMs={Ms(loadedStarted, finished):F1}; totalMs={Ms(load.Started, finished):F1}")));
            }

            static double Ms(long start, long end) => Stopwatch.GetElapsedTime(start, end).TotalMilliseconds;
        }

        private async void GetGeoLocation_Click(object sender, RoutedEventArgs e)
        {
            this.LatitudeBox.IsEnabled = false;
            this.LongitudeBox.IsEnabled = false;
            this.SyncButton.IsEnabled = false;
            this.SyncLoader.IsActive = true;
            this.SyncLoader.Visibility = Visibility.Visible;
            this.LocationResultPanel.Visibility = Visibility.Collapsed;
            this.LocationErrorText.Visibility = Visibility.Collapsed;

            try
            {
                // Request access
                var accessStatus = await Geolocator.RequestAccessAsync();
                if (accessStatus != GeolocationAccessStatus.Allowed)
                {
                    ShowLocationError("LightSwitch_LocationError_Unavailable");
                    return;
                }

                var geolocator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };

                using var cts = new CancellationTokenSource(GeoLocationTimeout);
                var positionTask = geolocator.GetGeopositionAsync().AsTask(cts.Token);
                Geoposition pos = await positionTask;

                double latitude = Math.Round(pos.Coordinate.Point.Position.Latitude);
                double longitude = Math.Round(pos.Coordinate.Point.Position.Longitude);

                ViewModel.LocationPanelLatitude = latitude;
                ViewModel.LocationPanelLongitude = longitude;

                var result = SunCalc.CalculateSunriseSunset(latitude, longitude, DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day);

                this.ViewModel.LocationPanelLightTimeMinutes = (result.SunriseHour * 60) + result.SunriseMinute;
                this.ViewModel.LocationPanelDarkTimeMinutes = (result.SunsetHour * 60) + result.SunsetMinute;

                // Since we use this mode, we can remove the selected city data.
                this.ViewModel.SelectedCity = null;

                this.SyncButton.IsEnabled = true;
                this.SyncLoader.IsActive = false;
                this.SyncLoader.Visibility = Visibility.Collapsed;
                this.LocationDialog.IsPrimaryButtonEnabled = true;
                this.LatitudeBox.IsEnabled = true;
                this.LongitudeBox.IsEnabled = true;
                this.LocationResultPanel.Visibility = Visibility.Visible;
            }
            catch (OperationCanceledException)
            {
                ShowLocationError("LightSwitch_LocationError_Timeout");
            }
            catch (Exception ex)
            {
                ShowLocationError("LightSwitch_LocationError_Timeout");
                Logger.LogInfo($"Location error: " + ex.Message);
            }
        }

        private void ShowLocationError(string resourceKey)
        {
            this.SyncButton.IsEnabled = true;
            this.SyncLoader.IsActive = false;
            this.SyncLoader.Visibility = Visibility.Collapsed;
            this.LocationResultPanel.Visibility = Visibility.Collapsed;
            this.LatitudeBox.IsEnabled = true;
            this.LongitudeBox.IsEnabled = true;
            this.locationErrorResourceKey = resourceKey;
            this.LocationErrorText.Text = ResourceLoaderInstance.ResourceLoader.GetString(resourceKey);
            this.LocationErrorText.Visibility = Visibility.Visible;
        }

        private void LatLonBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            double latitude = this.LatitudeBox.Value;
            double longitude = this.LongitudeBox.Value;

            if (double.IsNaN(latitude) || double.IsNaN(longitude) || (latitude == 0 && longitude == 0))
            {
                return;
            }

            var result = SunCalc.CalculateSunriseSunset(latitude, longitude, DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day);

            this.ViewModel.LocationPanelLightTimeMinutes = (result.SunriseHour * 60) + result.SunriseMinute;
            this.ViewModel.LocationPanelDarkTimeMinutes = (result.SunsetHour * 60) + result.SunsetMinute;

            this.LocationResultPanel.Visibility = Visibility.Visible;
            if (this.LocationDialog != null)
            {
                this.LocationDialog.IsPrimaryButtonEnabled = true;
            }
        }

        private void LocationDialog_PrimaryButtonClick(object sender, ContentDialogButtonClickEventArgs args)
        {
            if (double.IsNaN(this.LatitudeBox.Value) || double.IsNaN(this.LongitudeBox.Value))
            {
                return;
            }

            double latitude = this.LatitudeBox.Value;
            double longitude = this.LongitudeBox.Value;

            this.ViewModel.UpdateSunTimes(latitude, longitude);

            this.SunriseModeChartState();
        }

        private void ViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (this.disposed || this.suppressViewModelUpdates || this.ViewModel.IsRefreshingModuleSettings)
            {
                return;
            }

            if (e.PropertyName == "IsEnabled")
            {
                if (this.ViewModel.IsEnabled != this.generalSettingsRepository.SettingsConfig.Enabled.LightSwitch)
                {
                    this.generalSettingsRepository.SettingsConfig.Enabled.LightSwitch = this.ViewModel.IsEnabled;

                    var generalSettingsMessage = new OutGoingGeneralSettings(this.generalSettingsRepository.SettingsConfig).ToString();
                    Logger.LogInfo($"Saved general settings from Light Switch page.");

                    this.sendConfigMsg?.Invoke(generalSettingsMessage);
                }
            }
            else
            {
                if (this.ViewModel.ModuleSettings != null)
                {
                    SndLightSwitchSettings currentSettings = new(this.moduleSettingsRepository.SettingsConfig);
                    SndModuleSettings<SndLightSwitchSettings> csIpcMessage = new(currentSettings);

                    SndLightSwitchSettings outSettings = new(this.ViewModel.ModuleSettings);
                    SndModuleSettings<SndLightSwitchSettings> outIpcMessage = new(outSettings);

                    string csMessage = csIpcMessage.ToJsonString();
                    string outMessage = outIpcMessage.ToJsonString();

                    if (!csMessage.Equals(outMessage, StringComparison.Ordinal))
                    {
                        Logger.LogInfo($"Saved Light Switch settings from Light Switch page.");

                        this.sendConfigMsg?.Invoke(outMessage);
                    }
                }
            }
        }

        private void LoadSettings(SettingsRepository<GeneralSettings> generalSettingsRepository, SettingsRepository<LightSwitchSettings> moduleSettingsRepository)
        {
            if (generalSettingsRepository != null)
            {
                if (moduleSettingsRepository != null)
                {
                    UpdateViewModelSettings(moduleSettingsRepository.SettingsConfig, generalSettingsRepository.SettingsConfig);
                }
                else
                {
                    throw new ArgumentNullException(nameof(moduleSettingsRepository));
                }
            }
            else
            {
                throw new ArgumentNullException(nameof(generalSettingsRepository));
            }
        }

        private void UpdateViewModelSettings(LightSwitchSettings lightSwitchSettings, GeneralSettings generalSettings)
        {
            if (lightSwitchSettings != null)
            {
                if (generalSettings != null)
                {
                    this.ViewModel.RefreshEnabledState();
                    this.ViewModel.ModuleSettings = (LightSwitchSettings)lightSwitchSettings.Clone();

                    UpdateEnabledState(generalSettings.Enabled.LightSwitch);
                }
                else
                {
                    throw new ArgumentNullException(nameof(generalSettings));
                }
            }
            else
            {
                throw new ArgumentNullException(nameof(lightSwitchSettings));
            }
        }

        private void OnSettingsChanged()
        {
            if (this.disposed)
            {
                return;
            }

            this.dispatcherQueue.TryEnqueue(() =>
            {
                if (this.disposed)
                {
                    return;
                }

                this.suppressViewModelUpdates = true;
                try
                {
                    this.moduleSettingsRepository.ReloadSettings();
                    this.LoadSettings(this.generalSettingsRepository, this.moduleSettingsRepository);
                }
                finally
                {
                    this.suppressViewModelUpdates = false;
                }
            });
        }

        private void UpdateEnabledState(bool recommendedState)
        {
            ViewModel.RefreshEnabledState();
        }

        private async void SyncLocationButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                this.LocationDialog.IsPrimaryButtonEnabled = false;
                this.LocationResultPanel.Visibility = Visibility.Collapsed;
                this.LocationErrorText.Visibility = Visibility.Collapsed;

                // Pre-check location services availability
                var accessStatus = await Geolocator.RequestAccessAsync();
                if (accessStatus != GeolocationAccessStatus.Allowed)
                {
                    this.SyncButton.IsEnabled = false;
                    this.locationErrorResourceKey = "LightSwitch_LocationError_Unavailable";
                    this.LocationErrorText.Text = ResourceLoaderInstance.ResourceLoader.GetString("LightSwitch_LocationError_Unavailable");
                    this.LocationErrorText.Visibility = Visibility.Visible;
                }
                else
                {
                    this.SyncButton.IsEnabled = true;
                }

                this.LocationDialog.RequestedTheme = this.ActualTheme;
                await this.LocationDialog.ShowAsync();
            }
            catch (Exception error)
            {
                Logger.LogError("Could not open the Light Switch location dialog.", error);
            }
        }

        private void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            switch (this.ViewModel.ScheduleMode)
            {
                case "FixedHours":
                    VisualStateManager.GoToState(this, "ManualState", true);
                    this.TimelineCard.Visibility = Visibility.Visible;
                    this.LocationWarningBar.Visibility = Visibility.Collapsed;
                    break;
                case "SunsetToSunrise":
                    VisualStateManager.GoToState(this, "SunsetToSunriseState", true);
                    this.SunriseModeChartState();
                    break;
                case "FollowNightLight":
                    VisualStateManager.GoToState(this, "FollowNightLightState", true);
                    this.TimelineCard.Visibility = Visibility.Collapsed;
                    this.LocationWarningBar.Visibility = Visibility.Collapsed;
                    break;
                default:
                    VisualStateManager.GoToState(this, "OffState", true);
                    this.TimelineCard.Visibility = Visibility.Collapsed;
                    this.LocationWarningBar.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        private void OpenNightLightSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Helpers.StartProcessHelper.Start(Helpers.StartProcessHelper.NightLightSettings);
            }
            catch (Exception ex)
            {
                Logger.LogError("Error while trying to open the system night light settings", ex);
            }
        }

        private void SunriseModeChartState()
        {
            bool hasLocation = TryParseCoordinate(this.ViewModel.Latitude, out double lat) &&
                TryParseCoordinate(this.ViewModel.Longitude, out double lon) &&
                (Math.Abs(lat) > 0.0001 || Math.Abs(lon) > 0.0001);

            if (hasLocation)
            {
                this.TimelineCard.Visibility = Visibility.Visible;
                this.LocationWarningBar.Visibility = Visibility.Collapsed;
            }
            else
            {
                this.TimelineCard.Visibility = Visibility.Collapsed;
                this.LocationWarningBar.Visibility = Visibility.Visible;
            }
        }

        private static bool TryParseCoordinate(string value, out double parsed)
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return !double.IsNaN(parsed) && !double.IsInfinity(parsed);
            }

            if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return !double.IsNaN(parsed) && !double.IsInfinity(parsed);
            }

            parsed = 0;
            return false;
        }
    }
}
