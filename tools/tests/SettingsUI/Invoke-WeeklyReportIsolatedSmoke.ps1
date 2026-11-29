param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$RuntimeRoot,
    [ValidateRange(1, 600)]
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
if (-not $RuntimeRoot) { $RuntimeRoot = Join-Path $repoRoot "x64\$Configuration\WinUI3Apps" }
$RuntimeRoot = [IO.Path]::GetFullPath($RuntimeRoot)
$output = Join-Path $repoRoot "TestResults\WeeklyReportIsolated\$Configuration"
$testName = 'WeeklyReportIsolatedSmoke'
$temporaryFiles = @('.dll', '.exe', '.deps.json', '.runtimeconfig.json', '.pri') | ForEach-Object { Join-Path $RuntimeRoot ($testName + $_) }
if (-not (Test-Path -LiteralPath (Join-Path $RuntimeRoot 'Kit.Settings.dll'))) { throw 'Build Settings before running the isolated report test.' }
foreach ($path in $temporaryFiles) {
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path)) -ne $RuntimeRoot) { throw "Temporary file outside runtime: $path" }
    if (Test-Path -LiteralPath $path) { throw "Temporary test file already exists: $path" }
}
$dotnetRoot = Split-Path (Get-Command dotnet.exe).Source
$sdk = & dotnet --list-sdks | ForEach-Object {
    if ($_ -match '^(10\.0\.\d+) \[(.+)\]$') { [pscustomobject]@{ Version = [version]$Matches[1]; Root = Join-Path $Matches[2] $Matches[1] } }
} | Sort-Object Version -Descending | Select-Object -First 1
$hostPack = Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Host.win-x64') -Directory |
    Where-Object { $_.Name -match '^10\.0\.\d+$' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $sdk -or -not $hostPack) { throw '.NET 10 SDK and x64 apphost pack are required.' }
[IO.Directory]::CreateDirectory($output) | Out-Null
$process = $null
try {
    $compilerArgs = [Collections.Generic.List[string]]::new()
    foreach ($argument in @('/nostdlib+', '/target:exe', '/langversion:preview')) { $compilerArgs.Add($argument) }
    $compilerArgs.Add('/out:"' + (Join-Path $RuntimeRoot "$testName.dll") + '"')
    foreach ($name in @('WeeklyReportIsolatedSmoke.cs', 'WindowsStabilityEnvironmentChecks.cs')) { $compilerArgs.Add('"' + (Join-Path $PSScriptRoot $name) + '"') }
    foreach ($file in Get-ChildItem -LiteralPath $RuntimeRoot -Filter '*.dll' -File) {
        try { $null = [Reflection.AssemblyName]::GetAssemblyName($file.FullName) } catch { continue }
        $compilerArgs.Add('/reference:"' + $file.FullName + '"')
    }
    $responseFile = Join-Path $output 'weekly-isolated-csc.rsp'
    [IO.File]::WriteAllLines($responseFile, $compilerArgs)
    & dotnet (Join-Path $sdk.Root 'Roslyn\bincore\csc.dll') ('@' + $responseFile)
    if ($LASTEXITCODE -ne 0) { throw 'Isolated weekly report harness compilation failed.' }
    [Reflection.Assembly]::LoadFrom((Join-Path $sdk.Root 'Microsoft.NET.HostModel.dll')) | Out-Null
    [Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost(
        (Join-Path $hostPack.FullName 'runtimes\win-x64\native\apphost.exe'),
        (Join-Path $RuntimeRoot "$testName.exe"), "$testName.dll", $true,
        (Join-Path $RuntimeRoot 'Kit.Settings.exe'), $false, $false, $null)
    & icacls.exe (Join-Path $RuntimeRoot "$testName.exe") /setintegritylevel M /L | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not set the isolated WinUI apphost to medium integrity.' }
    foreach ($extension in @('.deps.json', '.runtimeconfig.json', '.pri')) {
        Copy-Item -LiteralPath (Join-Path $RuntimeRoot ('Kit.Settings' + $extension)) -Destination (Join-Path $RuntimeRoot ($testName + $extension))
    }
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $RuntimeRoot "$testName.exe"))
    $start.WorkingDirectory = $RuntimeRoot
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $start.Environment['KIT_WEEKLY_ISOLATED_OUTPUT'] = $output
    # Only this child process uses the fixture temp directory. No settings,
    # language, theme, AppData, service or existing Kit process is touched.
    $temporaryDirectory = Join-Path $output 'tmp'
    [IO.Directory]::CreateDirectory($temporaryDirectory) | Out-Null
    $start.Environment['TEMP'] = $temporaryDirectory
    $start.Environment['TMP'] = $temporaryDirectory
    $process = [Diagnostics.Process]::Start($start)
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { throw "Isolated weekly report test timed out after $TimeoutSeconds seconds." }
    $log = Join-Path $output 'weekly-report-isolated.log'
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log }
    if ($process.ExitCode -ne 0) { throw "Isolated weekly report test failed: $($process.ExitCode)" }
    if (-not (Test-Path -LiteralPath $log) -or (Get-Content -LiteralPath $log -Tail 1) -ne 'PASS') { throw 'Harness exited before assertions completed.' }
} finally {
    if ($process) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit(5000) | Out-Null }
        $process.Dispose()
    }
    foreach ($path in $temporaryFiles) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path } }
}
