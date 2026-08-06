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

Screen Ink Master is **free to download and use**. All included features are available without purchase, subscription, trial, or add-ons.

The source in this repository is prepared for the first Microsoft Store release. The first supported Store package remains **x86 only** because that is the tested first-release architecture on Windows 10/11 x86 and x64 PCs. ARM64 is not supported in the first release.

Step 8 removed legacy Ink Analysis DLLs and unofficial Office interop NuGet packages. Shape recognition uses the managed geometric recognizer only. Optional PowerPoint integration uses late-bound COM against a locally installed Office instance; Office binaries are not distributed.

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

The first Store release is intentionally **x86 only**. Store association assigns the package identity and publisher subject used for distribution.

## Store-build naming and architecture

The user-facing product name is **Screen Ink Master**. Internal build outputs use `ScreenInkMaster` (for example, `ScreenInkMaster.exe`) so they are not confused with the upstream Ink Canvas product. The Microsoft Store package identity is not hard-coded; Partner Center assigns it during Store association.

The first Store build targets **x86** as the tested first-release architecture. It runs on 64-bit Windows through WOW64 compatibility. An x64 package may be considered only after separate validation in a later release.
