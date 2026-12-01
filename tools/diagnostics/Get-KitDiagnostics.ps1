#requires -Version 7.0
<#
.SYNOPSIS
Summarizes Kit startup, navigation, loading stages and exception observations.
.DESCRIPTION
Reads snapshots of product logs with sharing enabled, including while Kit is running.
Only known Kit log directories and filenames are scanned; AI request and conversation
files are not collected. A failed file is reported without discarding other results.
NAV_FRAME measures the Rendering callback, not display presentation or data readiness.
With -Zip, the same snapshots and summary are archived.
.PARAMETER Days
Only consider logs modified within this many days. Default: 7.
.PARAMETER KitRoot
Optional Kit data roots, for example an offline diagnostic fixture. Defaults to the
current user's Local and LocalLow Kit folders. Never modifies these roots.
.PARAMETER Zip
Also archive the successfully read snapshots and summary.
.PARAMETER OutputPath
Archive path. Defaults to a timestamped zip in the temporary directory.
#>
[CmdletBinding()]
param(
    [ValidateRange(1, 3650)] [int]$Days = 7,
    [string[]]$KitRoot = @((Join-Path $env:LOCALAPPDATA 'Kit'), (Join-Path $env:USERPROFILE 'AppData\LocalLow\Kit')),
    [switch]$Zip,
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
$report = [Collections.Generic.List[string]]::new()
$failures = [Collections.Generic.List[string]]::new()
$snapshots = [Collections.Generic.List[object]]::new()
function Out-Report([string]$Line = '') { $report.Add($Line); Write-Output $Line }

function Read-SharedLogSnapshot([IO.FileInfo]$File, [string]$RelativePath, [string]$ArchivePath) {
    $stream = $null
    $buffer = $null
    try {
        $stream = [IO.FileStream]::new($File.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read,
            ([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
        # Directory enumeration can report stale length/timestamps for an open writer.
        # Open first, refresh metadata, and use the handle's length, never FileInfo.Length.
        $File.Refresh()
        if ($File.LastWriteTime -lt $since) { return }
        $remaining = $stream.Length
        $buffer = [IO.MemoryStream]::new()
        $chunk = [byte[]]::new(65536)
        while ($remaining -gt 0) {
            $read = $stream.Read($chunk, 0, [int][Math]::Min($chunk.Length, $remaining))
            if ($read -eq 0) { break }
            $buffer.Write($chunk, 0, $read)
            $remaining -= $read
        }
        $bytes = $buffer.ToArray()
        $text = [Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF)
        # Keep an unfinished final line in the archive, but do not parse a partial count.
        $complete = if ($text.EndsWith("`n")) { $text } else {
            $lastNewline = $text.LastIndexOf("`n")
            if ($lastNewline -ge 0) { $text.Substring(0, $lastNewline + 1) } else { '' }
        }
        [pscustomobject]@{
            Path = $File.FullName; RelativePath = $RelativePath; ArchivePath = $ArchivePath
            Modified = $File.LastWriteTime; Bytes = $bytes; Text = $complete
            Lines = @($complete -split '\r?\n'); IsCrash = $RelativePath -match '^crash(?:\.1)?\.log$'
        }
    } catch {
        $failures.Add("Read failed: $ArchivePath ($($_.Exception.GetBaseException().GetType().Name))")
    } finally {
        if ($buffer) { $buffer.Dispose() }
        if ($stream) { $stream.Dispose() }
    }
}

# Never recursively search the data root: AI Hub can store provider request logs
# outside these product logger directories. Skip redirected directories and files.
$productDirectories = @('RunnerLogs', 'UpdateLogs', 'Settings\Logs', 'Awake\Logs',
    'AIHub\Logs', 'Localserver\Logs', 'UDPtest\Logs', 'UDPtest\Service\Logs', 'NetMap\Logs', 'NetMap\Service\Logs',
    'Winget\Logs', 'Winget\Service\Logs', 'LightSwitch\Logs',
    'LightSwitch\ModuleInterface\Logs', 'LightSwitch\Service\Logs')
$productName = '^(?:Log(?:_\d{4}-\d{2}-\d{2})?|(?:runner|action-runner|update|awake|localserver|ai-hub|udptest|netmap|winget)-log(?:_\d{4}-\d{2}-\d{2})?)\.log$'
$since = (Get-Date).AddDays(-$Days)
$roots = @($KitRoot | ForEach-Object { [IO.Path]::GetFullPath($_) } | Select-Object -Unique)
$rootIndex = 0
foreach ($root in $roots) {
    $rootLabel = 'root{0}' -f $rootIndex++
    if (-not [IO.Directory]::Exists($root)) { continue }
    try {
        if ((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            $failures.Add("Skipped redirected root: $rootLabel"); continue
        }
    } catch { $failures.Add("Scan failed: $rootLabel ($($_.Exception.GetBaseException().GetType().Name))"); continue }
    $files = [Collections.Generic.List[IO.FileInfo]]::new()
    foreach ($relativeDirectory in $productDirectories) {
        try {
            $directory = $root
            $safe = $true
            foreach ($part in ($relativeDirectory -split '\\')) {
                $directory = Join-Path $directory $part
                if (-not [IO.Directory]::Exists($directory)) { $safe = $false; break }
                if ((Get-Item -LiteralPath $directory -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                    $safe = $false; break
                }
            }
            if (-not $safe) { continue }
            $directories = @((Get-Item -LiteralPath $directory)) + @(Get-ChildItem -LiteralPath $directory -Directory -Force |
                Where-Object { $_.Name -match '^v?\d+(?:\.\d+){1,3}(?:[-+][\w.-]+)?$' -and -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) })
            foreach ($candidate in $directories) {
                foreach ($file in (Get-ChildItem -LiteralPath $candidate.FullName -File -Filter '*.log' -Force)) {
                    if ($file.Name -match $productName -and -not ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { $files.Add($file) }
                }
            }
        } catch { $failures.Add("Scan failed: $rootLabel/$relativeDirectory ($($_.Exception.GetBaseException().GetType().Name))") }
    }
    foreach ($name in @('crash.log', 'crash.1.log')) {
        try {
            $path = Join-Path $root $name
            if ([IO.File]::Exists($path)) {
                $file = Get-Item -LiteralPath $path -Force
                if (-not ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { $files.Add($file) }
            }
        } catch { $failures.Add("Scan failed: $rootLabel/$name ($($_.Exception.GetBaseException().GetType().Name))") }
    }
    foreach ($file in $files) {
        $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
        $snapshot = Read-SharedLogSnapshot $file $relative ($rootLabel + '/' + $relative.Replace('\', '/'))
        if ($null -ne $snapshot) { $snapshots.Add($snapshot) }
    }
}
$logFiles = @($snapshots | Where-Object { -not $_.IsCrash } | Sort-Object Modified, Path)
$crashFiles = @($snapshots | Where-Object IsCrash | Sort-Object Modified, Path)
Out-Report "Kit diagnostics  $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  (last $Days days)"
Out-Report ("Roots: " + ($roots -join '; '))
Out-Report "Product log snapshots: $($logFiles.Count); crash snapshots: $($crashFiles.Count)"
Out-Report 'Snapshot byte counts come from open file handles; an enumerated zero length is not evidence of an empty log.'
Out-Report 'An unfinished final line is preserved in the archive but excluded from parsing until its newline is written.'
foreach ($file in $snapshots) { Out-Report ("  {0} bytes  {1}" -f $file.Bytes.Length, $file.ArchivePath) }
Out-Report

$nativeTiming = [regex]'^\[(?<ts>[^\]]+)\] \[p-(?<pid>\d+)\] \[t-\d+\] \[\w+\] STARTUP_TIMING: (?<msg>.+)$'
$runnerSessions = @{}
foreach ($file in ($logFiles | Where-Object { $_.RelativePath -match '^RunnerLogs\\' })) {
    foreach ($line in $file.Lines) {
        $m = $nativeTiming.Match($line)
        if ($m.Success) {
            $key = "$($file.ArchivePath)|$($m.Groups['pid'].Value)"
            if (-not $runnerSessions.ContainsKey($key)) { $runnerSessions[$key] = [Collections.Generic.List[string]]::new() }
            $runnerSessions[$key].Add("$($m.Groups['ts'].Value)  $($m.Groups['msg'].Value)")
        }
    }
}
Out-Report '== Runner startup (latest session) =='
if ($runnerSessions.Count) {
    $latest = $runnerSessions.GetEnumerator() | Sort-Object { $_.Value[0] } | Select-Object -Last 1
    Out-Report ("  Source: " + ($latest.Key -split '\|')[0])
    $latest.Value | ForEach-Object { Out-Report "  $_" }
    $totals = @($runnerSessions.Values | ForEach-Object {
        $end = $_ | Where-Object { $_ -match 'Runner initialization since WinMain: (\d+)ms' } | Select-Object -Last 1
        if ($end -match 'WinMain: (\d+)ms') { [int]$Matches[1] }
    })
    if ($totals.Count) {
        $stats = $totals | Measure-Object -Minimum -Maximum -Average
        Out-Report ("  Runner init over {0} sessions: min {1}ms / avg {2:N0}ms / max {3}ms" -f $stats.Count, $stats.Minimum, $stats.Average, $stats.Maximum)
    }
} else { Out-Report '  (no STARTUP_TIMING markers found)' }
Out-Report

$settingsFiles = @($logFiles | Where-Object { $_.RelativePath -match '^Settings\\Logs\\' })
Out-Report '== Settings startup (latest session) =='
$latestSettings = $null
foreach ($file in ($settingsFiles | Sort-Object Modified -Descending)) {
    $marks = @($file.Lines | Where-Object { $_ -match 'STARTUP_TIMING: ' } | ForEach-Object { $_ -replace '^.*STARTUP_TIMING: ', '' })
    if ($marks.Count) {
        $start = -1
        for ($i = 0; $i -lt $marks.Count; $i++) { if ($marks[$i] -like 'App constructed*') { $start = $i } }
        $latestSettings = $marks[[Math]::Max(0, $start)..($marks.Count - 1)]
        Out-Report "  Source: $($file.ArchivePath)"
        $latestSettings | ForEach-Object { Out-Report "  $_" }
        break
    }
}
if (-not $latestSettings) { Out-Report '  (no STARTUP_TIMING markers found)' }
Out-Report

# Each Settings startup resets visit counts. Explicit visit numbers also handle
# delayed background NAV_FRAME events. Legacy logs are classified by observed order.
$navigation = [Collections.Generic.List[object]]::new()
foreach ($file in $settingsFiles) {
    $session = 0
    $visits = @{}
    foreach ($line in $file.Lines) {
        if ($line -match 'STARTUP_TIMING: App constructed') { $session++; $visits = @{} }
        $metric = $null
        if ($line -match 'NAV_TIMING: (?<page>\w+) loaded in (?<ms>\d+)ms \(navigate (?<navigate>\d+)ms\)') {
            $page = $Matches.page; $ms = [long]$Matches.ms; $navigateMs = [long]$Matches.navigate; $metric = 'loaded'
        } elseif ($line -match 'NAV_FRAME: \w+ -> (?<page>\w+), render callback at (?<ms>\d+)ms') {
            $page = $Matches.page; $ms = [long]$Matches.ms; $metric = 'render-callback'
        }
        if ($metric) {
            $counterKey = "$page|$metric"
            $visits[$counterKey] = 1 + [int]$visits[$counterKey]
            $explicitVisit = $line -match '\bvisit=(\d+)'
            $visit = if ($explicitVisit) { [int]$Matches[1] } else { $visits[$counterKey] }
            $kind = if ($visit -eq 1) { 'first' } else { 'revisit' }
            $sample = if ($explicitVisit) { 'logged-visit' } else { 'inferred-order' }
            $navigation.Add([pscustomobject]@{ Page = $page; Kind = $kind; Metric = $metric; Ms = $ms; Sample = $sample })
            if ($metric -eq 'loaded') {
                $navigation.Add([pscustomobject]@{ Page = $page; Kind = $kind; Metric = 'navigate'; Ms = $navigateMs; Sample = $sample })
            }
            if ($line -match '\bpostRenderQueueMs=(\d+)') {
                $navigation.Add([pscustomobject]@{ Page = $page; Kind = $kind; Metric = 'post-render-queue'; Ms = [long]$Matches[1]; Sample = $sample })
            }
        }
    }
}
Out-Report '== Navigation by page and visit (all captured Settings sessions) =='
Out-Report '  loaded = Loaded event; render-callback = start of Rendering, NOT display presentation or async data readiness.'
Out-Report '  first/revisit uses logged visit numbers; inferred-order denotes observed order per session in legacy logs.'
foreach ($group in ($navigation | Group-Object Page, Kind, Metric, Sample | Sort-Object Name)) {
    $stats = $group.Group | Measure-Object Ms -Minimum -Maximum -Average
    $example = $group.Group[0]
    Out-Report ("  {0} {1} {2} ({3}): n={4}, min={5}ms avg={6:N1}ms max={7}ms" -f $example.Page, $example.Kind, $example.Metric, $example.Sample, $stats.Count, $stats.Minimum, $stats.Average, $stats.Maximum)
}
if (-not $navigation.Count) { Out-Report '  (no NAV_TIMING / NAV_FRAME markers found)' }
Out-Report

# Loading work can run in a module service, so scan every product log here.
# Keep navigation parsing above restricted to Settings, where visit/session numbers
# have meaning. A service's individual log path and operation ID identify its stages.
$stageLines = [Collections.Generic.List[string]]::new()
foreach ($file in $logFiles) {
    $settingsSession = 0
    $isSettings = $file.RelativePath -match '^Settings\\Logs\\'
    foreach ($line in $file.Lines) {
        if ($isSettings -and $line -match 'STARTUP_TIMING: App constructed') { $settingsSession++ }
        $source = if ($isSettings) { "$($file.ArchivePath) session=$settingsSession" } else { $file.ArchivePath }
        if ($line -match '\b(?<stage>(?!STARTUP_|NAV_)[A-Z][A-Z0-9_]*_(?:STAGE|TIMING|FRAME|LOADING|ICONS)):\s*(?<detail>.+)') {
            $stageLines.Add("$source $($Matches.stage): $($Matches.detail)")
        } elseif ($line -match '\[Winget\].*\b(?:stage|elapsedMs)=') {
            $stageLines.Add("$source $($line.Trim())")
        }
    }
}
Out-Report '== Loading stages (up to 80 observations in file order; completion semantics belong to each stage) =='
if ($stageLines.Count) { $stageLines | Select-Object -Last 80 | ForEach-Object { Out-Report "  $_" } } else { Out-Report '  (no loading stage markers found)' }
Out-Report

Out-Report '== Errors / warnings per log file =='
$errorMessages = @{}
$fallbacks = [Collections.Generic.List[string]]::new()
foreach ($file in $logFiles) {
    $errors = 0; $warnings = 0
    for ($i = 0; $i -lt $file.Lines.Count; $i++) {
        $line = $file.Lines[$i]
        $isError = $line -match '\] \[(error|err|critical)\] ' -or $line -match '^\[[^\]]+\] \[Error\]'
        $isWarning = $line -match '\] \[(warning|warn)\] ' -or $line -match '^\[[^\]]+\] \[Warning\]'
        if ($line -match 'LOGGER_FALLBACK') { $fallbacks.Add("$($file.ArchivePath): $line") }
        if ($isError) { $errors++ } elseif ($isWarning) { $warnings++ }
        if ($isError) {
            $message = if ($line -match '^\[[^\]]+\] \[Error\]' -and $i + 1 -lt $file.Lines.Count) { $file.Lines[$i + 1].Trim() } else { $line -replace '^(\[[^\]]*\] )+', '' }
            $normalized = $message -replace '\d+', '#'
            if ($normalized.Length -gt 160) { $normalized = $normalized.Substring(0, 160) }
            $errorMessages[$normalized] = 1 + [int]$errorMessages[$normalized]
        }
    }
    if ($errors -or $warnings) { Out-Report ("  {0} errors {1} warnings  {2}" -f $errors, $warnings, $file.ArchivePath) }
}
Out-Report '== Most frequent error messages =='
$errorMessages.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 15 | ForEach-Object { Out-Report ("  x{0,-5} {1}" -f $_.Value, $_.Key) }
if (-not $errorMessages.Count) { Out-Report '  (none)' }
Out-Report '== Logger fallbacks =='
if ($fallbacks.Count) { $fallbacks | Select-Object -Last 10 | ForEach-Object { Out-Report "  $_" } } else { Out-Report '  (none)' }
Out-Report

Out-Report '== crash.log =='
$firstChance = @{}
$firstChanceFrames = @{}
$firstChanceLimits = @{}
$sessions = 0; $unhandled = 0
foreach ($file in $crashFiles) {
    Out-Report "  Source: $($file.ArchivePath)"
    $legacySession = "$($file.ArchivePath)#0"
    $pendingKey = $null
    foreach ($line in $file.Lines) {
        if ($line -match '^\[Session (?<id>[^\]]+)\] (?<process>.+)$') {
            $sessions++; $legacySession = "$($Matches.id)|$($Matches.process)"; $pendingKey = $null
        } elseif ($line -match '^\[Unhandled ') { $unhandled++; Out-Report "  $line"; $pendingKey = $null }
        elseif ($line -match '^\[FirstChanceSnapshot [^\]]+\] session=(?<session>[a-f0-9]+) snapshot=\d+ count=(?<count>\d+) type=(?<type>\S+) hresult=(?<hr>0x[0-9A-Fa-f]+)$') {
            $pendingKey = "$($Matches.session)|$($Matches.type): HRESULT=$($Matches.hr)"
            $firstChance[$pendingKey] = [Math]::Max([long]$firstChance[$pendingKey], [long]$Matches.count)
        } elseif ($line -match '^\[FirstChanceLimit [^\]]+\] session=(?<session>[a-f0-9]+) snapshot=\d+ count=(?<count>\d+)$') {
            $firstChanceLimits[$Matches.session] = [Math]::Max([long]$firstChanceLimits[$Matches.session], [long]$Matches.count)
            $pendingKey = $null
        } elseif ($line -match '^\[FirstChance [^\]]+\] (?<sig>.+)$') {
            $pendingKey = "$legacySession|$($Matches.sig)"
            $firstChance[$pendingKey] = 1 + [long]$firstChance[$pendingKey]
        } elseif ($line -match '^\[FirstChanceSummary [^\]]+\] x(?<count>\d+) (?<type>[^|]+)\|(?<signature>[^|]*)\|') {
            $pendingKey = "$legacySession|$($Matches.type): $($Matches.signature)"
            $firstChance[$pendingKey] = [Math]::Max([long]$firstChance[$pendingKey], [long]$Matches.count)
        } elseif ($line -match '^\s+at (?<frame>.+)$' -and $pendingKey) {
            if (-not $firstChanceFrames.ContainsKey($pendingKey)) { $firstChanceFrames[$pendingKey] = [Collections.Generic.List[string]]::new() }
            if ($firstChanceFrames[$pendingKey].Count -lt 3 -and -not $firstChanceFrames[$pendingKey].Contains($Matches.frame)) { $firstChanceFrames[$pendingKey].Add($Matches.frame) }
        } elseif ($line -match '^\[') { $pendingKey = $null }
    }
}
Out-Report "  Sessions: $sessions   Unhandled: $unhandled"
Out-Report '  First-chance observations by session (handled observations, not proof of a crash; cumulative snapshots are not added together):'
$firstChance.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 10 | ForEach-Object {
    Out-Report ("    x{0} {1}" -f $_.Value, $_.Key)
    foreach ($frame in $firstChanceFrames[$_.Key]) { Out-Report "      at $frame" }
}
if (-not $firstChance.Count) { Out-Report '    (none)' }
foreach ($limit in $firstChanceLimits.GetEnumerator()) { Out-Report "    Unsampled signature-limit observations: session=$($limit.Key) count=$($limit.Value)" }
Out-Report
Out-Report '== Read / scan failures (other files remain usable) =='
if ($failures.Count) { $failures | ForEach-Object { Out-Report "  $_" } } else { Out-Report '  (none)' }

if ($Zip) {
    if (-not $OutputPath) { $OutputPath = Join-Path ([IO.Path]::GetTempPath()) ("Kit-diagnostics-{0}.zip" -f (Get-Date -Format 'yyyyMMdd-HHmmss')) }
    $OutputPath = [IO.Path]::GetFullPath($OutputPath)
    foreach ($root in $roots) {
        if ($OutputPath.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or
            $OutputPath.StartsWith($root.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'OutputPath must be outside the scanned Kit data roots.'
        }
    }
    $archiveStream = [IO.FileStream]::new([IO.Path]::GetFullPath($OutputPath), [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
    $archive = $null
    try {
        $archive = [IO.Compression.ZipArchive]::new($archiveStream, [IO.Compression.ZipArchiveMode]::Create, $false)
        # Archive the exact captured bytes. Never reopen an active log with Copy-Item.
        foreach ($file in $snapshots) {
            $entryStream = $null
            try {
                $entryStream = $archive.CreateEntry($file.ArchivePath).Open()
                $entryStream.Write($file.Bytes, 0, $file.Bytes.Length)
            } catch { Out-Report "Archive entry failed: $($file.ArchivePath) ($($_.Exception.GetBaseException().GetType().Name))" }
            finally { if ($entryStream) { $entryStream.Dispose() } }
        }
        $summaryStream = $archive.CreateEntry('summary.txt').Open()
        try {
            $summaryBytes = [Text.Encoding]::UTF8.GetBytes(($report -join "`n") + "`n")
            $summaryStream.Write($summaryBytes, 0, $summaryBytes.Length)
        } finally { $summaryStream.Dispose() }
    } finally {
        if ($archive) { $archive.Dispose() }
        $archiveStream.Dispose()
    }
    Write-Output "Diagnostics archive: $([IO.Path]::GetFullPath($OutputPath))"
}
