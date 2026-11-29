#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][int]$RunnerProcessId,
    [Parameter(Mandatory)][string]$ExpectedRunnerPath,
    [string]$ExpectedRunnerSha256,
    [string]$ReportRoot,
    [switch]$AllowThemeChanges,
    [switch]$PublicationOnly,
    [ValidateRange(2, 30)][int]$TimeoutSeconds = 12
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
if (-not $ReportRoot) { $ReportRoot = Join-Path $repoRoot 'TestResults\TrayThemeRuntime' }
$ReportRoot = [IO.Path]::GetFullPath($ReportRoot)
$ExpectedRunnerPath = [IO.Path]::GetFullPath($ExpectedRunnerPath)
$process = Get-Process -Id $RunnerProcessId -ErrorAction Stop
if (-not $process.Path.Equals($ExpectedRunnerPath, [StringComparison]::OrdinalIgnoreCase)) { throw 'The PID is not running the expected Runner.' }
$null = $process.Handle
$hash = (Get-FileHash -LiteralPath $ExpectedRunnerPath -Algorithm SHA256).Hash
if ($ExpectedRunnerSha256 -and $hash -ne $ExpectedRunnerSha256) { throw 'Runner SHA256 does not match the binary under test.' }
$settings = Get-Content -LiteralPath (Join-Path $env:LOCALAPPDATA 'Kit\settings.json') -Raw | ConvertFrom-Json
if (-not $settings.show_tray_icon -or -not $settings.show_theme_adaptive_tray_icon) { throw 'Enable the visible adaptive tray icon before this attached-process test.' }
$runtimeRoot = Split-Path -Parent $ExpectedRunnerPath
foreach ($name in @('PowerToysDark.ico', 'PowerToysWhite.ico')) {
    if (-not (Test-Path -LiteralPath (Join-Path $runtimeRoot ('svgs\' + $name)) -PathType Leaf)) { throw "Missing runtime tray resource: $name" }
}
if (-not ('KitTrayThemeRuntimeProbe' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class KitTrayThemeRuntimeProbe {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct IconId { public uint Size; public IntPtr Window; public uint Id; public Guid Guid; }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int GetSystemMetricsForDpi(int metric, uint dpi);
    [DllImport("shell32.dll")] private static extern int Shell_NotifyIconGetRect(ref IconId id, out Rect rect);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    public static Rect GetIconRect(IntPtr hwnd, uint owner) {
        GetWindowThreadProcessId(hwnd, out uint actual);
        if (hwnd == IntPtr.Zero || actual != owner) throw new InvalidOperationException("Runner tray window ownership changed.");
        var id = new IconId { Size = (uint)Marshal.SizeOf<IconId>(), Window = hwnd, Id = 1 };
        int result = Shell_NotifyIconGetRect(ref id, out Rect rect);
        if (result < 0) Marshal.ThrowExceptionForHR(result);
        if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) throw new InvalidOperationException("Explorer returned an empty tray rectangle.");
        return rect;
    }
    public static void BroadcastTheme() {
        IntPtr text = Marshal.StringToHGlobalUni("ImmersiveColorSet");
        try { SendMessageTimeout(new IntPtr(0xffff), 0x001a, IntPtr.Zero, text, 2, 500, out _); }
        finally { Marshal.FreeHGlobal(text); }
        SendMessageTimeout(new IntPtr(0xffff), 0x031a, IntPtr.Zero, IntPtr.Zero, 2, 500, out _);
    }
}
'@
}
$hwnd = [KitTrayThemeRuntimeProbe]::FindWindow('KitTrayIconWindow', 'KitTrayIconWindow')
$rect = $null
$rectFailure = $null
$rectDeadline = (Get-Date).AddSeconds($TimeoutSeconds)
do {
    try { $rect = [KitTrayThemeRuntimeProbe]::GetIconRect($hwnd, $RunnerProcessId) }
    catch { $rectFailure = $_.Exception.Message; Start-Sleep -Milliseconds 100 }
} while ($null -eq $rect -and (Get-Date) -lt $rectDeadline -and -not $process.HasExited)
if ($null -eq $rect -and -not $PublicationOnly) { throw "Explorer icon rectangle unavailable after readiness wait: $rectFailure. Open the tray overflow or use -PublicationOnly to explicitly limit validation to Shell publication." }
$key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Themes\Personalize', [bool]$AllowThemeChanges)
if (-not $key) { throw 'Windows Personalize registry key is missing.' }
$backup = @{}
foreach ($name in @('SystemUsesLightTheme', 'AppsUseLightTheme', 'ColorPrevalence')) {
    $exists = $key.GetValueNames() -contains $name
    $backup[$name] = [ordered]@{ Exists = $exists; Value = if ($exists) { $key.GetValue($name) } else { $null }; Kind = if ($exists) { $key.GetValueKind($name).ToString() } else { $null } }
}
[IO.Directory]::CreateDirectory($ReportRoot) | Out-Null
$metadata = [ordered]@{ ProcessId = $RunnerProcessId; ProcessStarted = $process.StartTime.ToString('o'); RunnerPath = $ExpectedRunnerPath; RunnerSha256 = $hash; IconRectangle = $rect; RectangleFailure = $rectFailure; PublicationOnly = [bool]$PublicationOnly; OriginalTheme = $backup; ThemeChangesAllowed = [bool]$AllowThemeChanges }
$metadata | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportRoot 'preflight.json') -Encoding utf8
if (-not $AllowThemeChanges) {
    $key.Dispose(); $process.Dispose()
    Write-Output 'PREFLIGHT ONLY: PID/path/hash, adaptive setting, resources and Explorer icon rectangle verified. No theme or process changes.'
    exit 0
}

Add-Type -AssemblyName System.Drawing
$logRoot = Join-Path $env:LOCALAPPDATA 'Kit\RunnerLogs'
$result = [ordered]@{ Success = $false; PublicationOnly = [bool]$PublicationOnly; PixelsVerified = $false; Cases = @(); RestoredTheme = $false; Failure = $null }
$themeMutated = $false
function Read-RunnerLines {
    foreach ($file in Get-ChildItem -LiteralPath $logRoot -File -Recurse -Filter '*.log') {
        foreach ($line in Get-Content -LiteralPath $file.FullName -Tail 2000) {
            if ($line.Contains("[p-$RunnerProcessId]")) { $line }
        }
    }
}
function Assert-Runner {
    if ($process.HasExited -or -not $process.Path.Equals($ExpectedRunnerPath, [StringComparison]::OrdinalIgnoreCase)) { throw 'Runner under test exited or changed.' }
    [uint32]$owner = 0
    $null = [KitTrayThemeRuntimeProbe]::GetWindowThreadProcessId($hwnd, [ref]$owner)
    if ($owner -ne $RunnerProcessId) { throw 'Tray window ownership changed during test.' }
}
function Read-IconPixels([string]$name, [bool]$light) {
    Assert-Runner
    $bounds = [KitTrayThemeRuntimeProbe]::GetIconRect($hwnd, $RunnerProcessId)
    $width = $bounds.Right - $bounds.Left
    $height = $bounds.Bottom - $bounds.Top
    if ($width -gt 120 -or $height -gt 120) { throw 'Unexpected Explorer icon rectangle; refusing to sample unrelated desktop content.' }
    $image = [Drawing.Bitmap]::new($width, $height)
    $graphics = [Drawing.Graphics]::FromImage($image)
    $dpi = [KitTrayThemeRuntimeProbe]::GetDpiForWindow($hwnd)
    $size = [KitTrayThemeRuntimeProbe]::GetSystemMetricsForDpi(49, $dpi)
    $iconFile = Join-Path $runtimeRoot ('svgs\' + $(if ($light) { 'PowerToysDark.ico' } else { 'PowerToysWhite.ico' }))
    $icon = [Drawing.Icon]::new($iconFile, $size, $size)
    $mask = $icon.ToBitmap()
    try {
        $graphics.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, $image.Size)
        $path = Join-Path $ReportRoot ($name + '.png')
        $image.Save($path, [Drawing.Imaging.ImageFormat]::Png)
        $best = [double]::NegativeInfinity
        $bestGlyph = 0.0
        $bestBackground = 0.0
        $centerX = [int][Math]::Floor(($width - $mask.Width) / 2)
        $centerY = [int][Math]::Floor(($height - $mask.Height) / 2)
        foreach ($offsetX in -2..2) { foreach ($offsetY in -2..2) {
            $glyphSum=0.0; $glyphCount=0; $backgroundSum=0.0; $backgroundCount=0
            for ($y=0; $y -lt $mask.Height; $y++) { for ($x=0; $x -lt $mask.Width; $x++) {
                $sx=$centerX+$offsetX+$x; $sy=$centerY+$offsetY+$y
                if ($sx -lt 0 -or $sy -lt 0 -or $sx -ge $width -or $sy -ge $height) { continue }
                $alpha=$mask.GetPixel($x,$y).A
                $pixel=$image.GetPixel($sx,$sy)
                $luminance=($pixel.R+$pixel.G+$pixel.B)/3.0
                if ($alpha -gt 200) { $glyphSum+=$luminance; $glyphCount++ }
                elseif ($alpha -lt 16) { $backgroundSum+=$luminance; $backgroundCount++ }
            } }
            if ($glyphCount -gt 8 -and $backgroundCount -gt 8) {
                $glyph=$glyphSum/$glyphCount; $background=$backgroundSum/$backgroundCount
                $contrast=if($light){$background-$glyph}else{$glyph-$background}
                if($contrast -gt $best){$best=$contrast;$bestGlyph=$glyph;$bestBackground=$background}
            }
        } }
        return [ordered]@{ Png=$path; Dpi=$dpi; GlyphLuminance=[Math]::Round($bestGlyph,2); BackgroundLuminance=[Math]::Round($bestBackground,2); ExpectedContrast=[Math]::Round($best,2); VisibleAndCorrectPolarity=$best -ge 40 }
    } finally { $mask.Dispose(); $icon.Dispose(); $graphics.Dispose(); $image.Dispose() }
}
try {
    $backup | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ReportRoot 'theme-backup.json') -Encoding utf8
    $initiallyLight = [int]$key.GetValue('SystemUsesLightTheme', 1) -ne 0
    foreach ($light in @(!$initiallyLight, $initiallyLight, !$initiallyLight, $initiallyLight)) {
        Assert-Runner
        $caseStart=Get-Date
        $prefix='['+$caseStart.ToString('yyyy-MM-dd HH:mm:ss.ffffff',[Globalization.CultureInfo]::InvariantCulture)+']'
        $name=if($light){'light'}else{'dark'}
        $ordinal=$result.Cases.Count+1
        $themeMutated=$true
        $key.SetValue('SystemUsesLightTheme', [int]$light, [Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('ColorPrevalence', 0, [Microsoft.Win32.RegistryValueKind]::DWord)
        [KitTrayThemeRuntimeProbe]::BroadcastTheme()
        $deadline=(Get-Date).AddSeconds($TimeoutSeconds)
        $matched=$null
        do {
            Assert-Runner
            $matched=Read-RunnerLines | Where-Object {
                $_.Length -ge $prefix.Length -and [string]::CompareOrdinal($_.Substring(0,$prefix.Length),$prefix) -ge 0 -and
                $_.Contains('tray_icon: Applied icon (theme_adaptive=true, system_theme='+$name+',') -and $_.Contains('modify_ok=true')
            } | Select-Object -Last 1
            if(-not $matched){Start-Sleep -Milliseconds 100}
        } while(-not $matched -and (Get-Date) -lt $deadline)
        if(-not $matched){throw "No successful $name publication was logged by the specified Runner after the system theme changed."}
        Start-Sleep -Milliseconds 600
        if([int]$key.GetValue('SystemUsesLightTheme') -ne [int]$light){throw 'Another theme manager overrode the fixture; capture is not attributable to this test.'}
        $pixels=if($PublicationOnly){$null}else{Read-IconPixels ('{0}-{1}' -f $ordinal,$name) $light}
        $case=[ordered]@{ Theme=$name; Started=$caseStart.ToString('o'); PublicationLog=$matched; Pixels=$pixels }
        $result.Cases+=,$case
        if(-not $PublicationOnly -and -not $pixels.VisibleAndCorrectPolarity){throw "Explorer $name icon did not show the expected contrasting glyph. Inspect $($pixels.Png); the icon must remain visible and unobscured."}
    }
    $result.Success=$true
    $result.PixelsVerified=-not $PublicationOnly
} catch {
    $result.Failure=$_.Exception.Message
} finally {
    if($themeMutated){
        try {
            foreach($name in $backup.Keys){
                $original=$backup[$name]
                if($original.Exists){$key.SetValue($name,$original.Value,[Microsoft.Win32.RegistryValueKind]([Enum]::Parse([Microsoft.Win32.RegistryValueKind], $original.Kind)))}
                else{$key.DeleteValue($name,$false)}
            }
            [KitTrayThemeRuntimeProbe]::BroadcastTheme()
            foreach($name in $backup.Keys){
                $original=$backup[$name]
                if(($key.GetValueNames() -contains $name) -ne $original.Exists){throw "Theme restore presence mismatch: $name"}
                if($original.Exists -and ($key.GetValue($name) -ne $original.Value -or $key.GetValueKind($name).ToString() -ne $original.Kind)){throw "Theme restore value/type mismatch: $name"}
            }
            $result.RestoredTheme=$true
        } catch {$result.Success=$false;$result.Failure=($result.Failure+' Restore failed: '+$_.Exception.Message).Trim()}
    }
    Read-RunnerLines | Set-Content -LiteralPath (Join-Path $ReportRoot 'runner.log') -Encoding utf8
    $result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportRoot 'result.json') -Encoding utf8
    $key.Dispose();$process.Dispose()
}
if(-not $result.Success){throw $result.Failure}
if($PublicationOnly){Write-Output 'PASS (publication only): specified Runner logged successful Shell updates across four system-theme transitions; original theme restored. Explorer pixels were not validated.'}
else{Write-Output 'PASS: the specified Runner published and Explorer displayed contrasting dark/light tray icons across four system-theme transitions; original theme registry values restored.'}
