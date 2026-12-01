#pragma once

#include <common/utils/json.h>
#include <map>
#include <string>

enum class DashboardSortOrder
{
    Alphabetical = 0,
    ByStatus = 1,
};

struct GeneralSettings
{
    bool isStartupEnabled;
    bool showSystemTrayIcon;
    bool showThemeAdaptiveTrayIcon;
    std::wstring startupDisabledReason;
    std::map<std::wstring, bool> isModulesEnabledMap;
    bool isElevated;
    bool isRunElevated;
    bool isAdmin;
    bool enableWarningsElevatedApps;
    bool enableQuickAccess;
    bool showNewUpdatesToastNotification;
    bool downloadUpdatesAutomatically;
    bool showWhatsNewAfterUpdates;
    bool enableExperimentation;
    DashboardSortOrder dashboardSortOrder;
    std::wstring theme;
    std::wstring uiFontFamily = L"system";
    int uiFontSize = 14;
    std::wstring systemTheme;
    std::wstring powerToysVersion;

    // Flag to indicate whether durable settings were successfully read from disk.
    bool isDataLoadedSuccessfully = true;
    // The same read used for module-state merging. Keep it local to this snapshot
    // so launch-time persistence can skip no-op writes without another disk read.
    std::optional<json::JsonObject> durableSettings;

    json::JsonObject to_json();
};

json::JsonObject load_general_settings();
GeneralSettings get_general_settings();
// Runner UI-thread snapshot, updated by load/apply_general_settings. This avoids
// durable settings IO and startup-task enumeration in tray input handlers.
bool is_quick_access_enabled();
void apply_general_settings(const json::JsonObject& general_configs, bool save = true);
void apply_module_status_update(const json::JsonObject& module_config, bool save = true);
void start_enabled_kit_modules(const json::JsonObject& general_settings);
inline void start_enabled_powertoys(const json::JsonObject& general_settings)
{
    start_enabled_kit_modules(general_settings);
}
