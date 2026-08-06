# Screen Ink Master — Free Release Decision

**Decision date:** 6 August 2026

## Version 1.0 commercial model

Screen Ink Master version 1.0 is **completely free** on the Microsoft Store.

- No free trial
- No purchase flow
- No subscription
- No add-ons
- All current features are included permanently

## Prior paid/trial implementation

The repository previously contained a paid-app model with a 15-day full-feature
Store trial, purchase UI, and license gate. That implementation was removed for
version 1.0 and remains recoverable from Git history only.

## Future paid conversion

Microsoft Store pricing can be changed through a later submission. Do **not**
assume users who acquired the free version can be charged retroactively. Any
future paid conversion requires:

- a deliberate licensing and Store policy review,
- a new submission with updated pricing and entitlement design,
- explicit treatment of existing free acquirers under Microsoft Store policy.

## Source-controlled release configuration

`ScreenInkMaster/Configuration/StoreReleaseConfiguration.cs` documents the
version 1.0 free model in source. It is not controlled by registry,
environment variables, command-line switches, or remote configuration.
