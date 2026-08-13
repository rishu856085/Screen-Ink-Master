# Microsoft Store Update Checklist

This checklist is for an update to the existing published **Screen Ink Master**
Microsoft Store product. Do not create a new product or reserve the app name
again.

- [ ] Sync the actual latest `main` branch and record the baseline SHA.
- [ ] Confirm Store ID `9NLDWT91GR2K`.
- [ ] Confirm package identity `SHANKARLALYADAV.ScreenInkMaster`.
- [ ] Confirm publisher CN `CN=E4C552B4-D211-47D3-A707-F7A651F279AE`.
- [ ] Confirm manifest version is `1.0.1.0`.
- [ ] Confirm the package targets `Windows.Desktop` only.
- [ ] Use `Release|x86` only.
- [ ] Confirm the app remains Free with no trial, subscription, paid add-ons, or purchase runtime.
- [ ] Confirm `Package.StoreAssociation.xml` exists locally if packaging is required and remains untracked.
- [ ] Run `python .\tools\verify_store_readiness.py`.
- [ ] Run `powershell -ExecutionPolicy Bypass -File .\StoreSubmission\BUILD_TEST_X86.ps1`.
- [ ] Run manual runtime regression from `ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe`.
- [ ] Test offline startup.
- [ ] Test with Microsoft Office available if PowerPoint integration is claimed.
- [ ] Test without Microsoft Office and confirm normal app operation.
- [ ] Test pen, touch/mouse where available, erase/clear, effect pens, laser pointer, undo/redo, managed shape recognition, toolbar collapse/restore, settings persistence, save/open/export, and screenshot.
- [ ] Inspect MSIX visual assets.
- [ ] Commit only intended source/release files.
- [ ] Push the final source commit to `origin/main`.
- [ ] Record `FINAL_HEAD = git rev-parse HEAD`.
- [ ] Confirm GitHub Actions `Windows x86 CI` passed for that exact `FINAL_HEAD`; an older green run is not sufficient.
- [ ] Only after exact-final-HEAD CI passes, run `StoreSubmission\BUILD_STORE_PACKAGE.ps1`.
- [ ] Confirm a genuine `.msixupload` or `.appxupload` was generated.
- [ ] Record the upload package SHA-256.
- [ ] Run Windows App Certification Kit against the generated app package/bundle and review the report.
- [ ] Install/upgrade-test the packaged build on Windows before Store upload.
- [ ] Create matching GPL source tag `v1.0.1-store` only for the exact Store source commit.
- [ ] In Partner Center open the existing `Screen Ink Master` product and choose **Start update**.
- [ ] Upload the new package under **Packages**.
- [ ] Keep pricing Free and keep trial/subscription/add-ons disabled.
- [ ] Put the exact contents of `StoreSubmission/WHATS_NEW_1.0.1.txt` in **What's new in this version**.
- [ ] Review **Store listing**.
- [ ] Review **Submission options** and certification notes.
- [ ] Submit the existing product for certification only after every required section is complete.
- [ ] After publication, install/update Screen Ink Master from Microsoft Store and run a final Store-installed smoke test.

Never commit Store association XML, certificates, generated Store packages,
BuildOutput, Partner Center account data, credentials, OTPs, KYC, or bank/tax
material.
