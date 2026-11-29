// Uses production tray methods with an inert shell and timer. Windows loads and
// renders the real ICOs; no registry write, running Kit instance or Explorer call.
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <algorithm>
#include <cstdlib>
#include <iostream>
#include <memory>
#include <optional>
#include <string>
#include <vector>

void Check(bool condition, const char* message)
{
    if (!condition)
    {
        std::cerr << message << std::endl;
        std::exit(1);
    }
}

enum class Theme { Dark, Light };
Theme test_system_theme = Theme::Dark;
struct ThemeHelpers
{
    static Theme GetSystemTheme() { return test_system_theme; }
};
struct Logger
{
    template<class... T> static void info(const wchar_t*, T&&...) {}
    template<class... T> static void warn(const wchar_t*, T&&...) {}
    template<class... T> static void error(const wchar_t*, T&&...) {}
    template<class... T> static void trace(const wchar_t*, T&&...) {}
};

HWND tray_icon_hwnd = reinterpret_cast<HWND>(1);
DWORD tray_ui_thread_id = 0;
constexpr UINT wm_taskbar_restart = WM_APP + 10;
bool dispatch_run_on_main_ui_thread(void (*)(PVOID), PVOID) { return false; }
NOTIFYICONDATAW tray_icon_data{};
bool tray_icon_created = false;
bool s_tray_icon_visible = true;
bool theme_adaptive_enabled = true;
bool update_available = false;
HICON owned_tray_icon = nullptr;
std::optional<Theme> applied_system_theme;
bool applied_theme_adaptive = false;
bool applied_update_available = false;
UINT applied_icon_dpi = 0;
constexpr UINT_PTR tray_refresh_timer_id = 2;
constexpr unsigned int tray_refresh_retry_limit = 3;
unsigned int tray_refresh_retries = 0;
bool tray_icon_update_pending = false;
UINT test_dpi = 96;
UINT get_tray_icon_dpi() { return test_dpi; }
std::wstring test_icon_root;
std::wstring get_module_folderpath() { return test_icon_root; }
HICON load_default_tray_icon(bool, int, int) { return LoadIconW(nullptr, IDI_APPLICATION); }
bool shell_modify_succeeds = true;
bool shell_add_succeeds = true;
int shell_add_successes_remaining = -1;
int shell_modifies = 0;
int shell_adds = 0;
int retry_timers_started = 0;
bool retry_timer_armed = false;
HICON shell_icon_copy = nullptr;
std::vector<HICON> destroyed;

BOOL FakeShellNotifyIcon(DWORD action, NOTIFYICONDATAW* data)
{
    bool result = true;
    if (action == NIM_MODIFY) { ++shell_modifies; result = shell_modify_succeeds; }
    if (action == NIM_ADD)
    {
        ++shell_adds;
        result = shell_add_succeeds && shell_add_successes_remaining != 0;
        if (result && shell_add_successes_remaining > 0) { --shell_add_successes_remaining; }
    }
    if (action == NIM_DELETE && shell_icon_copy)
    {
        DestroyIcon(shell_icon_copy);
        shell_icon_copy = nullptr;
    }
    if (result && (action == NIM_ADD || action == NIM_MODIFY))
    {
        if (shell_icon_copy) { DestroyIcon(shell_icon_copy); }
        shell_icon_copy = CopyIcon(data->hIcon);
        Check(shell_icon_copy != nullptr, "Shell payload must contain a live icon.");
    }
    return result;
}
BOOL FakeDestroyIcon(HICON icon)
{
    destroyed.push_back(icon);
    return DestroyIcon(icon);
}
UINT_PTR FakeSetTimer(HWND, UINT_PTR id, UINT, TIMERPROC)
{
    Check(id == tray_refresh_timer_id, "Unexpected timer in theme update.");
    ++retry_timers_started;
    retry_timer_armed = true;
    return id;
}
BOOL FakeKillTimer(HWND, UINT_PTR id)
{
    Check(id == tray_refresh_timer_id, "Unexpected timer cancellation.");
    retry_timer_armed = false;
    return TRUE;
}
void FakeSleep(DWORD) {}
#undef Shell_NotifyIcon
#define Shell_NotifyIcon FakeShellNotifyIcon
#define DestroyIcon FakeDestroyIcon
#define SetTimer FakeSetTimer
#define KillTimer FakeKillTimer
#define Sleep FakeSleep
#include "TrayThemeMethods.generated.h"
#undef DestroyIcon
#undef SetTimer
#undef KillTimer
#undef Sleep

void CheckContrast(HICON icon, int size, Theme background)
{
    BITMAPINFO info{};
    info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    info.bmiHeader.biWidth = size;
    info.bmiHeader.biHeight = -size;
    info.bmiHeader.biPlanes = 1;
    info.bmiHeader.biBitCount = 32;
    info.bmiHeader.biCompression = BI_RGB;
    DWORD* pixels = nullptr;
    HDC dc = CreateCompatibleDC(nullptr);
    HBITMAP bitmap = CreateDIBSection(dc, &info, DIB_RGB_COLORS, reinterpret_cast<void**>(&pixels), nullptr, 0);
    Check(dc && bitmap && pixels, "Could not create icon pixel fixture.");
    const int backdrop = background == Theme::Dark ? 32 : 255;
    std::fill_n(pixels, size * size, RGB(backdrop, backdrop, backdrop));
    auto previous = SelectObject(dc, bitmap);
    Check(DrawIconEx(dc, 0, 0, icon, size, size, 0, nullptr, DI_NORMAL), "ICO did not rasterize.");
    GdiFlush();
    int visible = 0;
    int monochrome = 0;
    int minimum = 255;
    int maximum = 0;
    for (int i = 0; i < size * size; ++i)
    {
        int r = GetRValue(pixels[i]), g = GetGValue(pixels[i]), b = GetBValue(pixels[i]);
        int luminance = (r + g + b) / 3;
        minimum = std::min(minimum, luminance);
        maximum = std::max(maximum, luminance);
        if (std::abs(luminance - backdrop) > 90) { ++visible; }
        // The ICO uses partial alpha around its glyph. Check contrasting neutral
        // pixels after real compositing, not an assumed fully opaque black/white.
        if (r == g && g == b && (background == Theme::Dark ? r > backdrop + 90 : r < backdrop - 90)) { ++monochrome; }
    }
    Check(visible > size * size / 12, "Selected icon is not visible against its taskbar theme.");
    if (monochrome <= size * size / 12)
    {
        std::cerr << "Contrast fixture: size=" << size << ", dark=" << (background == Theme::Dark)
                  << ", visible=" << visible << ", monochrome=" << monochrome << ", min=" << minimum << ", max=" << maximum << std::endl;
    }
    Check(monochrome > size * size / 12, "Selected icon uses the wrong light/dark glyph.");
    SelectObject(dc, previous);
    DeleteObject(bitmap);
    DeleteDC(dc);
}

void CheckCurrent(Theme theme)
{
    Check(applied_system_theme == theme && !tray_icon_update_pending, "Applied cache does not match a successful publication.");
    Check(owned_tray_icon == tray_icon_data.hIcon, "Current file-loaded icon must remain owned and live.");
    CheckContrast(tray_icon_data.hIcon, GetSystemMetricsForDpi(SM_CXSMICON, test_dpi), theme);
    CheckContrast(shell_icon_copy, GetSystemMetricsForDpi(SM_CXSMICON, test_dpi), theme);
}

int wmain(int argc, wchar_t** argv)
{
    Check(argc == 2, "Expected the runner asset directory.");
    test_icon_root = argv[1];
    tray_icon_data.hWnd = tray_icon_hwnd;
    for (int size : { 16, 20, 24, 32, 40, 48 })
    {
        for (Theme theme : { Theme::Dark, Theme::Light })
        {
            for (bool badge : { false, true })
            {
                HICON icon = load_theme_adaptive_icon(theme, badge, size, size);
                Check(icon != nullptr, "A tray theme ICO could not be loaded.");
                CheckContrast(icon, size, theme);
                DestroyIcon(icon);
            }
        }
    }
    HandleProductionInitialization();
    Check(tray_icon_created && shell_adds == 1, "Initialization must publish the icon exactly once.");
    CheckCurrent(Theme::Dark);
    auto previous = owned_tray_icon;
    test_system_theme = Theme::Light;
    HandleProductionMessage(WM_SETTINGCHANGE, 0, reinterpret_cast<LPARAM>(L"ImmersiveColorSet"));
    CheckCurrent(Theme::Light);
    Check(std::count(destroyed.begin(), destroyed.end(), previous) == 1, "Previous owned icon must be released exactly once after replacement.");
    int modifications = shell_modifies;
    HandleProductionMessage(WM_THEMECHANGED, 0, 0);
    Check(shell_modifies == modifications, "Duplicate successful theme notification should reuse the current icon.");
    test_system_theme = Theme::Dark;
    handle_theme_change_on_ui_thread(nullptr);
    CheckCurrent(Theme::Dark);

    shell_modify_succeeds = false;
    test_system_theme = Theme::Light;
    int additions = shell_adds;
    HandleProductionMessage(WM_THEMECHANGED, 0, 0);
    Check(shell_adds == additions + 1 && tray_icon_created, "Failed NIM_MODIFY must recover by re-adding the icon.");
    CheckCurrent(Theme::Light);

    shell_add_succeeds = false;
    test_system_theme = Theme::Dark;
    HandleProductionMessage(WM_SETTINGCHANGE, 0, reinterpret_cast<LPARAM>(L"ImmersiveColorSet"));
    Check(tray_icon_update_pending && !tray_icon_created && retry_timer_armed, "Failed publication must remain pending with a retry timer.");
    Check(applied_system_theme == Theme::Light, "Failed publication must not advance the applied theme cache.");
    shell_add_succeeds = true;
    HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    CheckCurrent(Theme::Dark);
    Check(!retry_timer_armed && tray_refresh_retries == 0, "Successful recovery must cancel/reset the retry timer.");

    shell_add_succeeds = false;
    test_system_theme = Theme::Light;
    HandleProductionMessage(WM_THEMECHANGED, 0, 0);
    for (unsigned int i = 0; i < tray_refresh_retry_limit; ++i)
    {
        Check(retry_timer_armed, "Missing bounded retry.");
        HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    }
    Check(!retry_timer_armed && tray_icon_update_pending, "Shell failure must stop scheduling after the retry budget without claiming success.");
    test_system_theme = Theme::Dark;
    HandleProductionMessage(WM_THEMECHANGED, 0, 0);
    Check(retry_timer_armed && tray_refresh_retries == 0, "A new theme notification must restore the bounded retry budget.");
    shell_add_succeeds = true;
    HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    CheckCurrent(Theme::Dark);

    shell_modify_succeeds = true;
    test_system_theme = Theme::Light;
    test_dpi = 144;
    HandleProductionMessage(WM_DPICHANGED, 0, 0);
    CheckCurrent(Theme::Light);

    // Execute the production startup tail with an unavailable notification area.
    // A failed initial add must retain the same timer recovery as a failed modify.
    set_tray_icon_visible(false);
    s_tray_icon_visible = true;
    shell_add_succeeds = false;
    additions = shell_adds;
    HandleProductionInitialization();
    Check(shell_adds == additions + 4 && tray_icon_update_pending && !tray_icon_created && retry_timer_armed,
          "Initial add failure must schedule recovery without immediately duplicating the publication attempts.");
    shell_add_succeeds = true;
    HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    CheckCurrent(Theme::Light);

    // Only one add can succeed: a duplicate outer add would delete the recovered
    // icon, fail all subsequent adds, and lose the pending flag and retry timer.
    for (UINT message : { static_cast<UINT>(WM_WINDOWPOSCHANGING), wm_taskbar_restart })
    {
        shell_modify_succeeds = false;
        shell_add_succeeds = false;
        test_system_theme = test_system_theme == Theme::Light ? Theme::Dark : Theme::Light;
        HandleProductionMessage(WM_THEMECHANGED, 0, 0);
        Check(tray_icon_update_pending && !tray_icon_created && retry_timer_armed, "Recovery fixture must start with a failed publication.");
        shell_add_succeeds = true;
        shell_add_successes_remaining = 1;
        additions = shell_adds;
        HandleProductionMessage(message, 0, 0);
        Check(shell_adds == additions + 1 && tray_icon_created && shell_icon_copy && !retry_timer_armed,
              "Explorer recovery must publish once without deleting the recovered icon.");
        CheckCurrent(test_system_theme);
        shell_add_successes_remaining = -1;
    }

    shell_modify_succeeds = true;
    additions = shell_adds;
    modifications = shell_modifies;
    HandleProductionMessage(wm_taskbar_restart, 0, 0);
    Check(shell_adds == additions + 1 && shell_modifies == modifications,
          "TaskbarCreated must invalidate the shell registration even when the theme payload is cached.");
    CheckCurrent(test_system_theme);
    shell_add_succeeds = false;
    HandleProductionMessage(wm_taskbar_restart, 0, 0);
    Check(tray_icon_update_pending && !tray_icon_created && retry_timer_armed,
          "A failed TaskbarCreated publication must remain recoverable.");
    for (unsigned int i = 0; i < tray_refresh_retry_limit; ++i)
    {
        Check(retry_timer_armed, "Missing TaskbarCreated retry.");
        HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    }
    Check(!retry_timer_armed && tray_icon_update_pending, "Explorer restart retries must use the bounded budget.");

    // Hiding a pending icon cancels recovery; even an already queued timer must
    // not republish it. Showing it again restores a fresh bounded retry budget.
    set_tray_icon_visible(false);
    Check(!tray_icon_created && !retry_timer_armed && !tray_icon_update_pending, "Hiding must cancel pending recovery.");
    additions = shell_adds;
    HandleProductionMessage(WM_TIMER, tray_refresh_timer_id, 0);
    HandleProductionMessage(WM_WINDOWPOSCHANGING, 0, 0);
    HandleProductionMessage(wm_taskbar_restart, 0, 0);
    Check(shell_adds == additions, "A hidden icon must stay hidden across queued recovery messages.");
    set_tray_icon_visible(true);
    Check(tray_icon_update_pending && !tray_icon_created && retry_timer_armed && tray_refresh_retries == 0,
          "Showing an icon must give an unavailable shell a fresh retry budget.");
    shell_add_succeeds = true;
    shell_add_successes_remaining = 1;
    additions = shell_adds;
    set_tray_icon_visible(true);
    Check(shell_adds == additions + 1 && tray_icon_created && shell_icon_copy && !retry_timer_armed,
          "Making a pending icon visible must not publish it twice.");
    CheckCurrent(test_system_theme);
    additions = shell_adds;
    set_tray_icon_visible(true);
    HandleProductionMessage(WM_WINDOWPOSCHANGING, 0, 0);
    Check(shell_adds == additions, "An existing visible icon must not be re-added for unchanged visibility or position.");
    shell_add_successes_remaining = -1;
    DestroyIcon(owned_tray_icon);
    DestroyIcon(shell_icon_copy);
    std::cout << "PASS: 24 real ICO theme/badge/size rasters; system-theme notifications; owned icon lifetime; failed modify/re-add; same-theme retry; bounded recovery; DPI refresh; startup, Explorer restart, window-position and visibility recovery without duplicate publication. No user theme or running process changed." << std::endl;
    return 0;
}
