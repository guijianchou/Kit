[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$output = Join-Path $repoRoot 'TestResults\SettingsEntryPolicy'
[IO.Directory]::CreateDirectory($output) | Out-Null
$vsRoot = 'C:\Program Files\Microsoft Visual Studio\18\Enterprise'
$toolset = Get-ChildItem (Join-Path $vsRoot 'VC\Tools\MSVC') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$sdkRoot = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$sdk = Get-ChildItem (Join-Path $sdkRoot 'Include') -Directory | Sort-Object Name -Descending | Select-Object -First 1
if (-not $toolset -or -not $sdk) { throw 'The local x64 MSVC toolset and Windows SDK are required.' }
$compilerDirectory = Join-Path $toolset.FullName 'bin\Hostx64\x64'
$executable = Join-Path $output 'SettingsEntryPolicySmoke.exe'
$arguments = @('/nologo', '/std:c++20', '/EHsc', '/W4', '/MTd', '/Od', '/Zi', '/DUNICODE', '/D_UNICODE',
    "/I$(Join-Path $toolset.FullName 'include')", "/I$(Join-Path $sdk.FullName 'ucrt')", "/I$(Join-Path $sdk.FullName 'shared')", "/I$(Join-Path $sdk.FullName 'um')", "/I$(Join-Path $sdk.FullName 'cppwinrt')",
    "/I$(Join-Path $repoRoot 'src')", (Join-Path $PSScriptRoot 'SettingsEntryPolicySmoke.cpp'),
    "/Fe$executable", "/Fo$(Join-Path $output 'SettingsEntryPolicySmoke.obj')", "/Fd$(Join-Path $output 'SettingsEntryPolicySmoke.compiler.pdb')",
    '/link', '/SUBSYSTEM:CONSOLE', "/LIBPATH:$(Join-Path $toolset.FullName 'lib\x64')",
    "/LIBPATH:$(Join-Path $sdkRoot ('Lib\' + $sdk.Name + '\ucrt\x64'))", "/LIBPATH:$(Join-Path $sdkRoot ('Lib\' + $sdk.Name + '\um\x64'))", 'RuntimeObject.lib', 'WindowsApp.lib')
$previousCompilerPath = $env:Path
try {
    $env:Path = $compilerDirectory + ';' + $previousCompilerPath
    & (Join-Path $compilerDirectory 'cl.exe') @arguments *> (Join-Path $output 'build.log')
} finally { $env:Path = $previousCompilerPath }
if ($LASTEXITCODE -ne 0) { Get-Content (Join-Path $output 'build.log'); throw 'Settings entry policy compilation failed.' }
& $executable *> (Join-Path $output 'result.log')
Get-Content (Join-Path $output 'result.log')
if ($LASTEXITCODE -ne 0) { throw 'Settings entry policy regression failed.' }
