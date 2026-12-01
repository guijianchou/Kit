param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [ValidateSet('en-US', 'zh-CN')]
    [string]$Language = 'en-US',
    [ValidateRange(30, 600)]
    [int]$TimeoutSeconds = 120,
    [switch]$LayoutOnly,
    [switch]$LifecycleOnly,
    [string]$RuntimeRoot = '',
    [string]$WorkingDirectory = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$runtimeRoot = if ($RuntimeRoot) { (Resolve-Path -LiteralPath $RuntimeRoot).ProviderPath } else { Join-Path $repoRoot "x64\$Configuration\WinUI3Apps" }
$launchDirectory = if ($WorkingDirectory) { (Resolve-Path -LiteralPath $WorkingDirectory).ProviderPath } else { $runtimeRoot }
$reportRoot = Join-Path $repoRoot "TestResults\Dashboard\$Language"
if ($LifecycleOnly) { $reportRoot = Join-Path $reportRoot 'lifecycle' }
if ($LifecycleOnly -and $LayoutOnly) { throw 'Choose LifecycleOnly or LayoutOnly, not both.' }
$testName = 'DashboardPageSmoke'
$temporaryFiles = @('.dll', '.exe', '.deps.json', '.runtimeconfig.json', '.pri') | ForEach-Object { Join-Path $runtimeRoot ($testName + $_) }
if (@(Get-Process Kit,Kit.Settings,DashboardPageSmoke -ErrorAction SilentlyContinue).Count) {
    throw 'Close Kit before running the page smoke test.'
}
foreach ($path in $temporaryFiles) {
    if (Test-Path -LiteralPath $path) { throw "Temporary test file already exists: $path" }
}
if ((Get-Item -LiteralPath $runtimeRoot).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Refusing to use a redirected runtime directory.'
}
[IO.Directory]::CreateDirectory($reportRoot) | Out-Null
$dotnetRoot = Split-Path (Get-Command dotnet.exe).Source
# HostModel is loaded inside PowerShell (.NET 10), so a globally selected .NET 11
# SDK cannot supply its apphost writer even though its compiler runs separately.
$net10Sdk = & dotnet --list-sdks | ForEach-Object {
    if ($_ -match '^(10\.0\.\d+) \[(.+)\]$') {
        [pscustomobject]@{ Version = [version]$Matches[1]; Root = Join-Path $Matches[2] $Matches[1] }
    }
} | Sort-Object Version -Descending | Select-Object -First 1
if (-not $net10Sdk) { throw 'An installed .NET 10 SDK is required for the UI smoke apphost writer.' }
$sdkRoot = $net10Sdk.Root
Write-Host "UI smoke SDK: $($net10Sdk.Version); PowerShell runtime: $([Environment]::Version)"
$hostPack = Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Host.win-x64') -Directory |
    Where-Object { $_.Name -match '^10\.0\.\d+$' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $hostPack) { throw '.NET 10 x64 apphost pack is required.' }
$backups = @{}
foreach ($name in @('settings.json', 'settings-placement.json', 'log_settings.json', 'language.json', 'NetMap\settings.json', 'AiHub\settings.json', 'AiHub\service-settings.json', 'AiHub\secrets.dat', 'AiHub\security.md', 'AiHub\chains\security-audit\AGENTS.md', 'AiHub\chains\system-optimization\AGENTS.md', 'AiHub\chains\self-test\AGENTS.md')) {
    $path = Join-Path $env:LOCALAPPDATA "Kit\$name"
    $backups[$path] = if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllBytes($path) } else { $null }
}
$previousOutput = $env:KIT_DASHBOARD_TEST_OUTPUT
$previousLayoutMode = $env:KIT_DASHBOARD_LAYOUT_ONLY
$previousLifecycleMode = $env:KIT_DASHBOARD_LIFECYCLE_ONLY
$testProcess = $null
try {
    [IO.File]::WriteAllText((Join-Path $env:LOCALAPPDATA 'Kit\language.json'), ('{"language":"' + $Language + '"}'))
    $compilerArgs = [Collections.Generic.List[string]]::new()
    foreach ($arg in @('/nostdlib+', '/target:exe', '/langversion:preview')) { $compilerArgs.Add($arg) }
    $compilerArgs.Add('/out:"' + (Join-Path $runtimeRoot "$testName.dll") + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'DashboardPageSmoke.cs') + '"')
    foreach ($file in Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' -File) {
        # Both WinUI apps link typography helpers; this harness tests Settings.
        if ($file.Name -eq 'Kit.QuickAccess.dll') { continue }
        try { $null = [Reflection.AssemblyName]::GetAssemblyName($file.FullName) } catch { continue }
        $compilerArgs.Add('/reference:"' + $file.FullName + '"')
    }
    $responseFile = Join-Path $reportRoot 'dashboard-page-csc.rsp'
    [IO.File]::WriteAllLines($responseFile, $compilerArgs)
    & dotnet (Join-Path $sdkRoot 'Roslyn\bincore\csc.dll') ('@' + $responseFile)
    if ($LASTEXITCODE -ne 0) { throw 'Page smoke test compilation failed.' }
    [Reflection.Assembly]::LoadFrom((Join-Path $sdkRoot 'Microsoft.NET.HostModel.dll')) | Out-Null
    [Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost(
        (Join-Path $hostPack.FullName 'runtimes\win-x64\native\apphost.exe'),
        (Join-Path $runtimeRoot "$testName.exe"), "$testName.dll", $true,
        (Join-Path $runtimeRoot 'Kit.Settings.exe'), $false, $false, $null)
    # Match KitSetExecutableIntegrity for this manually generated apphost only.
    & icacls.exe (Join-Path $runtimeRoot "$testName.exe") /setintegritylevel M /L | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not set the temporary smoke executable to medium integrity.' }
    foreach ($extension in @('.deps.json', '.runtimeconfig.json', '.pri')) {
        Copy-Item -LiteralPath (Join-Path $runtimeRoot ('Kit.Settings' + $extension)) -Destination (Join-Path $runtimeRoot ($testName + $extension))
    }
    $env:KIT_DASHBOARD_TEST_OUTPUT = $reportRoot
    $env:KIT_DASHBOARD_LAYOUT_ONLY = if ($LayoutOnly) { '1' } else { '0' }
    $env:KIT_DASHBOARD_LIFECYCLE_ONLY = if ($LifecycleOnly) { '1' } else { '0' }
    # Release Settings requires the Runner launch contract; use private, unused pipes.
    $pipeSuffix = [guid]::NewGuid().ToString('N')
    $launchArguments = @("\\.\pipe\KitPageSmokeRunner-$pipeSuffix", "\\.\pipe\KitPageSmokeSettings-$pipeSuffix", "$PID", 'system', 'false', 'false', 'false')
    $startInfo = [Diagnostics.ProcessStartInfo]::new((Join-Path $runtimeRoot "$testName.exe"))
    $startInfo.WorkingDirectory = $launchDirectory
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    foreach ($argument in $launchArguments) { $startInfo.ArgumentList.Add($argument) }
    $testProcess = [Diagnostics.Process]::Start($startInfo)
    $testDeadline = [Diagnostics.Stopwatch]::StartNew()
    while (-not $testProcess.WaitForExit(1000)) {
        if ($testDeadline.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
            Write-Host "Page smoke test timed out after ${TimeoutSeconds}s; harness log tail:"
            $harnessLog = Join-Path $reportRoot 'page-smoke.log'
            if (Test-Path -LiteralPath $harnessLog) { Get-Content -LiteralPath $harnessLog -Tail 5 }
            throw 'Page smoke test timed out.'
        }
    }
    Write-Host ('Page smoke runtime: {0:F1}s (timeout {1}s)' -f $testDeadline.Elapsed.TotalSeconds, $TimeoutSeconds)
    $proxySettingsPath = Join-Path $env:LOCALAPPDATA 'Kit\NetMap\settings.json'
    $currentProxySettings = if (Test-Path -LiteralPath $proxySettingsPath) { [IO.File]::ReadAllBytes($proxySettingsPath) } else { $null }
    if ([Convert]::ToBase64String([byte[]]($backups[$proxySettingsPath] ?? @())) -ne [Convert]::ToBase64String([byte[]]($currentProxySettings ?? @()))) {
        throw 'Dashboard must not modify NetMap settings.'
    }
    Get-Content -LiteralPath (Join-Path $reportRoot 'page-smoke.log')
    if ($testProcess.ExitCode -ne 0) { throw "Page smoke test failed: $($testProcess.ExitCode)" }
    if ((Get-Content -LiteralPath (Join-Path $reportRoot 'page-smoke.log') -Tail 1) -ne 'PASS') {
        throw 'Page smoke test exited before completing its assertions.'
    }
} finally {
    if ($testProcess -and -not $testProcess.HasExited) { $testProcess.Kill(); $testProcess.WaitForExit(5000) | Out-Null }
    $env:KIT_DASHBOARD_TEST_OUTPUT = $previousOutput
    $env:KIT_DASHBOARD_LAYOUT_ONLY = $previousLayoutMode
    $env:KIT_DASHBOARD_LIFECYCLE_ONLY = $previousLifecycleMode
    foreach ($path in $backups.Keys) {
        if ($null -ne $backups[$path]) { [IO.File]::WriteAllBytes($path, $backups[$path]) }
        elseif (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
    foreach ($path in $temporaryFiles) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
}
