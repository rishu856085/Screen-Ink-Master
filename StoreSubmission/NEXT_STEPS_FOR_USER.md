# Exact next steps

## Completed

1. Corrected Screen Ink Master source is present on `main`.
2. Project, package, test, executable, namespace, and x86 naming are established.
3. Windows x86 CI succeeded for commit `de5b391`.
4. CI verified static checks, restore, model tests, Release x86 compilation, and
   desktop artifact upload.
5. CI success is not a manual application launch or Store package result.

## Current step

6. Keep build, Git, and Partner Center documentation consistent with
   `ScreenInkMaster.sln`, `ScreenInkMaster.Package`, and `Release|x86`.
7. Keep `StoreSubmission/BuildOutput` and
   `Package.StoreAssociation.xml` ignored and uncommitted.
8. Verify the updated static checker and Windows x86 CI.

## After this documentation-safety step

9. Verify/install Visual Studio 2022 version 17.x with:
   - `.NET desktop development`
   - MSIX Packaging Tools
   - Windows 11 SDK 10.0.22621 or newer
   - .NET Framework 4.7.2 targeting/developer tools
   - MSBuild and NuGet

10. Run:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1
```

11. Verify:

```text
ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

12. Launch the locally built application and record the complete manual
    x86 smoke-test matrix.

13. Complete the documented redistribution-rights audit for bundled DLLs,
    fonts, icons, images, and other assets. Do not treat CI success as legal
    clearance.

14. The publisher must personally reserve `Screen Ink Master` in Partner Center.

15. Open `ScreenInkMaster.sln`; associate `ScreenInkMaster.Package` with the
    reserved product.

16. Confirm locally:
    - `ScreenInkMaster.Package/Package.StoreAssociation.xml` exists locally,
    - Partner Center placeholders are gone, and
    - identity values exactly match Partner Center.

17. Do not commit `Package.StoreAssociation.xml` or any certificate.

18. Run:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_STORE_PACKAGE.ps1
```

19. Verify a genuine `.msixupload` or `.appxupload`, record its SHA-256, test it
    on a clean Windows account, and run Windows App Certification Kit.

20. In Partner Center, complete pricing, properties, age ratings, packages,
    English Store listing, privacy/GPL disclosures, screenshots, certification
    notes, and a paid listing with a 15-day full-feature free trial.

21. The publisher must personally submit for certification.
