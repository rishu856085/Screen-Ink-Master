[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Platform = "x86",
    [switch]$SkipTests,
    [switch]$SkipWack
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$RepoRoot = Split-Path -Parent $PSScriptRoot
$Solution = Join-Path $RepoRoot "ScreenInkMaster.sln"
$AppProject = Join-Path $RepoRoot "ScreenInkMaster\ScreenInkMaster.csproj"
$PackageProject = Join-Path $RepoRoot "ScreenInkMaster.Package\ScreenInkMaster.Package.wapproj"
$Association = Join-Path $RepoRoot "ScreenInkMaster.Package\Package.StoreAssociation.xml"
$Manifest = Join-Path $RepoRoot "ScreenInkMaster.Package\Package.appxmanifest"
$OutputRoot = Join-Path $RepoRoot "StoreSubmission\BuildOutput"
$PackageOutput = Join-Path $OutputRoot "AppPackages"
$Logs = Join-Path $OutputRoot "Logs"

New-Item -ItemType Directory -Force -Path $OutputRoot, $Logs | Out-Null

function Find-VsWhere {
    $candidate = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
    if (-not (Test-Path $candidate)) { throw "Visual Studio Installer/vswhere.exe was not found. Install Visual Studio 2022 Community." }
    return $candidate
}

$vswhere = Find-VsWhere
$vsInstall = & $vswhere -latest -products * -version "[17.0,18.0)" -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vsInstall) { throw "Visual Studio 2022 with MSBuild was not found." }
$msbuild = Join-Path $vsInstall "MSBuild\Current\Bin\MSBuild.exe"
if (-not (Test-Path $msbuild)) { throw "MSBuild.exe was not found at $msbuild" }

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) { throw ".NET SDK/dotnet.exe was not found. Add it through Visual Studio Installer." }

if (-not (Test-Path $Solution)) { throw "Solution not found: $Solution" }
if (-not (Test-Path $PackageProject)) { throw "Packaging project not found: $PackageProject" }

$manifestText = Get-Content -Raw $Manifest
if ($manifestText -match 'Name="PartnerCenter\.Placeholder"' -or $manifestText -match 'Publisher="CN=PartnerCenterPlaceholder"') {
    throw "Package identity is still a development placeholder. Re-associate ScreenInkMaster.Package with the existing published Screen Ink Master product in Partner Center; do not create or reserve a new product."
}
if (-not (Test-Path $Association)) {
    throw "Package.StoreAssociation.xml is missing. Restore the existing local Store association for the published Screen Ink Master product through Visual Studio. Keep Package.StoreAssociation.xml local and untracked."
}

Write-Host "Cleaning generated output..." -ForegroundColor Cyan
Get-ChildItem $RepoRoot -Directory -Recurse -Force | Where-Object { $_.Name -in @('bin','obj','AppPackages') -and $_.FullName -notlike "$OutputRoot*" } | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $OutputRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $OutputRoot, $Logs, $PackageOutput | Out-Null

Write-Host "Restoring and building Screen Ink Master ($Configuration $Platform)..." -ForegroundColor Cyan
& $msbuild $Solution /t:Restore /m /p:Configuration=$Configuration /p:Platform=$Platform /bl:"$Logs\restore.binlog"
if ($LASTEXITCODE -ne 0) { throw "Solution restore failed." }

if (-not $SkipTests) {
    Write-Host "Running tests..." -ForegroundColor Cyan
    & $dotnet.Source test (Join-Path $RepoRoot "ScreenInkMaster.Tests\ScreenInkMaster.Tests.csproj") --configuration $Configuration --no-restore --logger "trx;LogFileName=ScreenInkMasterTests.trx" --results-directory $Logs
    if ($LASTEXITCODE -ne 0) { throw "Automated tests failed." }
}

& $msbuild $AppProject /m /t:Rebuild /p:Configuration=$Configuration /p:Platform=$Platform /bl:"$Logs\desktop-build.binlog"
if ($LASTEXITCODE -ne 0) { throw "Release x86 desktop build failed." }

Write-Host "Creating Store upload package..." -ForegroundColor Cyan
# Paths with spaces require careful quoting for MSBuild; use a single command string.
$msixCmd = '"{0}" "{1}" /m /t:Rebuild /p:Configuration={2} /p:Platform={3} /p:UapAppxPackageBuildMode=StoreUpload /p:AppxBundle=Always /p:AppxBundlePlatforms={3} "/p:AppxPackageDir={4}" "/bl:{5}\msix-store-build.binlog"' -f $msbuild, $PackageProject, $Configuration, $Platform, $PackageOutput, $Logs
cmd /c $msixCmd
if ($LASTEXITCODE -ne 0) { throw "Store package build failed." }

$upload = Get-ChildItem $OutputRoot -Recurse -File | Where-Object { $_.Extension -in @('.msixupload','.appxupload') } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $upload) { throw "Build completed but no .msixupload/.appxupload was found under $OutputRoot" }

$hash = Get-FileHash $upload.FullName -Algorithm SHA256
$hash | Format-List | Out-File (Join-Path $OutputRoot "PACKAGE_SHA256.txt") -Encoding utf8

if (-not $SkipWack) {
    $kitRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\App Certification Kit"
    $appcert = Join-Path $kitRoot "appcert.exe"
    $packageForWack = Get-ChildItem $OutputRoot -Recurse -File | Where-Object { $_.Extension -in @('.msixbundle','.appxbundle','.msix','.appx') } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ((Test-Path $appcert) -and $packageForWack) {
        Write-Host "Running Windows App Certification Kit..." -ForegroundColor Cyan
        & $appcert reset | Out-Null
        & $appcert test -appxpackagepath $packageForWack.FullName -reportoutputpath (Join-Path $OutputRoot "WACK_REPORT.xml")
        if ($LASTEXITCODE -ne 0) { throw "Windows App Certification Kit reported a failure. Review WACK_REPORT.xml." }
    } else {
        Write-Warning "WACK was not run automatically. Install the Windows SDK App Certification Kit or run it interactively against the generated package."
    }
}

Write-Host "SUCCESS" -ForegroundColor Green
Write-Host "Store upload package: $($upload.FullName)"
Write-Host "SHA-256: $($hash.Hash)"
Write-Host "Logs: $Logs"
