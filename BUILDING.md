# Building Screen Ink Master

## Required software

- Windows 10 or Windows 11, 64-bit
- Visual Studio 2022 Community or later (version 17.x)
- .NET desktop development workload
- MSIX Packaging Tools component
- Windows 11 SDK 10.0.22621 or a compatible newer SDK
- .NET Framework 4.7.2 Developer Pack

## Restore and build the desktop app

1. Clone this repository.
2. Open `Ink Canvas.sln` in Visual Studio 2022.
3. Allow Visual Studio/NuGet to restore package references.
4. Select `Release` and `x64`.
5. Build the solution.
6. Run the `Ink Canvas` project to test the desktop application. The internal project name is retained temporarily to reduce migration risk; the user-facing product name is Screen Ink Master.

## Build the MSIX package

1. Reserve `Screen Ink Master` in Microsoft Partner Center.
2. Right-click `Ink Canvas Packaging`.
3. Choose **Publish > Associate App with the Store**.
4. Select the reserved Screen Ink Master product.
5. Confirm that Visual Studio replaced the local placeholder package identity with the Partner Center identity.
6. Choose **Publish > Create App Packages**.
7. Select Microsoft Store distribution, `Release`, and `x64`.
8. Generate the `.msixupload` file.

Do not use the ARM packaging project for the first release. Do not restore the removed WXRIW certificate, package identity, Store association, updater, or notice server.

## Validation

- Run the unit tests.
- Test installation, launch, file save/open, screenshots, drawing, laser pointer, effect pens, undo/redo, and uninstall.
- Test with no internet connection.
- Test with and without Microsoft Office installed.
- Run Windows App Certification Kit before submission.
