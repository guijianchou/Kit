#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$reportRoot = Join-Path $repoRoot ('TestResults\CrashLog\' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($reportRoot) | Out-Null
$dotnetRoot = Split-Path (Get-Command dotnet.exe).Source
$sdkVersion = (& dotnet --version).Trim()
$sdkRoot = Join-Path $dotnetRoot "sdk\$sdkVersion"
$referencePack = Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref') -Directory |
    Where-Object { $_.Name -match '^10\.0\.\d+$' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $referencePack) { throw '.NET 10 reference pack is required.' }
$dll = Join-Path $reportRoot 'CrashLogSmoke.dll'
$compilerArgs = [Collections.Generic.List[string]]::new()
foreach ($arg in @('/nologo', '/nostdlib+', '/target:exe', '/langversion:preview', '/nullable:disable', '/debug:portable')) { $compilerArgs.Add($arg) }
$compilerArgs.Add('/out:"' + $dll + '"')
$compilerArgs.Add('"' + (Join-Path $PSScriptRoot 'CrashLogSmoke.cs') + '"')
$compilerArgs.Add('"' + (Join-Path $repoRoot 'src\settings-ui\Settings.UI\Helpers\CrashLog.cs') + '"')
foreach ($file in Get-ChildItem (Join-Path $referencePack.FullName 'ref\net10.0') -Filter '*.dll' -File) {
    $compilerArgs.Add('/reference:"' + $file.FullName + '"')
}
$responseFile = Join-Path $reportRoot 'compile.rsp'
[IO.File]::WriteAllLines($responseFile, $compilerArgs)
& dotnet (Join-Path $sdkRoot 'Roslyn\bincore\csc.dll') ('@' + $responseFile)
if ($LASTEXITCODE -ne 0) { throw 'CrashLog harness compilation failed.' }
[IO.File]::WriteAllText((Join-Path $reportRoot 'CrashLogSmoke.runtimeconfig.json'), '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}')
& dotnet $dll (Join-Path $reportRoot 'Kit')
if ($LASTEXITCODE -ne 0) { throw 'CrashLog regression failed.' }
$summary = @(& (Join-Path $repoRoot 'tools\diagnostics\Get-KitDiagnostics.ps1') -KitRoot (Join-Path $reportRoot 'Kit')) -join "`n"
if ($summary -notmatch 'x1002 [a-f0-9]+\|System.FormatException') { throw 'Diagnostics did not retain exactly the latest concurrent FormatException count.' }
if ($summary.Contains('PRIVATE_')) { throw 'Diagnostics exposed fixture private data.' }
[IO.File]::WriteAllText((Join-Path $reportRoot 'summary.txt'), $summary)
Write-Output "PASS CrashLog production-source and diagnostics integration; isolated artifacts: $reportRoot"
