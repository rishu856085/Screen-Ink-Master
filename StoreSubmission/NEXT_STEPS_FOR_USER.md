# Exact next steps

1. Install Visual Studio 2022 Community with `.NET desktop development`, `MSIX Packaging Tools`, Windows 11 SDK 10.0.22621 or newer, and .NET Framework 4.7.2 Developer Pack.
2. Run `StoreSubmission\BUILD_TEST_X86.ps1`. Do not use x64: bundled `IAWinFX.dll` is marked 32-bit-required.
3. Create/verify the Microsoft Store developer account.
4. In Partner Center: **Apps and games → New product → MSIX or PWA app**, then reserve `Screen Ink Master`.
5. Open `ScreenInkMaster.sln` in Visual Studio. Right-click `ScreenInkMaster.Package` → **Publish → Associate App with the Store** and select the reserved product.
6. Confirm `ScreenInkMaster.Package\Package.StoreAssociation.xml` exists and the manifest no longer contains `PartnerCenter.Placeholder`.
7. Run `StoreSubmission\BUILD_STORE_PACKAGE.ps1`.
8. Test the generated package on a clean Windows account, then run WACK and review the report.
9. In Partner Center, complete Pricing, Properties, Age ratings, Packages, Store listing and Certification notes. Recommended monetization: paid app with a 15-day free trial.
10. Submit for certification.
