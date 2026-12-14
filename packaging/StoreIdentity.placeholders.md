# Store identity placeholders

Before submitting to the Microsoft Store, replace the placeholder values in
`packaging/Package.appxmanifest` with the values from Partner Center → your app →
**Product management** → **Product identity**:

| Manifest attribute | Partner Center field | Placeholder in this repo |
|---|---|---|
| `Package/Identity/@Name` | Package/Identity/Name | `SafeOpen.Placeholder` |
| `Package/Identity/@Publisher` | Package/Identity/Publisher | `CN=SafeOpen Test` (CI self-sign) / Store `CN={GUID}` |
| `Package/Properties/PublisherDisplayName` | Package/Properties/PublisherDisplayName | `SafeOpen Placeholder Publisher` |
| `DisplayName` / listing name | Reserved app name | `SafeOpen` |

## Subscription add-on Store IDs (PLACEHOLDERS)

| Code constant | Partner Center field | Placeholder in this repo |
|---|---|---|
| `StoreSubscriptionIds.MonthlySubscriptionStoreId` in `src/SafeOpen.App/Licensing/StoreSubscriptionIds.cs` | Monthly add-on **Store ID** | `PLACEHOLDER_SAFEOPEN_SUB_MONTHLY` |
| `StoreSubscriptionIds.YearlySubscriptionStoreId` | Yearly add-on **Store ID** | `PLACEHOLDER_SAFEOPEN_SUB_YEARLY` |
| `LicensePolicy.MonthlySubscriptionProductIdPlaceholder` / `YearlySubscriptionProductIdPlaceholder` in Core | same | same |

After you create the **monthly** and **yearly** subscription add-ons in Partner Center (see README **Pricing and subscription**), paste both Store IDs into `StoreSubscriptionIds`. Until then, packaged builds treat the add-ons as missing (Subscribe UI / expired) unless `SAFEOPEN_FAKE_LICENSE` is set for testing.

## Privacy policy URL (Store listing)

Use the GitHub Pages privacy policy once Pages is enabled for this repo:

`https://zigley.github.io/safeopen/privacy.html`

CI workflow [`.github/workflows/pages.yml`](../.github/workflows/pages.yml) deploys the `/docs` folder. If Pages is not enabled yet, turn it on under **Settings → Pages → Source: GitHub Actions**.

CI builds sign with a throwaway self-signed certificate whose subject is
`CN=SafeOpen Test`, which must match `Identity/@Publisher` for sideload installs.
Partner Center re-signs Store submissions with the Store certificate after you
upload packages that use the Store-assigned Publisher identity.

Do **not** commit real Partner Center Publisher CN values or any `.pfx` / private keys.
See: https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details
