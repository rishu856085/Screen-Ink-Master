# Partner Center exact values

The canonical values are also recorded in `../PARTNER_CENTER_VALUES.md`.

| Field | Value |
|---|---|
| Product type | MSIX or PWA app |
| Product name | Screen Ink Master |
| Publisher display name | Shankar Lal Yadav |
| Default language | English (United States) / en-US |
| Category | Productivity |
| Architecture | x86 |
| Version | 1.0.0.0 |
| Pricing model | Paid |
| Free trial | Time-limited, 15 days, full features |
| Suggested India launch price | Nearest available tier to INR 199 |
| Support email | shakarlalyadav2525@gmail.com |
| Source URL | https://github.com/rishu856085/Screen-Ink-Master |
| Privacy URL | https://github.com/rishu856085/Screen-Ink-Master/blob/main/PRIVACY.md |
| Login required | No |
| Microsoft Office required | No; optional for PowerPoint integration |

## Partner Center-assigned values

These values must be obtained from the actual reserved product and must never be
invented or copied from the upstream application:

- Package Identity Name
- Publisher subject/CN
- Store ID and product ID
- Store association identity values
- signing relationship

Associate `ScreenInkMaster.Package` through Visual Studio 2022 using
**Publish → Associate App with the Store**.

After association:

- verify `ScreenInkMaster.Package/Package.StoreAssociation.xml` exists locally,
- verify `PartnerCenter.Placeholder` and `CN=PartnerCenterPlaceholder` are gone,
- compare the manifest identity directly with Partner Center.

Do not commit `Package.StoreAssociation.xml`.
Do not commit a `.pfx`, `.p12`, `.cer`, `.snk`, certificate password, account
credential, OTP, KYC file, bank/tax file, or recovery code.

The publisher personally performs Microsoft login, identity verification,
agreements, payment/tax setup, reservation, and final submission.
