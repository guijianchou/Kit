param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [ValidateSet('en-us', 'zh-CN')]
    [string]$Language = 'en-us',
    [string]$RuntimeRoot,
    [switch]$ShellOnly,
    [switch]$ReportOnly,
    [string]$LiveDocument,
    [switch]$NavigationPersistence,
    [switch]$LoadingOnly,
    [switch]$LayoutsOnly,
    [ValidateRange(1, 600)]
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AiHubDerivedStateFixture.ps1')
. (Join-Path $PSScriptRoot 'TestCrashLogFixture.ps1')
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
if (-not $RuntimeRoot) { $RuntimeRoot = Join-Path $repoRoot "x64\$Configuration\WinUI3Apps" }
$RuntimeRoot = [IO.Path]::GetFullPath($RuntimeRoot)
$reportRoot = Join-Path $repoRoot "TestResults\AiHubUx\$Configuration\$Language"
if ($NavigationPersistence) { $reportRoot = Join-Path $reportRoot 'NavigationPersistence' }
if ($LoadingOnly) { $reportRoot = Join-Path $reportRoot 'Loading' }
if ($LayoutsOnly) { $reportRoot = Join-Path $reportRoot 'Layouts' }
$testName = 'AiHubUxSmoke'
$temporaryFiles = @('.dll', '.exe', '.deps.json', '.runtimeconfig.json', '.pri') | ForEach-Object { Join-Path $RuntimeRoot ($testName + $_) }
if (@(Get-Process Kit,Kit.Settings,Kit.QuickAccess,Kit.AIHubWorker,Kit.WingetService,AiHubUxSmoke,WingetPageSmoke,winget -ErrorAction SilentlyContinue).Count) {
    throw 'Close Kit and its workers before running the isolated AI Hub UI smoke test.'
}
if ((Get-Item -LiteralPath $RuntimeRoot).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Refusing a redirected runtime directory.' }
foreach ($path in $temporaryFiles) {
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path)) -ne $RuntimeRoot) { throw "Temporary file outside runtime: $path" }
    if (Test-Path -LiteralPath $path) { throw "Temporary test file already exists: $path" }
}
if (-not (Test-Path -LiteralPath (Join-Path $RuntimeRoot 'Kit.AIHubLib.dll'))) { throw 'Build Settings and AIHubLib before running this smoke test.' }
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
foreach ($name in @('settings.json', 'settings-placement.json', 'settings-ui.json', 'language.json', 'log_settings.json',
    'Awake\settings.json', 'LightSwitch\settings.json',
    'AiHub\settings.json', 'AiHub\service-settings.json', 'AiHub\secrets.dat', 'AiHub\security.md',
    'AiHub\chains\security-audit\AGENTS.md', 'AiHub\chains\system-optimization\AGENTS.md', 'AiHub\chains\windows-stability-report\AGENTS.md', 'AiHub\chains\self-test\AGENTS.md',
    'AiHub\State\audit_history.json', 'AiHub\State\optimization_history.json')) {
    $path = Join-Path $env:LOCALAPPDATA "Kit\$name"
    $backups[$path] = if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllBytes($path) } else { $null }
}
[IO.Directory]::CreateDirectory($reportRoot) | Out-Null
$testTemp = Join-Path $reportRoot 'tmp'
[IO.Directory]::CreateDirectory($testTemp) | Out-Null
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
$previousOutput = $env:KIT_AI_HUB_UX_TEST_OUTPUT
$previousShellOnly = $env:KIT_SHELL_PALETTE_ONLY
$previousReportOnly = $env:KIT_STABILITY_REPORT_ONLY
$previousLiveDocument = $env:KIT_STABILITY_LIVE_DOCUMENT
$previousNavigationPhase = $env:KIT_NAVIGATION_PERSISTENCE_PHASE
$previousLoadingOnly = $env:KIT_AIHUB_LOADING_ONLY
$previousLayoutsOnly = $env:KIT_AIHUB_LAYOUTS_ONLY
$aiHubDerivedSnapshot = New-AiHubDerivedStateSnapshot (Join-Path $env:LOCALAPPDATA 'Kit\AiHub\State')
$crashLogSnapshot = New-TestCrashLogSnapshot (Join-Path $env:LOCALAPPDATA 'Kit') $reportRoot
$testProcess = $null
try {
    Clear-TestCrashLogFixture $crashLogSnapshot
    Clear-AiHubDerivedStateFixture $aiHubDerivedSnapshot
    $env:TEMP = $testTemp
    $env:TMP = $testTemp
    $env:KIT_SHELL_PALETTE_ONLY = if ($ShellOnly) { '1' } else { $null }
    $env:KIT_STABILITY_REPORT_ONLY = if ($ReportOnly) { '1' } else { $null }
    if ($LiveDocument -and (-not [IO.Path]::IsPathFullyQualified($LiveDocument) -or -not (Test-Path -LiteralPath $LiveDocument -PathType Leaf))) {
        throw 'LiveDocument must name an existing absolute Markdown report path.'
    }
    $env:KIT_STABILITY_LIVE_DOCUMENT = $LiveDocument
    $env:KIT_NAVIGATION_PERSISTENCE_PHASE = $null
    $env:KIT_AIHUB_LOADING_ONLY = if ($LoadingOnly) { '1' } else { $null }
    $env:KIT_AIHUB_LAYOUTS_ONLY = if ($LayoutsOnly) { '1' } else { $null }
    if ($NavigationPersistence) {
        [IO.File]::WriteAllText((Join-Path $env:LOCALAPPDATA 'Kit\settings-ui.json'), '{"navigation_pane_open":true}', [Text.UTF8Encoding]::new($false))
    }
    $generalPath = Join-Path $env:LOCALAPPDATA 'Kit\settings.json'
    $general = if ($backups[$generalPath]) { [Text.Encoding]::UTF8.GetString($backups[$generalPath]) | ConvertFrom-Json -AsHashtable } else { @{} }
    if ($general -isnot [Collections.IDictionary]) { throw 'General settings must be a JSON object.' }
    if ($general['enabled'] -isnot [Collections.IDictionary]) { $general['enabled'] = @{} }
    foreach ($module in @('Awake', 'LightSwitch', 'Localserver', 'UDPtest', 'NetMap', 'AIHub', 'Winget')) { $general['enabled'][$module] = $false }
    [IO.Directory]::CreateDirectory((Split-Path -Parent $generalPath)) | Out-Null
    [IO.File]::WriteAllText($generalPath, ($general | ConvertTo-Json -Depth 100), [Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText((Join-Path $env:LOCALAPPDATA 'Kit\language.json'), (@{ language = $Language } | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
    $aiServicePath = Join-Path $env:LOCALAPPDATA 'Kit\AiHub\service-settings.json'
    $aiService = if ($backups[$aiServicePath]) { [Text.Encoding]::UTF8.GetString($backups[$aiServicePath]) | ConvertFrom-Json -AsHashtable } else { @{ targets = @(@{ name = 'Main' }, @{ name = 'Fallback' }) } }
    if ($aiService -isnot [Collections.IDictionary]) { throw 'AI service settings must be a JSON object.' }
    $aiService['isEnabled'] = $false
    [IO.Directory]::CreateDirectory((Split-Path -Parent $aiServicePath)) | Out-Null
    [IO.File]::WriteAllText($aiServicePath, ($aiService | ConvertTo-Json -Depth 100), [Text.UTF8Encoding]::new($false))
    # Exercise policy loading and editing against identifiable synthetic content.
    # The original policy bytes are already backed up and restored in finally.
    foreach ($taskId in @('security-audit', 'system-optimization', 'windows-stability-report')) {
        $path = Join-Path $env:LOCALAPPDATA "Kit\AiHub\chains\$taskId\AGENTS.md"
        [IO.Directory]::CreateDirectory((Split-Path -Parent $path)) | Out-Null
        [IO.File]::WriteAllText($path, "# Synthetic $taskId policy`n`nUI regression fixture only. Do not run tasks or inspect workstation data.`n", [Text.UTF8Encoding]::new($false))
    }
    # Constructors may load local history. Use empty fixture histories so renders
    # cannot include the user's findings or file names, then restore exact bytes.
    foreach ($name in @('audit_history.json', 'optimization_history.json')) {
        $path = Join-Path $env:LOCALAPPDATA "Kit\AiHub\State\$name"
        [IO.Directory]::CreateDirectory((Split-Path -Parent $path)) | Out-Null
        [IO.File]::WriteAllText($path, '[]', [Text.UTF8Encoding]::new($false))
    }
    if ($LoadingOnly) {
        $history = for ($day = 0; $day -lt 12; $day++) {
            $timestamp = [DateTime]::UtcNow.AddDays(-$day)
            $findings = for ($index = 1; $index -le 120; $index++) {
                @{
                    key = "first-open-$index"; eventRef = ('item-{0:D6}' -f $index)
                    eventId = $index.ToString([Globalization.CultureInfo]::InvariantCulture)
                    title = "First-open synthetic finding $index"; severity = 'High'; observedEventLevel = 2
                    category = 'System'; logName = 'System'; occurrences = 1
                    description = ('Synthetic evidence only. ' * 360)
                    recommendation = 'Review the synthetic fixture; do not change files.'
                }
            }
            @{
                timestamp = $timestamp; scanStart = $timestamp.AddDays(-2); scanEnd = $timestamp
                eventsScanned = 120; healthScore = 0; analysisOutcome = 'ok'; findings = @($findings)
                aiReportSummary = 'First-open synthetic audit report.'
            }
        }
        $syntheticHistoryPath = Join-Path $env:LOCALAPPDATA 'Kit\AiHub\State\audit_history.json'
        [IO.File]::WriteAllText($syntheticHistoryPath, (ConvertTo-Json -InputObject @($history) -Depth 12 -Compress), [Text.UTF8Encoding]::new($false))
        Write-Host "Synthetic first-open history bytes: $((Get-Item -LiteralPath $syntheticHistoryPath).Length)"
    }
    $historyFixtureBytes = @{}
    foreach ($name in @('audit_history.json', 'optimization_history.json')) {
        $historyFixtureBytes[$name] = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $env:LOCALAPPDATA "Kit\AiHub\State\$name")))
    }
    $compilerArgs = [Collections.Generic.List[string]]::new()
    foreach ($arg in @('/nostdlib+', '/target:exe', '/langversion:preview')) { $compilerArgs.Add($arg) }
    $compilerArgs.Add('/out:"' + (Join-Path $RuntimeRoot "$testName.dll") + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'AiHubUxSmoke.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'AiHubPresentationChecks.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'AiHubLoadingChecks.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'WindowsStabilityUiChecks.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'WindowsStabilityEnvironmentChecks.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'ShellPaletteChecks.cs') + '"')
    $compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'NavigationPanePersistenceChecks.cs') + '"')
    foreach ($file in Get-ChildItem -LiteralPath $RuntimeRoot -Filter '*.dll' -File) {
        try { $null = [Reflection.AssemblyName]::GetAssemblyName($file.FullName) } catch { continue }
        $compilerArgs.Add('/reference:"' + $file.FullName + '"')
    }
    $responseFile = Join-Path $reportRoot 'aihub-ux-csc.rsp'
    [IO.File]::WriteAllLines($responseFile, $compilerArgs)
    & dotnet (Join-Path $sdkRoot 'Roslyn\bincore\csc.dll') ('@' + $responseFile)
    if ($LASTEXITCODE -ne 0) { throw 'AI Hub UI smoke compilation failed.' }
    [Reflection.Assembly]::LoadFrom((Join-Path $sdkRoot 'Microsoft.NET.HostModel.dll')) | Out-Null
    [Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost(
        (Join-Path $hostPack.FullName 'runtimes\win-x64\native\apphost.exe'),
        (Join-Path $RuntimeRoot "$testName.exe"), "$testName.dll", $true,
        (Join-Path $RuntimeRoot 'Kit.Settings.exe'), $false, $false, $null)
    & icacls.exe (Join-Path $RuntimeRoot "$testName.exe") /setintegritylevel M /L | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not set smoke app to medium integrity.' }
    foreach ($extension in @('.deps.json', '.runtimeconfig.json', '.pri')) {
        Copy-Item -LiteralPath (Join-Path $RuntimeRoot ('Kit.Settings' + $extension)) -Destination (Join-Path $RuntimeRoot ($testName + $extension))
    }
    $env:KIT_AI_HUB_UX_TEST_OUTPUT = $reportRoot
    $pipeSuffix = [guid]::NewGuid().ToString('N')
    $launchArguments = @("\\.\pipe\KitAiHubUxRunner-$pipeSuffix", "\\.\pipe\KitAiHubUxSettings-$pipeSuffix", "$PID", 'system', 'false', 'false', 'false')
    $startInfo = [Diagnostics.ProcessStartInfo]::new((Join-Path $RuntimeRoot "$testName.exe"))
    $startInfo.WorkingDirectory = $RuntimeRoot
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    foreach ($argument in $launchArguments) { $startInfo.ArgumentList.Add($argument) }
    $navigationPhases = if ($NavigationPersistence) { @('collapse', 'restore-collapsed', 'restore-expanded') } else { @('') }
    foreach ($navigationPhase in $navigationPhases) {
        if ($navigationPhase) { $startInfo.Environment['KIT_NAVIGATION_PERSISTENCE_PHASE'] = $navigationPhase }
        $testProcess = [Diagnostics.Process]::Start($startInfo)
        $harnessLog = Join-Path $reportRoot 'aihub-ux-smoke.log'
        if (-not $testProcess.WaitForExit($TimeoutSeconds * 1000)) {
            if (Test-Path -LiteralPath $harnessLog) { Get-Content -LiteralPath $harnessLog -Tail 10 }
            throw "AI Hub UI smoke timed out after $TimeoutSeconds seconds."
        }
        Get-Content -LiteralPath $harnessLog
        if ($testProcess.ExitCode -ne 0) { throw "AI Hub UI smoke failed: $($testProcess.ExitCode)" }
        if ((Get-Content -LiteralPath $harnessLog -Tail 1) -ne 'PASS') { throw 'AI Hub UI smoke exited before assertions completed.' }
        if ($navigationPhase) {
            Copy-Item -LiteralPath $harnessLog -Destination (Join-Path $reportRoot ("aihub-ux-$navigationPhase.log"))
            Get-Content -LiteralPath (Join-Path $reportRoot ("navigation-pane-$navigationPhase.log"))
        }
        $testProcess.Dispose()
        $testProcess = $null
    }
    if (@(Get-Process Kit.AIHubWorker,Kit.WingetService,winget -ErrorAction SilentlyContinue).Count) { throw 'A worker appeared during the isolated smoke test.' }
    foreach ($name in @('audit_history.json', 'optimization_history.json')) {
        $path = Join-Path $env:LOCALAPPDATA "Kit\AiHub\State\$name"
        if ([Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) -ne $historyFixtureBytes[$name]) { throw "Synthetic UI smoke changed execution history: $name" }
    }
} finally {
    $crashLogRestoreFailure = $null
    try {
        if ($testProcess -and -not $testProcess.HasExited) { $testProcess.Kill(); $testProcess.WaitForExit(5000) | Out-Null }
    } finally {
        try { Restore-TestCrashLogFixture $crashLogSnapshot }
        catch { $crashLogRestoreFailure = $_ }
    }
    $env:KIT_AI_HUB_UX_TEST_OUTPUT = $previousOutput
    $env:KIT_SHELL_PALETTE_ONLY = $previousShellOnly
    $env:KIT_STABILITY_REPORT_ONLY = $previousReportOnly
    $env:KIT_STABILITY_LIVE_DOCUMENT = $previousLiveDocument
    $env:KIT_NAVIGATION_PERSISTENCE_PHASE = $previousNavigationPhase
    $env:KIT_AIHUB_LOADING_ONLY = $previousLoadingOnly
    $env:KIT_AIHUB_LAYOUTS_ONLY = $previousLayoutsOnly
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
    $derivedRestoreFailure = $null
    try { Restore-AiHubDerivedStateFixture $aiHubDerivedSnapshot }
    catch { $derivedRestoreFailure = $_ }
    foreach ($path in $backups.Keys) {
        if ($null -ne $backups[$path]) { [IO.File]::WriteAllBytes($path, $backups[$path]) }
        elseif (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
    foreach ($path in $temporaryFiles) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path } }
    foreach ($path in $backups.Keys) {
        if ($null -eq $backups[$path]) {
            if (Test-Path -LiteralPath $path) { throw "Unexpected fixture file remained: $path" }
        } elseif ([Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) -ne [Convert]::ToBase64String($backups[$path])) {
            throw "Original configuration was not restored: $path"
        }
    }
    if ($derivedRestoreFailure) { throw $derivedRestoreFailure }
    if ($crashLogRestoreFailure) { throw $crashLogRestoreFailure }
}
