# Product and accessibility review

[Four approved journeys](../../docs/approved-v0.2/00-prd.md#primary-user-journeys) · [Requirements](requirements.md) · [Browser obligations](browsers.md) · [Previous review](../076-interface-journeys/review.md)

FR-01–13/16/17/19/21 and NFR-05/08/09/11/12. None of the eight journey and provider combinations below has a completed human acceptance record in this review. The assessment has no qualified WCAG decision, actual speech observations, light and dark baseline approval or trained participant result. Maintain M09-A T017–T020 as open. These gaps are distinct from a failed observed user task.

## Journey review register

Use the same reviewed build and configuration across both providers. Retain each actual browser, OS, assistive technology, theme, viewport, role and outcome in the private observation. The table gives the minimum journey and provider allocation. It does not reduce the [required browser coverage](browsers.md).

| Approved journey | PostgreSql | SqlServer | Lead reviewers | Automated starting points |
| --- | --- | --- | --- | --- |
| Register a web application | Pending | Pending | Product, application administrator, UX | [ApplicationEditorBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/ApplicationEditorBrowserTests.cs) |
| Change access safely | Pending | Pending | Product, identity administrator, security | [ApplicationGrantBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/ApplicationGrantBrowserTests.cs) and [ApplicationAuthorityBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/ApplicationAuthorityBrowserTests.cs) |
| Recover an administrator account | Pending | Pending | Product, administrator, security | [SecurityBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/SecurityBrowserTests.cs) and [AdministratorPasskeyBrowserTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/AdministratorPasskeyBrowserTests.cs) |
| Investigate a configuration issue | Pending | Pending | Product, auditor, authorized administrator | [Health UI cases](../../src/frontend/IdentityPlatform.Admin.Ui/tooling/test-health.mjs), [AuditBrowserJourney](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/AuditBrowserJourney.cs) and [finding lifecycle](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/FindingLifecycleTests.cs) |

### Register a web application

Select a confidential web template. Check callback and scope errors, review grants and endpoints, save, verify one-time secret handling and integration placeholders. Have an auditor identify the creator without seeing a credential. Have the developer demonstrate sign-in and API access with that exact registration. Check the asymmetric option separately. Observe a denied redirect and missing PKCE, and confirm the public profile cannot receive a secret or use client credentials. Use the [timed exercise](../076-interface-journeys/timing.md) for the creation segment only. Start before activating Create application and stop on the focused Application created heading. Count corrections and delays. Require a trained participant, correct registration, unaided uninterrupted completion and a reliable unrounded interval of at most 300 seconds. Score safe handling separately. Keep unsuccessful, uncertain and interrupted attempts. Never repeat an uncertain submission without reconciliation.

### Change access safely

Ask the participant to explain what disablement or grant revocation changes before confirmation. Check the affected subject, cancellation, focus return and progress announcements. Revisit after a stale update or failure. Confirm the documented scope and enforcement window, including the distinction between a disabled user and a revoked grant. For [user disablement](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountDisablementHttpTests.cs) check new login denial and invalidated access. For single-grant revocation check the targeted grant and preserve unrelated access. In each case identify session, refresh and access-token effects, then verify new issuance and outage behavior. [M09-C T015](../078-capacity-evidence/verification.md) exercised warm issuers and [the paired rehearsal](../078-capacity-evidence/findings.md#authority-and-contention) recorded selected changes under light traffic. Require separate candidate evidence for these user and grant actions, including rejection by both warm Admin API instances within five seconds of commit under NFR-05, with an unaffected control. Explain the external offline bound of token lifetime plus clock skew. A UI confirmation alone cannot prove enforcement.

### Recover an administrator account

Use the [isolated administrator assessment](../../docs/operations/administrator-manual-assessment.md) and [results template](../../docs/operations/administrator-manual-results-template.md). The [handoff](../../docs/operations/administrator-manual-handoff.md) still needs an independent results reviewer. Start fresh for each bootstrap. Verify single use, restricted enrollment and the absence of a default password or public privileged enrollment. Observe a verified passkey and password with TOTP, fallback recovery, denied reuse, expired proof, recovery audit and last-administrator protection. Check native prompt cancellation, error announcement and keyboard return. Exclude secret values and speech transcripts containing credentials.

### Investigate a configuration issue

Begin at a known failed versioned rule. Have a read-only auditor trace the affected resource and compare recorded changes. Confirm a denied write. Switch to an authorized administrator, repair the configuration and follow reevaluation through resolution and history. Check empty, pending, stale and failed readings, table navigation, changed status and recovery focus. Preserve the fixed rule boundary. Separate UI and store checks leave the complete human path open.

## Decisions and evidence

- Product and design reviewers use the [visual worksheet](../076-interface-journeys/visual-review.md) across React and issuer Razor, including light, dark, compact, zoomed, long, empty, loading, error and sensitive states. Include both Scalar and Swagger UI in the [viewer review](operations.md). Record baseline approval or rejection with the actual affected surface.
- Accessibility reviewers use the [keyboard and screen reader procedure](../076-interface-journeys/keyboard.md). Record focus order, visible focus, headings, names, announcements, timing and recovery with real tools. Automated accessibility tree and axe results cannot establish speech quality.
- A qualified assessor uses the [WCAG worksheet](../076-interface-journeys/assessment.md) covering 55 Level A and AA criteria. Record applicability, rationale, observed state, issues and retest separately. Missing or inapplicable evidence never becomes a pass by default.
- Keep a restricted record per attempt with revision, configuration, provider, journey, environment, synthetic role, reviewer role, date, observation reference, outcome, severity, owner and retest. Cross-reference the product decision separately. Preserve blocked and failed attempts. Keep sensitive content, recordings and personal data out of this register. A timing result cannot clear an unsafe disclosure.
