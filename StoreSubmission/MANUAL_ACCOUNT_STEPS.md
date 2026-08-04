# Account-only steps that require the publisher

These steps cannot be performed by source-code automation because they require the publisher's Microsoft account, OTP, identity verification, legal acceptance, and possibly tax/bank details.

1. Sign in to Partner Center with the publisher's Microsoft account.
2. Complete or confirm the Windows developer account profile.
3. Open Apps & Games and select **New product → MSIX or PWA app**.
4. Check availability and reserve **Screen Ink Master**.
5. Start the submission draft.
6. In Visual Studio, associate the packaging project with the reserved product.
7. Run `StoreSubmission/BUILD_STORE_PACKAGE.ps1` from Developer PowerShell for VS 2022.
8. Upload the generated `.msixupload` in the Packages section.
9. Paste the fields from `STORE_LISTING_FINAL.md` and upload the new assets/screenshots.
10. Complete Pricing and availability, Properties, Age ratings, Packages, Store listings, and Submission options.
11. Paste `CERTIFICATION_NOTES.txt` into Notes for certification.
12. Submit for certification.

Never share passwords, OTPs, government-ID images, Partner Center recovery codes, bank details, tax documents, or private signing-certificate passwords with an AI or another person.
