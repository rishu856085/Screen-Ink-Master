# Visual Studio 2022 setup checklist

This checklist prepares the Windows development machine. Installation and
verification are performed in a later workflow step; this file records the
required configuration.

## Supported IDE

- Visual Studio 2022 Community, Professional, or Enterprise
- Version 17.x
- Stable channel preferred
- Windows 10 or Windows 11, 64-bit

Visual Studio 2026 is not the target IDE for the current release.

## Required workload and components

Install through **Visual Studio Installer → Modify**:

- `.NET desktop development`
  - ID: `Microsoft.VisualStudio.Workload.ManagedDesktop`
- MSBuild
  - ID: `Microsoft.Component.MSBuild`
- NuGet package manager
  - ID: `Microsoft.VisualStudio.Component.NuGet`
- MSIX Packaging Tools
  - ID: `Microsoft.VisualStudio.ComponentGroup.MSIX.Packaging`
- Windows 11 SDK 10.0.22621.0
  - ID: `Microsoft.VisualStudio.Component.Windows11SDK.22621`
  - a compatible newer SDK may also be installed, but 10.0.22621 targeting
    support must remain available for the packaging project
- .NET Framework 4.7.2 targeting pack
  - ID: `Microsoft.Net.Component.4.7.2.TargetingPack`
- .NET Framework 4.7.2 SDK
  - ID: `Microsoft.Net.Component.4.7.2.SDK`
- .NET Framework development prerequisites
  - ID: `Microsoft.Net.ComponentGroup.DevelopmentPrerequisites`

MSIX Packaging Tools is an optional component in the .NET desktop development
workload and is required for the Windows Application Packaging Project.

## Verification commands

Visual Studio Installer normally installs `vswhere.exe` here:

```text
C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe
```

Use PowerShell:

```powershell
$vswhere = Join-Path ${env:ProgramFiles(x86)} `
    "Microsoft Visual Studio\Installer\vswhere.exe"

if (-not (Test-Path $vswhere)) {
    throw "Visual Studio Installer/vswhere was not found."
}

& $vswhere -products * -version "[17.0,18.0)" `
    -requires Microsoft.VisualStudio.Workload.ManagedDesktop `
    -requires Microsoft.Component.MSBuild `
    -requires Microsoft.VisualStudio.Component.NuGet `
    -requires Microsoft.VisualStudio.ComponentGroup.MSIX.Packaging `
    -requires Microsoft.VisualStudio.Component.Windows11SDK.22621 `
    -requires Microsoft.Net.Component.4.7.2.TargetingPack `
    -property installationPath
```

The command must return a Visual Studio 2022 installation path.

Locate MSBuild:

```powershell
$vsInstall = & $vswhere -latest -products * -version "[17.0,18.0)" `
    -requires Microsoft.Component.MSBuild `
    -property installationPath

$msbuild = Join-Path $vsInstall "MSBuild\Current\Bin\MSBuild.exe"

if (-not (Test-Path $msbuild)) {
    throw "Visual Studio 2022 MSBuild was not found."
}

& $msbuild -version
dotnet --info
```

## Project configuration

Open:

```text
ScreenInkMaster.sln
```

Select:

- Configuration: `Release`
- Platform: `x86`
- Startup project: `ScreenInkMaster`

Do not create or select Release x64 or ARM64 for the first Store release.

First desktop validation command:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1
```

Expected executable:

```text
ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

Store packaging is performed only after Partner Center association and all
release gates are complete.
