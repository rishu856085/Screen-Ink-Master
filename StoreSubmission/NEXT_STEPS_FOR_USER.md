# Exact next steps for Microsoft Store update 1.0.1.0

## Published baseline

- Screen Ink Master is already published in Microsoft Store.
- Store ID: `9NLDWT91GR2K`
- Package Identity Name: `SHANKARLALYADAV.ScreenInkMaster`
- Publisher: `CN=E4C552B4-D211-47D3-A707-F7A651F279AE`
- Current published package version before this update: `1.0.0.0`
- Update package version: `1.0.1.0`
- Commercial model: Free; no trial, subscription, add-ons, or purchase runtime.
- Device family: Windows Desktop only.
- Architecture: x86 only.

Do not create a new Partner Center product and do not reserve the app name again.

## Source and validation order

Run from the latest `main`:

```powershell
git fetch --prune origin
git checkout main
git pull --ff-only origin main
git status
python .\tools\verify_store_readiness.py
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1
```

Expected executable:

```text
ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

Run and record manual regression before committing the release.
The Release x86 build is the only supported Store-update platform.

## Git and exact-final-HEAD gate

After source verification and runtime checks:

```powershell
git status
git add <only-intended-release-files>
git commit -m "Prepare Microsoft Store maintenance update 1.0.1.0"
git push origin main
$FINAL_HEAD = git rev-parse HEAD
$FINAL_HEAD
```

GitHub Actions `Windows x86 CI` must pass for exactly `$FINAL_HEAD`.

Do not use an older successful CI run as release evidence.

## Store package gate

Only after exact-final-HEAD CI passes:

```powershell
powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_STORE_PACKAGE.ps1
```

`ScreenInkMaster.Package/Package.StoreAssociation.xml` must exist locally for
Store packaging. Do not commit `Package.StoreAssociation.xml`.

Verify a genuine `.msixupload` or `.appxupload`, record its SHA-256, inspect the
actual generated package/bundle, and run Windows App Certification Kit.

## Partner Center update

Open the existing product:

`Screen Ink Master` -> `Start update`

Then complete:

1. `Packages` — upload the new associated `.msixupload` or `.appxupload`.
2. Keep the app Free and do not enable a trial/subscription/add-ons.
3. `Store listing` — use the exact What's new text from
   `StoreSubmission/WHATS_NEW_1.0.1.txt`.
4. `Submission options` — review publication timing and certification notes.
5. Return to App overview and choose `Submit for certification`.

Do not create a new Store product or reserve the name again.

## Do not commit

- `Package.StoreAssociation.xml`
- certificates or private keys
- `.appx`, `.msix`, `.appxupload`, `.msixupload`
- `StoreSubmission/BuildOutput/`
- `bin/`, `obj/`, `.vs/`
- Partner Center screenshots/account information
- credentials, OTP, KYC, bank/tax or recovery information
