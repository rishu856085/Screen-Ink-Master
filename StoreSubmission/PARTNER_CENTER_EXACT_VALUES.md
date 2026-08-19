# Partner Center exact values

The canonical values are also recorded in `../PARTNER_CENTER_VALUES.md`.

| Field | Value |
|---|---|
| Product type | MSIX or PWA app |
| Product name | Screen Ink Master |
| Store ID | 9NLDWT91GR2K |
| Publisher display name | SHANKAR LAL YADAV |
| Package Identity Name | SHANKARLALYADAV.ScreenInkMaster |
| Publisher subject/CN | CN=E4C552B4-D211-47D3-A707-F7A651F279AE |
| Default language | English (United States) / en-US |
| Category | Productivity |
| Architecture | x86 |
| Version | 1.2.0.0 |
| Base price | Free |
| Free trial | No free trial |
| Subscription | None |
| Add-ons | None |
| Support email | shakarlalyadav2525@gmail.com |
| Source URL | https://github.com/rishu856085/Screen-Ink-Master |
| Privacy URL | https://github.com/rishu856085/Screen-Ink-Master/blob/main/PRIVACY.md |
| Login required | No |
| Microsoft Office required | No; optional for PowerPoint integration |
| Visibility | Public audience |
| Discoverability | Available and discoverable in the Microsoft Store |
| Markets | All available markets unless a legal/policy exclusion is required |

## Existing Store association

Screen Ink Master is already an existing published Store product. Do not create a
new product and do not reserve the name again for this update.

The manifest must preserve:
- Package Identity Name: `SHANKARLALYADAV.ScreenInkMaster`
- Publisher subject/CN: `CN=E4C552B4-D211-47D3-A707-F7A651F279AE`
- Store ID: `9NLDWT91GR2K`

`ScreenInkMaster.Package/Package.StoreAssociation.xml` may be required locally by
Visual Studio/MSBuild to create the associated Store upload package. Keep that
file local and untracked.

Do not commit `Package.StoreAssociation.xml`.
Do not commit a `.pfx`, `.p12`, `.cer`, `.snk`, certificate password, account
credential, OTP, KYC file, bank/tax file, or recovery code.

The publisher personally performs Microsoft login and the final Partner Center
submission.

## Partner Center-assigned values

These values must match the associated product in Partner Center and must never be
invented or copied from the upstream application:

- Package Identity Name
- Publisher subject/CN
- Store ID and product ID
- Store association identity values
- signing relationship
