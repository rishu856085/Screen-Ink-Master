# Naming map

| Purpose | Correct value | Notes |
|---|---|---|
| Microsoft Store product/display name | `Screen Ink Master` | Reserve this in Partner Center. |
| Publisher display name | Partner Center verified value | Expected: `Shankar Lal Yadav`, but use exactly what Partner Center shows. |
| Solution | `ScreenInkMaster.sln` | Internal developer name. |
| Desktop project | `ScreenInkMaster.csproj` | Internal developer name. |
| Executable | `ScreenInkMaster.exe` | No spaces; separate from display name. |
| WPF namespace | `ScreenInkMaster` | Internal code namespace. |
| Packaging project | `ScreenInkMaster.Package` | Internal packaging name. |
| Tests | `ScreenInkMaster.Tests` | Internal test assembly. |
| GitHub repository | `rishu856085/Screen-Ink-Master` | Public GPL source repository. |
| Package Identity Name | Assigned by Partner Center | Do not invent or copy from the original app. |
| Package Identity Publisher | Assigned by Partner Center | Must exactly match Product identity. |

`PartnerCenter.Placeholder` and `CN=PartnerCenterPlaceholder` in the development manifest are deliberately non-final. Visual Studio Store association must replace them before package generation.
