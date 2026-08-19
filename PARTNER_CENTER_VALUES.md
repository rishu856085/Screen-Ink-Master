# Partner Center values

Use these values when updating the existing **Screen Ink Master** product in the
Windows Apps & Games dashboard. Do not create a new product or reserve the name
again.

| Field | Value |
|---|---|
| Product type | MSIX or PWA app |
| Product name | Screen Ink Master |
| Store ID | 9NLDWT91GR2K |
| Publisher display name | Shankar Lal Yadav |
| Package Identity Name | SHANKARLALYADAV.ScreenInkMaster |
| Publisher subject/CN | CN=E4C552B4-D211-47D3-A707-F7A651F279AE |
| Default language | English (United States) / en-US |
| Category | Productivity |
| Architecture | x86 |
| Version | 1.2.0.0 |
| Pricing model | Free |
| Free trial | No free trial |
| Subscription | None |
| Add-ons | None |
| Support email | shakarlalyadav2525@gmail.com |
| Source URL | https://github.com/rishu856085/Screen-Ink-Master |
| Privacy URL | https://github.com/rishu856085/Screen-Ink-Master/blob/main/PRIVACY.md |
| Login required | No |
| Microsoft Office required | No; optional for PowerPoint integration |

## Values that must come from Partner Center

Do not invent, guess, or reuse upstream values:

- Package Identity Name
- Publisher subject/CN
- Store ID and product ID
- Store association XML values
- signing relationship

This is an update to the already-published Screen Ink Master product. The
manifest must preserve the existing identity:

- Package Identity Name: `SHANKARLALYADAV.ScreenInkMaster`
- Publisher: `CN=E4C552B4-D211-47D3-A707-F7A651F279AE`
- Store ID: `9NLDWT91GR2K`

Do not commit `Package.StoreAssociation.xml`. It is intentionally ignored.
Never commit a `.pfx`, certificate password, account credential, OTP, tax/bank
document, government ID, or recovery code.

The publisher must personally perform login, OTP, identity verification,
agreements, payout/tax setup, and final submission.
