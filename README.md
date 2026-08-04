# Screen Ink Master

Screen Ink Master is a Windows desktop annotation and presentation tool for pen, touch, and mouse input. It is based on the GPL-3.0 licensed Ink Canvas project and includes substantial modifications by Shankar Lal Yadav.

## Highlights

- Pen, touch, and mouse drawing
- Premium pen cursor designs
- Rainbow, neon, glow, and other effect pens
- Laser pointer mode with fading strokes
- Shape recognition with a managed fallback
- Floating toolbar collapse and restore behavior
- Stylus drag-to-scroll support in settings
- Save, open, screenshot, undo, redo, and presentation workflows
- Optional Microsoft PowerPoint integration

## Current release status

The source in this repository is being prepared for the first Microsoft Store release. The first supported Store package is planned as x86 because the bundled legacy ink-analysis dependency is 32-bit-required. This x86 package runs on both x86 and x64 Windows PCs; ARM64 is not supported in the first release.

## Source and upstream

- This repository: https://github.com/rishu856085/Screen-Ink-Master
- Upstream project: https://github.com/InkCanvas/Ink-Canvas
- Earlier upstream project: https://github.com/WXRIW/Ink-Canvas

Screen Ink Master is an independent modified distribution and is not presented as an official release of the upstream project.

## Build

See [BUILDING.md](BUILDING.md). The solution targets .NET Framework 4.7.2 and is intended to be opened with Visual Studio 2022.

## Privacy

See [PRIVACY.md](PRIVACY.md). The Store-preparation source removes the original third-party update and notice server calls.

## License

Screen Ink Master is distributed under the GNU General Public License version 3. See [LICENSE](LICENSE). Complete corresponding source for each distributed Store version must remain available under GPL-3.0.

## Microsoft Store release preparation

The `StoreSubmission` directory contains the final English listing draft, Partner Center field values, x86 build/package automation, certification notes, screenshot guidance, and the new Screen Ink Master logo/MSIX assets.

The first Store release is intentionally **x86 only**. A Partner Center product reservation and Visual Studio Store association are still required before a valid `.msixupload` can be generated because Microsoft assigns the package identity and publisher subject.

## Store-build naming and architecture

The user-facing product name is **Screen Ink Master**. Internal build outputs use `ScreenInkMaster` (for example, `ScreenInkMaster.exe`) so they are not confused with the upstream Ink Canvas product. The Microsoft Store package identity is not hard-coded; Partner Center assigns it during Store association.

The first Store build targets **x86**, because the bundled legacy `IAWinFX.dll` dependency is marked 32-bit-required. It still runs on 64-bit Windows through Windows compatibility. An x64 package must not be published until that dependency is removed or replaced.
