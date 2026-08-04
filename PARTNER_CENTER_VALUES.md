# Partner Center values

Use these values after signing in to the Windows Apps & Games dashboard.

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

## Values that must come from Partner Center

Do not invent, guess, or reuse upstream values:

- Package Identity Name
- Publisher subject/CN
- Store ID and product ID
- Store association XML values
- signing relationship

After reserving the product, open `ScreenInkMaster.sln` in Visual Studio 2022.
Right-click `ScreenInkMaster.Package`, choose
**Publish → Associate App with the Store**, and select the reserved
`Screen Ink Master` product.

Confirm that:

- `ScreenInkMaster.Package/Package.StoreAssociation.xml` exists locally,
- the manifest no longer contains `PartnerCenter.Placeholder`, and
- the manifest identity exactly matches Partner Center.

Do not commit `Package.StoreAssociation.xml`. It is intentionally ignored.
Never commit a `.pfx`, certificate password, account credential, OTP, tax/bank
document, government ID, or recovery code.

The publisher must personally perform login, OTP, identity verification,
agreements, payout/tax setup, name reservation, and final submission.
