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

Screen Ink Master is **free to download and use**. All included features are
available without purchase, subscription, trial, or add-ons.

Screen Ink Master is already published in the Microsoft Store. Store maintenance
updates continue to use the tested **x86-only** Windows Desktop package unless a
separate architecture validation is explicitly completed. Do not add x64 or
ARM64 as part of routine maintenance.

Legacy Ink Analysis DLLs and unofficial Office interop NuGet packages remain
removed. Shape recognition uses the managed geometric recognizer only. Optional
PowerPoint integration uses late-bound COM against a locally installed Office
instance; Office binaries are not distributed.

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

## Microsoft Store release/update preparation

The StoreSubmission directory contains listing/certification text,
Partner Center field values, x86 build/package automation, validation guidance,
and Screen Ink Master MSIX visual assets.

This is an existing published Store product. Updates use the existing Store
product and identity. Store association remains local and untracked. x86 remains
the only supported Store architecture for this maintenance update.

The associated Microsoft Store package identity is
`SHANKARLALYADAV.ScreenInkMaster` with publisher
`CN=E4C552B4-D211-47D3-A707-F7A651F279AE`. These values must be preserved for
updates to the existing product.
