# Building Screen Ink Master

## Supported Store-update configuration

Screen Ink Master is a Windows WPF desktop application targeting .NET Framework
4.7.2.

Microsoft Store updates currently use:

- Solution: `ScreenInkMaster.sln`
- Desktop project: `ScreenInkMaster/ScreenInkMaster.csproj`
- Packaging project: `ScreenInkMaster.Package`
- Configuration: `Release`
- Platform: `x86`
- Executable: `ScreenInkMaster.exe`

Do not switch a routine Store update to x64 or ARM64. The current supported
Store architecture remains x86 until a separate architecture validation is
explicitly completed.

Legacy Ink Analysis DLLs and unofficial Office interop NuGet
packages remain removed. Shape recognition uses the managed geometric recognizer only. Optional
PowerPoint integration uses late-bound COM against a locally installed Office
instance; Office binaries are not distributed with the app.

## Required software

Use Windows 10 or Windows 11, 64-bit, with Visual Studio 2022 version 17.x.

Install these Visual Studio components:

- `.NET desktop development`
  (`Microsoft.VisualStudio.Workload.ManagedDesktop`)
- MSBuild (`Microsoft.Component.MSBuild`)
- NuGet package manager (`Microsoft.VisualStudio.Component.NuGet`)
- MSIX Packaging Tools
  (`Microsoft.VisualStudio.ComponentGroup.MSIX.Packaging`)
- Windows 11 SDK 10.0.22621.0 or a compatible newer SDK
  (`Microsoft.VisualStudio.Component.Windows11SDK.22621`)
- .NET Framework 4.7.2 targeting pack
  (`Microsoft.Net.Component.4.7.2.TargetingPack`)
- .NET Framework 4.7.2 SDK/development tools
  (`Microsoft.Net.Component.4.7.2.SDK` and
  `Microsoft.Net.ComponentGroup.DevelopmentPrerequisites`)

See `StoreSubmission/VISUAL_STUDIO_INSTALL_CHECKLIST.md` for the installation
verification procedure.

## Prepare the source tree

From the repository root:

```powershell
git fetch origin
git checkout main
git pull --ff-only origin main
python .\tools\verify_store_readiness.py
git status --short
```

Before a release build, the repository must contain no tracked generated
outputs, certificates, Store association XML, or package upload artifacts.

## Restore, test, and build the x86 desktop application

Run:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1
```

The script:

1. locates Visual Studio 2022 MSBuild,
2. restores `ScreenInkMaster.sln`,
3. runs `ScreenInkMaster.Tests`,
4. rebuilds `ScreenInkMaster/ScreenInkMaster.csproj` in `Release|x86`, and
5. verifies that `ScreenInkMaster.exe` was produced.

Expected executable:

```text
ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

Build and test logs are written under:

```text
StoreSubmission\BuildOutput\Logs\
```

`StoreSubmission/BuildOutput` is local evidence and must not be committed.

## Visual Studio GUI equivalent

Open `ScreenInkMaster.sln` in Visual Studio 2022.

Select:

- Configuration: `Release`
- Platform: `x86`
- Startup project: `ScreenInkMaster`

Restore NuGet packages, build the desktop project, and confirm the executable is
created at the expected path. Do not create or select a Release x64 or ARM64
configuration for the current Store update.

## Manual desktop validation

A successful build is not a successful runtime test.

Launch the locally built x86 executable and separately record results for:

- startup and clean exit
- normal pen drawing
- premium pen cursors
- rainbow, neon, and glow effects
- laser pointer
- undo and redo
- erase and clear
- shape recognition using the managed geometric recognizer
- floating-toolbar collapse and restore
- stylus drag-to-scroll
- settings persistence
- save, open, screenshot, and export
- offline startup
- optional PowerPoint integration

Do not claim these checks passed until they were actually performed.

## Before Store packaging

Store packaging is blocked until all of the following are true:

- local Release x86 build and tests pass
- manual runtime smoke tests are recorded
- redistribution evidence for bundled fonts, icons, images, and third-party notices is
  completed
- existing published Store identity in the manifest has been verified
- Package Identity Name is SHANKARLALYADAV.ScreenInkMaster
- Publisher is CN=E4C552B4-D211-47D3-A707-F7A651F279AE
- ScreenInkMaster.Package/Package.StoreAssociation.xml exists locally
- Package.StoreAssociation.xml remains untracked
- final source commit has been pushed
- exact-final-HEAD Windows x86 CI has passed
- manual runtime regression has been recorded

`Package.StoreAssociation.xml` is local Store-association metadata. Do not commit it. Never commit a private certificate or certificate password.

## Build the Store upload package

Only after the prerequisites above are complete, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_STORE_PACKAGE.ps1
```

Expected output is a genuine `.msixupload` or `.appxupload` under
`StoreSubmission/BuildOutput`.

Run Windows App Certification Kit and review its complete report before
submission. A script containing WACK commands is not proof that WACK passed.

## Output hygiene

Never commit:

- `bin/`
- `obj/`
- `.vs/`
- `AppPackages/`
- `BundleArtifacts/`
- `StoreSubmission/BuildOutput/`
- `Package.StoreAssociation.xml`
- `.pfx`, `.p12`, `.cer`, or `.snk`
- `.msix`, `.msixbundle`, `.msixupload`, or `.appxupload`

## Honest completion boundary

A successful GitHub Actions x86 build proves only the configured automated
static checks, unit tests, and desktop compilation for that commit.

It does not prove local application launch, feature behavior, Store
association, package generation, WACK, submission, certification, or approval.

## Microsoft Store release model

Screen Ink Master remains a completely free Store app for version 1.1.0.0.
Loose desktop builds and packaged Store builds provide the same feature access.
The app does not query Microsoft Store licensing APIs, show purchase or trial UI,
or block the workspace behind a license gate.

Store association is used only for package identity and distribution metadata.
`Package.StoreAssociation.xml` remains local and must not be committed.

Associated identity values for the current Store update:

- Identity Name: `SHANKARLALYADAV.ScreenInkMaster`
- Publisher: `CN=E4C552B4-D211-47D3-A707-F7A651F279AE`
- Store ID: `9NLDWT91GR2K`

See `StoreSubmission/FREE_RELEASE_DECISION.md` for the commercial decision record.
