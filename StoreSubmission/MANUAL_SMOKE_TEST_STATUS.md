# Manual smoke-test status

## Publisher confirmation — 6 August 2026

The publisher confirmed that all Step 5 manual smoke-test sections are **PASS**, including the seven checks that were previously not recorded in the automated Step 5 evidence CSV:

| Feature area | Result | Notes |
|--------------|--------|-------|
| Normal pen drawing | PASS | Publisher confirmed 6 August 2026 |
| Rainbow effect pen | PASS | Publisher confirmed 6 August 2026 |
| Neon effect pen | PASS | Publisher confirmed 6 August 2026 |
| Glow effect pen | PASS | Publisher confirmed 6 August 2026 |
| Shape recognition | PASS | Publisher confirmed 6 August 2026 |
| Toolbar collapse/restore | PASS | Publisher confirmed 6 August 2026 |
| Save/open | PASS | Publisher confirmed 6 August 2026 |

All other Step 5 sections were also reported PASS by the publisher on the same date.

## Post–Step 8 regression requirement

Step 8 removed unofficial Office interop NuGet packages and legacy Ink Analysis binaries, switched PowerPoint integration to late-bound COM polling, and made the managed geometric recognizer the sole shape engine.

A **new regression pass** against the Step 8 build is required before Store packaging. Record those results separately from the pre–Step 8 publisher confirmations above.

## Step 8 automated regression baseline

- Static verifier: PASS after Step 8 hardening
- Release x86 build: PASS
- Unit tests: PASS (67 tests at Step 8 completion)
- Forbidden output DLL scan: no Office interop or IAWinFX/IACore/IALoader binaries in Release output

Local runtime regression and final-build screenshots are recorded under `StoreSubmission/BuildOutput/` and remain gitignored.
