// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Text.Json;
using System.Threading.Tasks;
using Common.UI;
using ManagedCommon;
using Kit.QuickAccess.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Interop;

namespace Kit.QuickAccess.Services;

internal sealed class QuickAccessCoordinator : IQuickAccessCoordinator, IDisposable
{
    private readonly MainWindow _window;
    private readonly QuickAccessLaunchContext _launchContext;
    private readonly SettingsUtils _settingsUtils = SettingsUtils.Default;
    private readonly object _generalSettingsLock = new();
    private readonly object _ipcLock = new();
    private readonly SettingsOpenRequestBroker _settingsRequests;
    private TwoWayPipeMessageIPCManaged? _ipcManager;
    private bool _ipcUnavailableLogged;

    public QuickAccessCoordinator(MainWindow window, QuickAccessLaunchContext launchContext)
    {
        _window = window;
        _launchContext = launchContext;
        _settingsRequests = new SettingsOpenRequestBroker(
            payload => TrySendIpcMessage(payload, "open settings"),
            page => SettingsDeepLink.OpenSettings(Enum.Parse<SettingsDeepLink.SettingsWindow>(page)),
            TimeSpan.FromMilliseconds(1500));
        InitializeIpc();
    }

    public void HideFlyout()
    {
        _window.RequestHide();
    }

    public void OpenSettings()
    {
        OpenSettingsPage(SettingsDeepLink.SettingsWindow.Dashboard);
    }

    public void OpenModuleSettings(ModuleType moduleType)
    {
        var settingsWindow = moduleType switch
        {
            ModuleType.Awake => SettingsDeepLink.SettingsWindow.Awake,
            ModuleType.LightSwitch => SettingsDeepLink.SettingsWindow.LightSwitch,
            ModuleType.Localserver => SettingsDeepLink.SettingsWindow.Localserver,
            ModuleType.UDPtest => SettingsDeepLink.SettingsWindow.UDPtest,
            ModuleType.NetMap => SettingsDeepLink.SettingsWindow.NetMap,
            ModuleType.AIHub => SettingsDeepLink.SettingsWindow.AIHub,
            ModuleType.Winget => SettingsDeepLink.SettingsWindow.Winget,
            _ => SettingsDeepLink.SettingsWindow.Dashboard,
        };

        OpenSettingsPage(settingsWindow);
    }

    public void OpenGeneralSettingsForUpdates()
    {
        OpenSettingsPage(SettingsDeepLink.SettingsWindow.Overview);
    }

    private async void OpenSettingsPage(SettingsDeepLink.SettingsWindow page)
    {
        _window.RequestHide();
        try
        {
            await _settingsRequests.OpenAsync(page.ToString());
        }
        catch (Exception ex)
        {
            Logger.LogError("Quick Access settings activation failed.", ex);
        }
    }

    public Task<bool> ShowDocumentationAsync()
    {
        Logger.LogInfo("QuickAccessCoordinator.ShowDocumentationAsync is not yet connected.");
        return Task.FromResult(false);
    }

    public bool UpdateModuleEnabled(ModuleType moduleType, bool isEnabled)
        => TrySendIpcMessage($"{{\"module_status\": {{\"{ModuleHelper.GetModuleKey(moduleType)}\": {isEnabled.ToString().ToLowerInvariant()}}}}}", "module status update");

    public void OnModuleLaunched(ModuleType moduleType)
    {
        Logger.LogInfo($"QuickAccessLauncher invoked module {moduleType}.");
    }

    public void Dispose()
    {
        _settingsRequests.Dispose();
        DisposeIpc();
    }

    private void InitializeIpc()
    {
        if (string.IsNullOrEmpty(_launchContext.RunnerPipeName) || string.IsNullOrEmpty(_launchContext.AppPipeName))
        {
            Logger.LogWarning("QuickAccessCoordinator: IPC pipe names not provided. Runner will not receive updates.");
            return;
        }

        try
        {
            _ipcManager = new TwoWayPipeMessageIPCManaged(_launchContext.AppPipeName, _launchContext.RunnerPipeName, OnIpcMessageReceived);
            _ipcManager.Start();
            _ipcUnavailableLogged = false;
        }
        catch (Exception ex)
        {
            Logger.LogError("QuickAccessCoordinator: failed to start IPC channel to runner.", ex);
            DisposeIpc();
        }
    }

    private void OnIpcMessageReceived(string message)
    {
        if (message.Length > 1024)
        {
            return;
        }

        try
        {
            using var response = JsonDocument.Parse(message);
            if (response.RootElement.ValueKind == JsonValueKind.Object
                && response.RootElement.TryGetProperty("open_settings_ack", out var id)
                && id.ValueKind == JsonValueKind.String)
            {
                _settingsRequests.Acknowledge(id.GetString() ?? string.Empty);
            }
        }
        catch (JsonException)
        {
            Logger.LogWarning("Quick Access ignored a malformed Runner response.");
        }
    }

    public void SendSortOrderUpdate(GeneralSettings generalSettings)
    {
        TrySendIpcMessage($"{{\"general\":{{\"dashboard_sort_order\":{(int)generalSettings.DashboardSortOrder}}}}}", "sort order update");
    }

    private bool TrySendIpcMessage(string payload, string operationDescription)
    {
        lock (_ipcLock)
        {
            if (_ipcManager == null)
            {
                if (!_ipcUnavailableLogged)
                {
                    _ipcUnavailableLogged = true;
                    Logger.LogWarning($"QuickAccessCoordinator: unable to send {operationDescription} because IPC is not available.");
                }

                return false;
            }

            try
            {
                _ipcManager.Send(payload);
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"QuickAccessCoordinator: failed to send {operationDescription}.", ex);
                return false;
            }
        }
    }

    private void DisposeIpc()
    {
        lock (_ipcLock)
        {
            if (_ipcManager == null)
            {
                return;
            }

            try
            {
                _ipcManager.End();
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"QuickAccessCoordinator: exception while shutting down IPC. {ex.Message}");
            }

            _ipcManager.Dispose();
            _ipcManager = null;
            _ipcUnavailableLogged = false;
        }
    }
}
