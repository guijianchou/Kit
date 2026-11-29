#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$TraySourcePath,
    [string]$IconRoot,
    [string]$ReportRoot
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
if (-not $TraySourcePath) { $TraySourcePath = Join-Path $repoRoot 'src\runner\tray_icon.cpp' }
if (-not $IconRoot) { $IconRoot = Join-Path $repoRoot 'src\runner' }
if (-not $ReportRoot) { $ReportRoot = Join-Path $repoRoot 'TestResults\TrayTheme' }
$ReportRoot = [IO.Path]::GetFullPath($ReportRoot)
$source = [IO.File]::ReadAllText($TraySourcePath)
function Read-ProductionMethod([string]$signature) {
    $start = $source.LastIndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing tray method: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced tray method: $signature" }
    $source.Substring($start, $end - $start)
}
$methods = foreach ($signature in @(
    'bool add_tray_icon_with_retry()',
    'static HICON load_theme_adaptive_icon(',
    'static bool apply_tray_icon_on_ui_thread(bool force_reload)',
    'static void handle_theme_change_on_ui_thread(PVOID)',
    'void set_tray_icon_visible(bool shouldIconBeVisible)')) {
    Read-ProductionMethod $signature
}
$settingsStart = $source.IndexOf('    case WM_SETTINGCHANGE:', [StringComparison]::Ordinal)
$settingsEnd = $source.IndexOf('    case WM_CLOSE:', $settingsStart, [StringComparison]::Ordinal)
$timerStart = $source.IndexOf('    case WM_TIMER:', [StringComparison]::Ordinal)
$timerEnd = $source.IndexOf('        if (wparam == tray_click_timer_id)', $timerStart, [StringComparison]::Ordinal)
if ($settingsStart -lt 0 -or $settingsEnd -lt 0 -or $timerStart -lt 0 -or $timerEnd -lt 0) { throw 'Missing production theme/timer message cases.' }
$positionCase = Read-ProductionMethod '    case WM_WINDOWPOSCHANGING:'
$taskbarCase = (Read-ProductionMethod '        else if (message == wm_taskbar_restart)').Replace('else if', 'if')
$startup = Read-ProductionMethod 'void start_tray_icon(bool isProcessElevated, bool theme_adaptive)'
$initializationStart = $startup.IndexOf('        apply_tray_icon_on_ui_thread(true);', [StringComparison]::Ordinal)
$initializationEnd = $startup.LastIndexOf('    }', [StringComparison]::Ordinal)
if ($initializationStart -lt 0 -or $initializationEnd -le $initializationStart) { throw 'Missing production initial icon publication.' }
$messages = @"
void HandleProductionInitialization() {
$($startup.Substring($initializationStart, $initializationEnd - $initializationStart))
}
LRESULT HandleProductionMessage(UINT message, WPARAM wparam, LPARAM lparam) {
    HWND window = tray_icon_hwnd;
    switch (message) {
$($source.Substring($settingsStart, $settingsEnd - $settingsStart))
$($source.Substring($timerStart, $timerEnd - $timerStart))
        break;
$positionCase
    default:
$taskbarCase
    }
    return 1;
}
"@
# Exact production bodies run with only the shell publication, timer and theme
# inputs substituted. Icon loading/rasterization uses Windows itself. No Kit
# process, user settings, registry theme values or Explorer icon is touched.
[IO.Directory]::CreateDirectory($ReportRoot) | Out-Null
[IO.File]::WriteAllText((Join-Path $ReportRoot 'TrayThemeMethods.generated.h'), ($methods -join "`r`n") + "`r`n" + $messages)
Push-Location -LiteralPath $repoRoot
try {
    . ./tools/build/build-common.ps1
    if (-not (Ensure-VsDevEnvironment)) { throw 'Visual Studio environment is unavailable.' }
    if ($env:VSCMD_ARG_TGT_ARCH -notin @('x64', 'amd64')) {
        $devShell = Join-Path $env:VSINSTALLDIR 'Common7/Tools/Launch-VsDevShell.ps1'
        & $devShell -Arch amd64 -HostArch amd64 -SkipAutomaticLocation
        Normalize-ProcessPathEnvironment
    }
    if ($env:VSCMD_ARG_TGT_ARCH -notin @('x64', 'amd64')) { throw 'Tray theme smoke requires x64 target tools.' }
    & cl.exe /nologo /std:c++20 /EHsc /W4 /MT /DUNICODE /D_UNICODE "/I$ReportRoot" (Join-Path $PSScriptRoot 'TrayThemeSmoke.cpp') "/Fo$ReportRoot\TrayThemeSmoke.obj" "/Fe$ReportRoot\TrayThemeSmoke.exe" /link /MACHINE:X64 user32.lib gdi32.lib
    if ($LASTEXITCODE -ne 0) { throw 'Tray theme smoke compilation failed.' }
    & (Join-Path $ReportRoot 'TrayThemeSmoke.exe') ([IO.Path]::GetFullPath($IconRoot))
    if ($LASTEXITCODE -ne 0) { throw "Tray theme smoke failed: $LASTEXITCODE" }
}
finally { Pop-Location }
