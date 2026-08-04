# Partner Center values

Use the following values after signing in to the Windows Apps & Games dashboard.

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

Do not invent or manually reuse upstream values:

- Package identity name
- Publisher subject/CN
- Store ID and product ID
- Store association XML
- Signing relationship

After reserving the product, right-click `ScreenInkMaster.Package` in Visual Studio and select **Publish → Associate App with the Store**. Choose the reserved `Screen Ink Master` product. Commit the generated `Package.StoreAssociation.xml` only if you are comfortable keeping the non-secret Store identity metadata in the public repository; never commit a private `.pfx` or password.
