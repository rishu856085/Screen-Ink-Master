# Building Screen Ink Master

## Supported first-release configuration

Screen Ink Master is a Windows WPF desktop application targeting .NET Framework
4.7.2.

The first Microsoft Store release must use:

- Solution: `ScreenInkMaster.sln`
- Desktop project: `ScreenInkMaster/ScreenInkMaster.csproj`
- Packaging project: `ScreenInkMaster.Package`
- Configuration: `Release`
- Platform: `x86`
- Executable: `ScreenInkMaster.exe`

Do not switch the first release to x64 or ARM64. The first Store package remains
x86 because that is the tested first-release architecture. An x86 application
runs on normal x64 Windows through WOW64 compatibility.

Step 8 removed legacy Ink Analysis DLLs and unofficial Office interop NuGet
packages. Shape recognition uses the managed geometric recognizer only. Optional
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
configuration for the first Store release.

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
- `Screen Ink Master` is reserved by the publisher in Partner Center
- `ScreenInkMaster.Package` is associated with that reserved product
- Partner Center replaces the manifest placeholders
- `ScreenInkMaster.Package/Package.StoreAssociation.xml` exists locally

`Package.StoreAssociation.xml` is local Store-association metadata. Do not commit it. Never commit a private certificate or certificate password.

Package Identity Name and Publisher CN must come directly from Partner Center.
Do not invent or copy values from the upstream Ink Canvas application.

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

## Microsoft Store licensing in development

When built and run as a loose desktop EXE (without Store packaging), Screen Ink
Master has no package identity. The licensing system detects this condition and
displays **Development build** status. It does not claim to be Licensed or in a
Trial. All features remain enabled for development and testing purposes.

### Startup entitlement evaluation

The initial entitlement evaluation is **awaited** during window load rather than
started as a fire-and-forget task. Workspace input is disabled while the license
state is unknown, and it is re-enabled only when the resulting license snapshot
grants feature access. This prevents a packaged inactive or expired user from
interacting with the annotation surface before the license gate appears.

For a loose development build the awaited evaluation resolves to
`DevelopmentUnpackaged`, which grants feature access, so workspace input becomes
responsive immediately after the check completes. A loose build never reports
`Licensed` or `Trial`, and it never shows a license gate.

Real `Licensed`, `Full-feature trial`, `License required`, and
`License verification unavailable` states require an associated packaged Store
build. They cannot be produced or validated from a loose EXE.

Real license and trial validation requires a packaged Store build that has been
associated with a Partner Center product. The 15-day full-feature trial duration
is configured in Partner Center, not in the application source code.

To test real licensing behavior:

1. Complete Partner Center association (a later step).
2. Build an MSIX package via `BUILD_STORE_PACKAGE.ps1`.
3. Install the package locally or deploy through Store.
4. Verify trial activation, expiration, purchase, and offline license caching.

The `BUILD_TEST_X86.ps1` script validates the desktop compilation and unit tests
only. It does not produce a Store package or test licensing scenarios.
