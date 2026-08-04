# Visual Studio 2022 setup

Open **Visual Studio Installer → Modify** and install:

- Visual Studio 2022 Community, current 17.x release
- .NET desktop development workload
- Windows application development / UWP tooling needed by Windows Application Packaging Project
- MSIX Packaging Tools optional component
- Windows 11 SDK 10.0.22621.0 or newer compatible SDK
- .NET Framework 4.7.2 targeting/developer pack

Then open `ScreenInkMaster.sln`. Select `Release` and `x86`. First run `StoreSubmission/BUILD_TEST_X86.ps1`. After Partner Center association, run `StoreSubmission/BUILD_STORE_PACKAGE.ps1`.
