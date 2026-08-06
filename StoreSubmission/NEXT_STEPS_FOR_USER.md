# Exact next steps

## Completed

1. Corrected Screen Ink Master source is present on `main`.
2. Project, package, test, executable, namespace, and x86 naming are established.
3. Store package identity is associated in the manifest.
4. Version 1.0 is configured as a completely free Store release with no trial or purchase UI.

## Current step

5. Verify Partner Center **Pricing and availability** is set to **Free** with **No free trial**.
6. Run local build, tests, verifier, and runtime regression on the free-release source.
7. Generate the associated free x86 upload package.
8. Capture final screenshots from the free build.
9. Complete Partner Center properties, age ratings, packages, listing, and submission options.
10. Submit for certification only after every section is complete and manual tests pass.

## Local validation commands

```powershell
python .\tools\verify_store_readiness.py
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1
```

Expected executable after Release x86 build:

```text
ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

Do not commit `Package.StoreAssociation.xml` or any certificate output.

After exact-HEAD CI passes:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_STORE_PACKAGE.ps1
```

Verify a genuine `.msixupload` or `.appxupload`, record its SHA-256, test it on a clean Windows account, and run Windows App Certification Kit when supported.

## Do not commit

- `Package.StoreAssociation.xml`
- certificates or private keys
- `StoreSubmission/BuildOutput/`
- Partner Center screenshots or account information

Release|x86 is the only first-Store-release build platform.

## Partner Center listing checklist

- Base price: Free
- Free trial: No free trial
- Public audience and discoverable
- English (United States) listing with free-release screenshots and text
- Privacy URL and GPL source URL
- Reviewer notes from `StoreSubmission/CERTIFICATION_NOTES.txt`

The publisher must personally click **Submit for certification** after all checks pass.
