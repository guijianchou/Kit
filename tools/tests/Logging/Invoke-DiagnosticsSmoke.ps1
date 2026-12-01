#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$fixtureRoot = Join-Path $repoRoot ('TestResults\Diagnostics\' + [guid]::NewGuid().ToString('N'))
$kitRoot = Join-Path $fixtureRoot 'Kit'
[IO.Directory]::CreateDirectory($kitRoot) | Out-Null
function Require([bool]$Condition, [string]$Message) { if (-not $Condition) { throw $Message } }
function Write-Fixture([string]$RelativePath, [string]$Content) {
    $path = Join-Path $kitRoot $RelativePath
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
    [IO.File]::WriteAllText($path, $Content, [Text.UTF8Encoding]::new($false))
    return $path
}
$settingsText = @'
[12:00:00] [Info] [t-1] App::Startup
    STARTUP_TIMING: App constructed at 15ms
    NAV_TIMING: AIHubPage loaded in 100ms (navigate 80ms), sequence=1, visit=1
    NAV_FRAME: HomePage -> AIHubPage, render callback at 120ms, sequence=1, visit=1, postRenderQueueMs=7
    NAV_TIMING: AIHubPage loaded in 20ms (navigate 12ms), sequence=3, visit=2
    NAV_FRAME: HomePage -> AIHubPage, render callback at 25ms, sequence=3, visit=2, postRenderQueueMs=2
    NAV_TIMING: DashboardPage loaded in 44ms (navigate 10ms)
    NAV_TIMING: DashboardPage loaded in 9ms (navigate 4ms)
    AIHUB_LOADING: stage=tab-created; tab=1; reason=selected; elapsedMs=40
    UDPTEST_LOADING: stage=snapshots-applied; rows=10; historyBars=80; elapsedMs=30
    QA_ICONS: cacheHits=5 decoded=1
[12:02:00] [Info] [t-1] App::Startup
    STARTUP_TIMING: App constructed at 10ms
    NAV_TIMING: AIHubPage loaded in 60ms (navigate 50ms), sequence=1, visit=1
    NAV_FRAME: HomePage -> AIHubPage, render callback at 70ms, sequence=1, visit=1
    NAV_TIMING: DashboardPage loaded in 30ms (navigate 10ms)
[12:02:01] [Warning] [t-1] Probe::Check
    synthetic warning
'@ + "`n"
$settingsPath = Write-Fixture 'Settings\Logs\3.8.2.0\Log_2026-12-01.log' ''
$runnerPath = Write-Fixture 'RunnerLogs\runner-log_2026-12-01.log' "[2026-12-01 12:00:00] [p-123] [t-4] [info] STARTUP_TIMING: Runner initialization since WinMain: 42ms`n"
$blockedPath = Write-Fixture 'Winget\Logs\winget-log_2026-12-01.log' "exclusive fixture`n"
$emptyPath = Write-Fixture 'NetMap\Logs\netmap-log_2026-12-01.log' ''
$udpPath = Write-Fixture 'UDPtest\Service\Logs\3.8.2.0\Log_2026-12-01.log' "[12:02:01] [Info] [t-1] UDP service active`n"
$lightPath = Write-Fixture 'LightSwitch\Service\Logs\v3.8.2\log_2026-12-01.log' "[2026-12-01 12:00:00] [p-999] [t-4] [info] LightSwitch active`n"
$wingetServicePath = Write-Fixture 'Winget\Service\Logs\3.8.2.0\Log_2026-12-01.log' (@'
[12:00:00] [Info] [t-4] WingetServiceRuntime::GetAvailability
    [Winget] operation=fixture; stage=availability; cache=hit; reason=warm; ageMs=12
[12:00:01] [Info] [t-4] WingetClient::Detect
    [Winget] kind=detect; stage=com-ready; elapsedMs=22
    NAV_TIMING: ServiceOnlyPage loaded in 999ms (navigate 999ms), visit=1
    NAV_FRAME: HomePage -> ServiceOnlyPage, render callback at 999ms, visit=1
'@ + "`n")
$ignored = @(
    (Write-Fixture 'AIHub\requests\request.log' "PRIVATE_REQUEST_MUST_NOT_COLLECT`n"),
    (Write-Fixture 'AIHub\Logs\request.log' "PRIVATE_REQUEST_MUST_NOT_COLLECT`n"),
    (Write-Fixture 'AIHub\Logs\requests\Log_2026-12-01.log' "PRIVATE_REQUEST_MUST_NOT_COLLECT`n"),
    (Write-Fixture 'custom.log' "PRIVATE_REQUEST_MUST_NOT_COLLECT`n")
)
$crash = @'
[Session 2026-12-01 12:00:00] Kit.Settings started, pid 123, session=abc123
[FirstChanceSnapshot 2026-12-01 12:01:00] session=abc123 snapshot=1 count=3 type=SyntheticException hresult=0x80070057
   at Kit.Settings.Business.Read
[FirstChanceSnapshot 2026-12-01 12:02:00] session=abc123 snapshot=2 count=7 type=SyntheticException hresult=0x80070057
   at Kit.Settings.Business.Read
[FirstChanceSnapshot 2026-12-01 12:03:00] session=abc123 snapshot=3 count=7 type=SyntheticException hresult=0x80070057
[SessionEnd 2026-12-01 12:04:00] pid 123
[Session 2026-12-01 11:00:00] old logger pid 90
[FirstChance 2026-12-01 11:00:01] OldException: HRESULT=0x80070002
   at Kit.Old.Read
[FirstChanceSummary 2026-12-01 11:00:02] x5 OldException|HRESULT=0x80070002|Kit.Old.Read
[FirstChanceSummary 2026-12-01 11:00:03] x5 OldException|HRESULT=0x80070002|Kit.Old.Read
'@ + "`n"
$crashPath = Write-Fixture 'crash.log' $crash
$writer = $null; $blocked = $null; $runner = $null
try {
    $writer = [IO.FileStream]::new($settingsPath, [IO.FileMode]::Open, [IO.FileAccess]::Write, ([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    $bytes = [Text.Encoding]::UTF8.GetBytes($settingsText)
    $writer.Write($bytes, 0, $bytes.Length)
    $writer.Flush()
    $runner = [IO.FileStream]::new($runnerPath, [IO.FileMode]::Open, [IO.FileAccess]::Write, ([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    $blocked = [IO.FileStream]::new($blockedPath, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    $zipPath = Join-Path $fixtureRoot 'fixture-diagnostics.zip'
    $output = @(& (Join-Path $repoRoot 'tools\diagnostics\Get-KitDiagnostics.ps1') -KitRoot $kitRoot -Zip -OutputPath $zipPath)
    $text = $output -join "`n"
    [IO.File]::WriteAllText((Join-Path $fixtureRoot 'report.txt'), $text)
    Require ($text -match 'AIHubPage first loaded \(logged-visit\): n=2, min=60ms avg=80[.,]0ms max=100ms') 'First navigation grouping crossed session boundaries or lost live data.'
    Require ($text -match 'AIHubPage revisit loaded \(logged-visit\): n=1, min=20ms') 'Revisit timing was not parsed.'
    Require ($text -match 'AIHubPage first render-callback \(logged-visit\): n=2, min=70ms avg=95[.,]0ms max=120ms') 'Rendering callbacks were not summarized.'
    Require ($text -match 'post-render-queue \(logged-visit\): n=1, min=7ms') 'Post-render queue latency is missing.'
    Require ($text -match 'DashboardPage first loaded \(inferred-order\): n=2') 'Legacy visits did not reset on startup.'
    Require ($text -match 'NOT display presentation or async data readiness') 'Rendering semantics are overstated.'
    foreach ($marker in @('AIHUB_LOADING:', 'UDPTEST_LOADING:', 'QA_ICONS:')) { Require ($text.Contains($marker)) "Loading marker missing: $marker" }
    Require ($text -match 'root0/Winget/Service/Logs/3.8.2.0/Log_2026-12-01.log \[Winget\] operation=fixture; stage=availability; cache=hit') 'Winget service cache stages were omitted.'
    Require ($text -match 'root0/Winget/Service/Logs/3.8.2.0/Log_2026-12-01.log \[Winget\] kind=detect; stage=com-ready; elapsedMs=22') 'Winget service COM readiness was omitted.'
    Require (-not $text.Contains('ServiceOnlyPage')) 'Navigation parsing included a module service log.'
    Require ($text -match 'Read failed: root0/Winget/Logs/winget-log_2026-12-01.log \(IOException\)') 'Exclusive log failure was not reported.'
    Require ($text -match 'Runner initialization since WinMain: 42ms') 'A failed file suppressed readable logs.'
    Require ($text -match '0 bytes  root0/NetMap/Logs/') 'A truly empty snapshot was omitted.'
    Require ($text -match 'x7 abc123\|SyntheticException: HRESULT=0x80070057') 'Cumulative snapshots were added together.'
    Require ($text -match 'x5 .*OldException: HRESULT=0x80070002') 'Legacy cumulative summaries were counted twice.'
    Require ($text -match 'at Kit.Settings.Business.Read') 'Business sample frame was not displayed.'
    Require (-not $text.Contains('PRIVATE_REQUEST_MUST_NOT_COLLECT')) 'Private request data was collected.'
    $archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $names = @($archive.Entries.FullName)
        Require ($names.Count -eq 8) "Unexpected archive entry count: $($names -join ', ')"
        Require ($names.Contains('root0/Winget/Service/Logs/3.8.2.0/Log_2026-12-01.log')) 'Winget service log was omitted from the archive.'
        Require ($names.Contains('root0/UDPtest/Service/Logs/3.8.2.0/Log_2026-12-01.log')) 'UDPtest service logs were omitted.'
        Require ($names.Contains('root0/LightSwitch/Service/Logs/v3.8.2/log_2026-12-01.log')) 'Native v-prefixed LightSwitch logs were omitted.'
        Require ($names.Contains('summary.txt')) 'Archive summary is missing.'
        Require (-not ($names -match 'request|winget-log|custom.log')) 'Archive collected a private or unreadable file.'
        $entry = $archive.GetEntry('root0/Settings/Logs/3.8.2.0/Log_2026-12-01.log')
        $reader = [IO.StreamReader]::new($entry.Open())
        try { Require ($reader.ReadToEnd() -ceq $settingsText) 'Archive differs from the active log snapshot.' } finally { $reader.Dispose() }
        $reader = [IO.StreamReader]::new($archive.GetEntry('summary.txt').Open())
        try { Require ($reader.ReadToEnd().Contains('Read failed:')) 'Archive lost the unreadable-file report.' } finally { $reader.Dispose() }
    } finally { $archive.Dispose() }
    Write-Output "PASS diagnostics: active shared logs, per-file failure, scoped collection, first/revisit and stage parsing, cumulative counters, exact snapshot zip. Fixture: $fixtureRoot"
} finally {
    if ($blocked) { $blocked.Dispose() }
    if ($runner) { $runner.Dispose() }
    if ($writer) { $writer.Dispose() }
}
