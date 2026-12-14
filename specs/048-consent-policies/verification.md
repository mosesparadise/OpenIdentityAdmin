# Managed consent verification and operation

## Operator guide

Drain all old issuers before enabling this version. Run the one-shot Migrator with schema credentials once. PostgreSQL adds 20261214131734_RememberedConsent and SQL Server adds 20261214131759_RememberedConsent. Each adds one nullable column to ManagedLoginInteraction. Existing grants and existing interactions retain their previous semantics. Use matching application, worker and issuer versions. An old issuer cannot enforce the new permanent grant link. Both down migrations refuse to remove a populated link. Prefer a forward fix. Never clear links to force a downgrade.

**Allow sign-in** covers this request. **Allow and remember** saves approval for this account and the exact application policy across devices. Cancellation denies the current request. Neither cancellation nor one-time approval clears an earlier remembered choice. Revoke application grants through the existing administrator workflow. User-owned grant management is tracked in M06-C. New grants count against existing managed authorization capacity. UI verification for devices stays one-time.

The approved client can request login, consent, both, or neither. The managed profile always requires fresh password and app proof. A zero maximum age asks for one new login. A positive limit includes review time. The ID token includes numeric auth_time only for maximum-age requests. The private grant identifier has no public claim destination. Silent requests cannot use an account-page session or a remembered decision to skip authentication.

## Verification map

| Controls | Evidence |
| --- | --- |
| C01–C03 | ManagedDemandTests, ManagedProfileTests and ManagedFreshnessTests cover bounded native request handling, validated callbacks, no artifacts on silent denial, cache overlays, authentication time and expiry. |
| C04–C06 | ManagedRememberedTests exercises exact approval, additional scopes, forced consent, independent code families and current revocation. ApplicationScopeBrowserTests covers keyboard approval, cancellation, remembering and automatic continuation. |
| C06 | BrowserAuditMigrationTests and DeviceKeyUpgradeTests verify provider schema history and populated upgrade projections. |

## Review

Architecture review identified the unique authorization index and UserInfo lookup. Keep an independent code family for each login. Security review identified stale proof at Remember and an MFA form redirect across origins. Check age before saving approval and use the issuer's local continuation link. Test and accessibility review identified the need for real repeat browser coverage and preserved explicit decision labels.

## Regression evidence

[PR #219](https://github.com/mosesparadise/OpenIdentityAdmin/pull/219) · source `69c96dc1c7bc5ab2fb6ce98046aa091a7991f3a9`. Each linked suite completed with zero skipped cases. These results span two attempts and cannot satisfy the single-attempt coverage and acceptance gates.

| Provider | Persistence | Admission | Issuance | Application scopes in Chromium | Application scopes in WebKit |
| --- | --- | --- | --- | --- | --- |
| PostgreSQL | [44](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749622881) | [63](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749623459) | [50](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749623471) | [17](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749780987) | [17](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749781095) |
| SQL Server | [44](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749623181) | [63](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749623306) | [50](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749623477) | [17](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749780959) | [17](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151790939132) |

The upgrade test now runs current device cleanup after migration to the current schema. It checks the retained rows after downgrade and upgrade. The browser client closes a cancelled attempt only after verifying zero callbacks and exchanges. The cache test requires local rejection of extra fields, no change to the interaction observation and subsequent success with the original reference.

[Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/attempts/1) had three SQL Server image download timeouts. The independent WebKit sample received HTTP 503 on the second browser's approval. Both WebKit federation tests timed out looking for the management link after submitting the app code. These journeys passed in [attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/attempts/2) on the same source. Their intermittent causes remain unconfirmed. Attempt 2 encountered database image download failures, an HTTP 403 fetching a package index and a PostgreSQL WebKit clone sample startup timeout before sign-in. No test, timeout or coverage requirement was relaxed.

Local checks used .NET SDK 10.0.405, locked restore, focused administrator and persistence tests and the admin UI's npm build, check and test commands. Isolated checks passed for managed freshness, scope expansion, forced review, revocation, cache binding and Chromium scope journeys on both providers. Earlier local attempts had startup, request and token timing failures. Local WebKit ran the PostgreSQL federation journey successfully. SQL Server startup and the PostgreSQL browser token exchange blocked other local WebKit evidence. Use the hosted links for browser results.

## Theme regression

The [SQL Server WebKit security journey](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49308067820/job/151718623209) measured 1.04 to 1 contrast at 320 pixels in dark mode. The theme label and select had lost their inherited palette, font and color scheme while the document retained them. This matches the [earlier PostgreSQL observation](../023-scope-audience-catalogue/consent-acceptance.md). The browser trigger remains unknown.

Both issuer controls now receive the canonical palette and font directly. The security test runs the original axe check first, then clears inherited values on each parent separately and restores them before entering a code. Independent review identified the need to isolate the select from its label. A local Chromium probe failed with the old CSS in light, dark and system modes and passed with the fix. Removing only the select's direct palette failed in all three modes. Both browser form policy tests and the HTTP checks pin the new stylesheet digest independently. [All five SQL Server WebKit security cases passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49316798452/job/151749781293).
