# Third-Party Notices

Screen Ink Master is a modified work derived from Ink Canvas and is distributed under **GNU GPL version 3**.

## Upstream source (GPL-3.0)

| Component | Version / ref | License | Source |
|-----------|---------------|---------|--------|
| InkCanvas/Ink-Canvas | upstream fork | GPL-3.0 | https://github.com/InkCanvas/Ink-Canvas |
| WXRIW/Ink-Canvas | earlier upstream | GPL-3.0 | https://github.com/WXRIW/Ink-Canvas |
| Screen Ink Master modifications | 2026 | GPL-3.0 | https://github.com/rishu856085/Screen-Ink-Master |

## NuGet and SDK packages copied into the Store package

| Package / component | Version | Owner | License | Copied into package | Notice obligation |
|---------------------|---------|-------|---------|---------------------|-------------------|
| iNKORE.UI.WPF.Modern | 0.9.25.1 | iNKORE | MIT | Yes (DLL) | Include MIT notice |
| Newtonsoft.Json | 13.0.3 | Newtonsoft | MIT | Yes (DLL) | Include MIT notice |
| Microsoft.CSharp | 4.7.0 | .NET Foundation | MIT | No (reference assembly) | Package notice in repo |
| Microsoft.VisualBasic | 10.3.0 | .NET Foundation | MIT | No (reference assembly) | Package notice in repo |
| Microsoft.Windows.SDK.Contracts | 10.0.22621.755 | Microsoft | Microsoft SDK/package license | Metadata/reference only | Include SDK notice |
| .NET Framework 4.7.2 | targeting pack | Microsoft | Microsoft software license terms | Runtime dependency on Windows | System requirement |

## Local runtime files shipped with the desktop project

| File | Purpose | License / rights | Copied into package |
|------|---------|------------------|---------------------|
| Windows.WinMD | WinRT interop for Store licensing | Microsoft SDK terms | Yes |
| Windows.Foundation.UniversalApiContract.winmd | WinRT contract | Microsoft SDK terms | Yes |

## Optional local integration (not distributed)

| Component | Integration | Distributed by Screen Ink Master |
|-----------|-------------|----------------------------------|
| Microsoft PowerPoint | Late-bound COM automation against the user's installed Office instance | **No** Office binaries or Office PIAs |

## Removed components (not shipped in Step 8 onward)

The following were removed before the first Microsoft Store release because their redistribution terms were not acceptable or documented for Store distribution:

- `Microsoft.Office.Interop.PowerPoint` NuGet package (third-party repackaging)
- `MicrosoftOfficeCore` NuGet package
- Legacy Ink Analysis binaries `IACore.dll`, `IALoader.dll`, `IAWinFX.dll`

Shape recognition now uses the fully managed `GeometricInkRecognizer` in application source.

## Asset inventory

See [StoreSubmission/ASSET_PROVENANCE.md](StoreSubmission/ASSET_PROVENANCE.md) for image, icon, and Store asset provenance.

## Full bundled notice text

The application ships `ScreenInkMaster/Resources/OpenSourceNotices.txt` and the repository includes `LICENSE` for GPL-3.0 text.
