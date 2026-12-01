#include "pch.h"
#include "module_hotkeys.h"
#include "general_settings.h"
#include "general_settings_reader.h"
#include "auto_start_helper.h"
#include "tray_icon.h"
#include "quick_access_host.h"
#include "Generated files/resource.h"

#include <common/SettingsAPI/settings_helpers.h>
#include "kit_module.h"
#include <common/themes/windows_colors.h>

#include "trace.h"
#include <common/utils/elevation.h>
#include <common/version/version.h>

#include <common/utils/resources.h>
#include <cmath>

namespace
{
    std::wstring parse_ui_font_family(const json::JsonObject& obj, const std::wstring& fallback)
    {
        if (!obj.HasKey(L"ui_font_family"))
        {
            return fallback;
        }

        return json::has(obj, L"ui_font_family", json::JsonValueType::String) &&
                       obj.GetNamedString(L"ui_font_family") == L"Noto Sans SC"
                   ? L"Noto Sans SC"
                   : L"system";
    }

    int parse_ui_font_size(const json::JsonObject& obj, int fallback)
    {
        if (!obj.HasKey(L"ui_font_size"))
        {
            return fallback;
        }

        if (json::has(obj, L"ui_font_size", json::JsonValueType::Number))
        {
            const double size = obj.GetNamedNumber(L"ui_font_size");
            if (size >= 12 && size <= 20 && size == std::trunc(size))
            {
                return static_cast<int>(size);
            }
        }

        return 14;
    }

    DashboardSortOrder parse_dashboard_sort_order(const json::JsonObject& obj, DashboardSortOrder fallback)
    {
        if (json::has(obj, L"dashboard_sort_order", json::JsonValueType::Number))
        {
            const auto raw_value = static_cast<int>(obj.GetNamedNumber(L"dashboard_sort_order", static_cast<double>(static_cast<int>(fallback))));
            return raw_value == static_cast<int>(DashboardSortOrder::ByStatus) ? DashboardSortOrder::ByStatus : DashboardSortOrder::Alphabetical;
        }

        if (json::has(obj, L"dashboard_sort_order", json::JsonValueType::String))
        {
            const auto raw = obj.GetNamedString(L"dashboard_sort_order");
            if (raw == L"ByStatus")
            {
                return DashboardSortOrder::ByStatus;
            }

            if (raw == L"Alphabetical")
            {
                return DashboardSortOrder::Alphabetical;
            }
        }

        return fallback;
    }

    std::optional<json::JsonObject> load_general_settings_checked()
    {
        return general_settings::load_from_file_checked(PTSettingsHelper::get_powertoys_general_save_file_location());
    }

    std::optional<bool> cached_startup_enabled;
    ULONGLONG cached_startup_enabled_tick = 0;
    constexpr ULONGLONG startup_status_cache_ttl_ms = 30000;

    bool get_cached_auto_start_task_active()
    {
        const ULONGLONG now = GetTickCount64();
        if (!cached_startup_enabled.has_value() || (now - cached_startup_enabled_tick) >= startup_status_cache_ttl_ms)
        {
            cached_startup_enabled = is_auto_start_task_active_for_this_user();
            cached_startup_enabled_tick = now;
        }

        return *cached_startup_enabled;
    }

    void invalidate_auto_start_task_cache()
    {
        cached_startup_enabled.reset();
    }
}

// TODO: would be nice to get rid of these globals, since they're basically cached json settings
static std::wstring settings_theme = L"system";
static std::wstring ui_font_family = L"system";
static int ui_font_size = 14;
static bool show_tray_icon = true;
static bool show_theme_adaptive_tray_icon = false;
static bool run_as_elevated = false;
static bool show_new_updates_toast_notification = false;
static bool download_updates_automatically = false;
static bool show_whats_new_after_updates = false;
static bool enable_experimentation = false;
static bool enable_warnings_elevated_apps = true;
static bool enable_quick_access = false;
static DashboardSortOrder dashboard_sort_order = DashboardSortOrder::Alphabetical;

bool is_quick_access_enabled()
{
    return enable_quick_access;
}

json::JsonObject GeneralSettings::to_json()
{
    json::JsonObject result;

    result.SetNamedValue(L"startup", json::value(isStartupEnabled));
    if (!startupDisabledReason.empty())
    {
        result.SetNamedValue(L"startup_disabled_reason", json::value(startupDisabledReason));
    }

    json::JsonObject enabled;
    for (const auto& [name, isEnabled] : isModulesEnabledMap)
    {
        enabled.SetNamedValue(name, json::value(isEnabled));
    }
    result.SetNamedValue(L"enabled", std::move(enabled));

    result.SetNamedValue(L"show_tray_icon", json::value(showSystemTrayIcon));
    result.SetNamedValue(L"show_theme_adaptive_tray_icon", json::value(showThemeAdaptiveTrayIcon));
    result.SetNamedValue(L"is_elevated", json::value(isElevated));
    result.SetNamedValue(L"run_elevated", json::value(isRunElevated));
    result.SetNamedValue(L"show_new_updates_toast_notification", json::value(showNewUpdatesToastNotification));
    result.SetNamedValue(L"download_updates_automatically", json::value(downloadUpdatesAutomatically));
    result.SetNamedValue(L"show_whats_new_after_updates", json::value(showWhatsNewAfterUpdates));
    result.SetNamedValue(L"enable_experimentation", json::value(enableExperimentation));
    result.SetNamedValue(L"dashboard_sort_order", json::value(static_cast<int>(dashboardSortOrder)));
    result.SetNamedValue(L"is_admin", json::value(isAdmin));
    result.SetNamedValue(L"enable_warnings_elevated_apps", json::value(enableWarningsElevatedApps));
    result.SetNamedValue(L"enable_quick_access", json::value(enableQuickAccess));
    result.SetNamedValue(L"theme", json::value(theme));
    result.SetNamedValue(L"ui_font_family", json::value(uiFontFamily));
    result.SetNamedValue(L"ui_font_size", json::value(uiFontSize));
    result.SetNamedValue(L"system_theme", json::value(systemTheme));
    result.SetNamedValue(L"kit_version", json::value(powerToysVersion));
    result.SetNamedValue(L"powertoys_version", json::value(powerToysVersion));

    return result;
}

json::JsonObject load_general_settings()
{
    auto loaded_opt = load_general_settings_checked();
    if (!loaded_opt.has_value())
    {
        Logger::warn(L"load_general_settings: Skipping global state update due to transient read error on settings.json.");
        return json::JsonObject{};
    }
    auto loaded = std::move(loaded_opt).value();
    settings_theme = loaded.GetNamedString(L"theme", L"system");
    if (settings_theme != L"dark" && settings_theme != L"light")
    {
        settings_theme = L"system";
    }
    ui_font_family = parse_ui_font_family(loaded, L"system");
    ui_font_size = parse_ui_font_size(loaded, 14);
    show_tray_icon = loaded.GetNamedBoolean(L"show_tray_icon", true);
    show_theme_adaptive_tray_icon = loaded.GetNamedBoolean(L"show_theme_adaptive_tray_icon", false);
    run_as_elevated = loaded.GetNamedBoolean(L"run_elevated", false);
    show_new_updates_toast_notification = loaded.GetNamedBoolean(L"show_new_updates_toast_notification", false);
    download_updates_automatically = loaded.GetNamedBoolean(L"download_updates_automatically", false) && check_user_is_admin();
    show_whats_new_after_updates = loaded.GetNamedBoolean(L"show_whats_new_after_updates", false);
    enable_experimentation = loaded.GetNamedBoolean(L"enable_experimentation", false);
    enable_warnings_elevated_apps = loaded.GetNamedBoolean(L"enable_warnings_elevated_apps", true);
    enable_quick_access = loaded.GetNamedBoolean(L"enable_quick_access", false);
    dashboard_sort_order = parse_dashboard_sort_order(loaded, dashboard_sort_order);

    return loaded;
}

GeneralSettings get_general_settings()
{
    const bool is_user_admin = check_user_is_admin();
    GeneralSettings settings
    {
        .showSystemTrayIcon = show_tray_icon,
        .showThemeAdaptiveTrayIcon = show_theme_adaptive_tray_icon,
        .isElevated = is_process_elevated(),
        .isRunElevated = run_as_elevated,
        .isAdmin = is_user_admin,
        .enableWarningsElevatedApps = enable_warnings_elevated_apps,
        .enableQuickAccess = enable_quick_access,
        .showNewUpdatesToastNotification = show_new_updates_toast_notification,
        .downloadUpdatesAutomatically = download_updates_automatically && is_user_admin,
        .showWhatsNewAfterUpdates = show_whats_new_after_updates,
        .enableExperimentation = enable_experimentation,
    .dashboardSortOrder = dashboard_sort_order,
        .theme = settings_theme,
        .uiFontFamily = ui_font_family,
        .uiFontSize = ui_font_size,
        .systemTheme = WindowsColors::is_dark_mode() ? L"dark" : L"light",
        .powerToysVersion = get_product_version()
    };

    settings.isStartupEnabled = get_cached_auto_start_task_active();

    // Initialize module enabled map from durable settings.json so all modules, including
    // those which are missing or which failed to load, are represented.
    try
    {
        auto loaded_opt = load_general_settings_checked();
        if (!loaded_opt.has_value())
        {
            settings.isDataLoadedSuccessfully = false;
        }
        else
        {
            const json::JsonObject& loaded = *loaded_opt;
            settings.durableSettings = loaded;

            if (json::has(loaded, L"enabled", json::JsonValueType::Object))
            {
                auto enabled_obj = loaded.GetNamedObject(L"enabled");
                for (const auto& elem : enabled_obj)
                {
                    if (elem.Value().ValueType() == json::JsonValueType::Boolean)
                    {
                        settings.isModulesEnabledMap[std::wstring{ elem.Key() }] = elem.Value().GetBoolean();
                    }
                }
            }
        }
    }
    catch (...)
    {
        settings.isDataLoadedSuccessfully = false;
    }

    // Overlay the active runtime states from loaded modules.
    for (auto& [name, powertoy] : modules())
    {
        settings.isModulesEnabledMap[name] = powertoy->is_enabled();
    }

    return settings;
}

void apply_module_status_update(const json::JsonObject& module_config, bool save)
{
    Logger::info(L"apply_module_status_update: {}", std::wstring{ module_config.ToString() });

    // Expected format: {"ModuleName": true/false} - only one module per update
    auto iter = module_config.First();
    if (!iter.HasCurrent())
    {
        Logger::warn(L"apply_module_status_update: Empty module config");
        return;
    }

    const auto& element = iter.Current();
    const auto value = element.Value();
    if (value.ValueType() != json::JsonValueType::Boolean)
    {
        Logger::warn(L"apply_module_status_update: Invalid value type for module status");
        return;
    }

    const std::wstring name{ element.Key().c_str() };
    bool target_enabled = value.GetBoolean();

    auto module_it = modules().find(name);
    if (module_it == modules().end() && target_enabled)
    {
        auto filename = get_module_filename_for_key(name);
        if (!filename.empty())
        {
            try
            {
                Logger::info(L"apply_module_status_update: Lazy loading module {} from {}", name, filename);
                auto pt_module = load_kit_module(filename);
                auto res = modules().emplace(name, std::move(pt_module));
                module_it = res.first;
            }
            catch (const std::exception& ex)
            {
                Logger::error(L"apply_module_status_update: Failed to lazy load module {}: {}", name, winrt::to_hstring(ex.what()).c_str());
            }
            catch (...)
            {
                Logger::error(L"apply_module_status_update: Failed to lazy load module {}: unknown exception", name);
            }
        }
    }

    if (module_it != modules().end())
    {
        PowertoyModule& powertoy = module_it->second;
        const bool module_inst_enabled = powertoy->is_enabled();

        if (module_inst_enabled != target_enabled)
        {
            if (target_enabled)
            {
                Logger::info(L"apply_module_status_update: Enabling powertoy {}", name);
                powertoy->enable();
            }
            else
            {
                Logger::info(L"apply_module_status_update: Disabling powertoy {}", name);
                powertoy->disable();
            }
        }
        target_enabled = powertoy->is_enabled();
        refresh_module_hotkeys();
    }
    else
    {
        Logger::info(L"apply_module_status_update: Module {} not loaded in memory; updating configuration only", name);
    }

    if (save)
    {
        // Load existing settings and only update the specific module's enabled state.
        auto loaded_opt = load_general_settings_checked();
        if (!loaded_opt.has_value())
        {
            Logger::warn(L"apply_module_status_update: Skipping save due to transient read error on settings.json.");
            return;
        }

        // Use the successful read as the base for the update, or create a new settings
        // object if the file doesn't exist.
        json::JsonObject current_settings = std::move(loaded_opt).value();

        json::JsonObject enabled;
        if (json::has(current_settings, L"enabled", json::JsonValueType::Object))
        {
            enabled = current_settings.GetNamedObject(L"enabled");
        }

        const bool has_current_saved = json::has(enabled, name, json::JsonValueType::Boolean);
        const bool current_saved = has_current_saved && enabled.GetNamedBoolean(name);

        if (!has_current_saved || current_saved != target_enabled)
        {
            // Update only this module's enabled state.
            enabled.SetNamedValue(name, json::value(target_enabled));
            current_settings.SetNamedValue(L"enabled", enabled);

            PTSettingsHelper::save_general_settings(current_settings);

            GeneralSettings settings_for_trace = get_general_settings();
            Trace::SettingsChanged(settings_for_trace);
        }
    }
}

void apply_general_settings(const json::JsonObject& general_configs, bool save)
{
    if (general_configs.Size() == 0)
    {
        Logger::warn(L"apply_general_settings: Empty configuration provided; skipping application.");
        return;
    }

    std::wstring old_settings_json_string;
    if (save)
    {
        old_settings_json_string = get_general_settings().to_json().Stringify().c_str();
    }

    Logger::info(L"apply_general_settings: {}", std::wstring{ general_configs.ToString() });
    run_as_elevated = general_configs.GetNamedBoolean(L"run_elevated", run_as_elevated);

    enable_warnings_elevated_apps = general_configs.GetNamedBoolean(L"enable_warnings_elevated_apps", enable_warnings_elevated_apps);

    bool new_enable_quick_access = general_configs.GetNamedBoolean(L"enable_quick_access", enable_quick_access);
    Logger::info(L"apply_general_settings: enable_quick_access={}, new_enable_quick_access={}", enable_quick_access, new_enable_quick_access);

    if (enable_quick_access != new_enable_quick_access)
    {
        enable_quick_access = new_enable_quick_access;
        if (!enable_quick_access)
        {
            QuickAccessHost::request_stop();
        }
    }

    show_new_updates_toast_notification = general_configs.GetNamedBoolean(L"show_new_updates_toast_notification", show_new_updates_toast_notification);

    download_updates_automatically = general_configs.GetNamedBoolean(L"download_updates_automatically", download_updates_automatically);
        show_whats_new_after_updates = general_configs.GetNamedBoolean(L"show_whats_new_after_updates", show_whats_new_after_updates);

    enable_experimentation = general_configs.GetNamedBoolean(L"enable_experimentation", enable_experimentation);
    dashboard_sort_order = parse_dashboard_sort_order(general_configs, dashboard_sort_order);

    if (json::has(general_configs, L"startup", json::JsonValueType::Boolean))
    {
        if (general_configs.GetNamedBoolean(L"startup"))
        {
            // A standard process cannot create an elevated scheduled task.
            if (run_as_elevated && !is_process_elevated())
            {
                run_as_elevated = false;
            }
            create_auto_start_task_for_this_user(run_as_elevated);
        }
        else
        {
            delete_auto_start_task_for_this_user();
        }
        invalidate_auto_start_task_cache();
    }

    if (json::has(general_configs, L"enabled"))
    {
        for (const auto& enabled_element : general_configs.GetNamedObject(L"enabled"))
        {
            const auto value = enabled_element.Value();
            if (value.ValueType() != json::JsonValueType::Boolean)
            {
                continue;
            }
            const std::wstring name{ enabled_element.Key().c_str() };
            bool target_enabled = value.GetBoolean();
            auto module_it = modules().find(name);
            if (module_it == modules().end() && target_enabled)
            {
                auto filename = get_module_filename_for_key(name);
                if (!filename.empty())
                {
                    try
                    {
                        Logger::info(L"apply_general_settings: Lazy loading module {} from {}", name, filename);
                        auto pt_module = load_kit_module(filename);
                        auto res = modules().emplace(name, std::move(pt_module));
                        module_it = res.first;
                    }
                    catch (const std::exception& ex)
                    {
                        Logger::error(L"apply_general_settings: Failed to lazy load module {}: {}", name, winrt::to_hstring(ex.what()).c_str());
                    }
                    catch (...)
                    {
                        Logger::error(L"apply_general_settings: Failed to lazy load module {}: unknown exception", name);
                    }
                }
            }
            if (module_it == modules().end())
            {
                continue;
            }
            PowertoyModule& powertoy = module_it->second;
            const bool module_inst_enabled = powertoy->is_enabled();

            if (module_inst_enabled == target_enabled)
            {
                continue;
            }
            if (target_enabled)
            {
                Logger::info(L"apply_general_settings: Enabling powertoy {}", name);
                powertoy->enable();
            }
            else
            {
                Logger::info(L"apply_general_settings: Disabling powertoy {}", name);
                powertoy->disable();
            }
        }
    }

    refresh_module_hotkeys();

    if (json::has(general_configs, L"theme", json::JsonValueType::String))
    {
        settings_theme = general_configs.GetNamedString(L"theme");
    }

    ui_font_family = parse_ui_font_family(general_configs, ui_font_family);
    ui_font_size = parse_ui_font_size(general_configs, ui_font_size);

    if (json::has(general_configs, L"show_tray_icon", json::JsonValueType::Boolean))
    {
        show_tray_icon = general_configs.GetNamedBoolean(L"show_tray_icon");
        set_tray_icon_visible(show_tray_icon);
    }

    if (json::has(general_configs, L"show_theme_adaptive_tray_icon", json::JsonValueType::Boolean))
    {
        bool new_theme_adaptive = general_configs.GetNamedBoolean(L"show_theme_adaptive_tray_icon");
        Logger::info(L"apply_general_settings: show_theme_adaptive_tray_icon current={}, new={}",
                     show_theme_adaptive_tray_icon, new_theme_adaptive);
        if (show_theme_adaptive_tray_icon != new_theme_adaptive)
        {
            show_theme_adaptive_tray_icon = new_theme_adaptive;
            set_tray_icon_theme_adaptive(show_theme_adaptive_tray_icon);
        }
        else
        {
            Logger::info(L"apply_general_settings: show_theme_adaptive_tray_icon unchanged, skipping update");
        }
    }
    else
    {
        Logger::warn(L"apply_general_settings: show_theme_adaptive_tray_icon not found in config");
    }

    if (save)
    {
        GeneralSettings save_settings = get_general_settings();

        if (!save_settings.isDataLoadedSuccessfully)
        {
            Logger::warn(L"apply_general_settings: Skipping save due to transient read error on settings.json.");
            return;
        }

        // Ensure any unloaded module enabled states are preserved in the saved settings.
        if (json::has(general_configs, L"enabled", json::JsonValueType::Object))
        {
            for (const auto& enabled_element : general_configs.GetNamedObject(L"enabled"))
            {
                const auto value = enabled_element.Value();
                if (value.ValueType() != json::JsonValueType::Boolean)
                {
                    continue; // Skip malformed entries
                }

                const std::wstring name{ enabled_element.Key().c_str() };

                if (modules().find(name) == modules().end())
                {
                    const bool target_enabled = value.GetBoolean();
                    const auto saved_state = save_settings.isModulesEnabledMap.find(name);
                    if (saved_state == save_settings.isModulesEnabledMap.end() || saved_state->second != target_enabled)
                    {
                        Logger::info(L"apply_general_settings: Module {} not loaded; updating saved configuration to {}", name, target_enabled);
                        save_settings.isModulesEnabledMap[name] = target_enabled;
                    }
                }
            }
        }

        std::wstring new_settings_json_string = save_settings.to_json().Stringify().c_str();
        if (old_settings_json_string != new_settings_json_string)
        {
            PTSettingsHelper::save_general_settings(save_settings.to_json());
            Trace::SettingsChanged(save_settings);
        }
    }
}

void start_enabled_kit_modules(const json::JsonObject& general_settings)
{
    std::unordered_set<std::wstring> modules_to_disable;

    for (auto& [name, kit_module] : modules())
    {
        if (!kit_module->is_enabled_by_default())
            modules_to_disable.emplace(name);
    }

    try
    {
        if (general_settings.HasKey(L"enabled"))
        {
            json::JsonObject enabled = general_settings.GetNamedObject(L"enabled");
            for (const auto& disabled_element : enabled)
            {
                std::wstring disable_module_name{ static_cast<std::wstring_view>(disabled_element.Key()) };

                // Disable explicitly disabled modules
                if (!disabled_element.Value().GetBoolean())
                {
                    Logger::info(L"start_enabled_kit_modules: Module {} explicitly disabled", disable_module_name);
                    modules_to_disable.emplace(std::move(disable_module_name));
                }
                // If module was scheduled for disable, but it's enabled in the settings - override default value
                else if (auto it = modules_to_disable.find(disable_module_name); it != end(modules_to_disable))
                {
                    Logger::info(L"start_enabled_kit_modules: Overriding default enabled value for {} module", disable_module_name);
                    modules_to_disable.erase(it);
                }
            }
        }
    }
    catch (...)
    {
    }

    for (auto& [name, kit_module] : modules())
    {
        bool should_module_be_enabled = true;

        if (modules_to_disable.contains(name))
        {
            should_module_be_enabled = false;
        }

        if (should_module_be_enabled)
        {
            Logger::info(L"start_enabled_kit_modules: Enabling module {}", name);
            kit_module->enable();
        }
    }
}
