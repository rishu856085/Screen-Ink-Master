[CmdletBinding()]
param([string]$Configuration = "Release")
$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
$RepoRoot = Split-Path -Parent $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) { throw "Install Visual Studio 2022 Community first." }
$vsInstall = & $vswhere -latest -products * -version "[17.0,18.0)" -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vsInstall) { throw "Visual Studio 2022 with MSBuild was not found." }
$msbuild = Join-Path $vsInstall "MSBuild\Current\Bin\MSBuild.exe"
$logs = Join-Path $RepoRoot "StoreSubmission\BuildOutput\Logs"
New-Item -ItemType Directory -Force -Path $logs | Out-Null
& $msbuild (Join-Path $RepoRoot "ScreenInkMaster.sln") /t:Restore /m /p:Configuration=$Configuration /p:Platform=x86 /bl:"$logs\restore.binlog"
if ($LASTEXITCODE -ne 0) { throw "Restore failed." }
& dotnet test (Join-Path $RepoRoot "ScreenInkMaster.Tests\ScreenInkMaster.Tests.csproj") --configuration $Configuration --no-restore --logger "trx;LogFileName=ScreenInkMasterTests.trx" --results-directory $logs
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
& $msbuild (Join-Path $RepoRoot "ScreenInkMaster\ScreenInkMaster.csproj") /m /t:Rebuild /p:Configuration=$Configuration /p:Platform=x86 /bl:"$logs\desktop-build.binlog"
if ($LASTEXITCODE -ne 0) { throw "Desktop x86 build failed." }
$exe = Get-ChildItem (Join-Path $RepoRoot "ScreenInkMaster\bin") -Recurse -Filter "ScreenInkMaster.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $exe) { throw "Build succeeded but ScreenInkMaster.exe was not found." }
Write-Host "SUCCESS: $($exe.FullName)" -ForegroundColor Green
