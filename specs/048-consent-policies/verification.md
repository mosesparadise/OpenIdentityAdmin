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

## Verification reliability · C07

[Run 975](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49338782269) passed all eight managed consent and application browser groups. Four SQL Server pulls timed out before test execution. The PostgreSQL Chromium sample exceeded its startup deadline. The PostgreSQL WebKit clone sample reached the client callback and received HTTP 400. OpenIddict authentication failed before local session publication. The old diagnostic reported Other, which leaves the cause unresolved.

- `scripts/test_prepare_native_image.py` initially exercised the same SQL Server digest on both attempts. A Docker CLI timeout at 150 seconds permitted one more pull within the original 300 seconds. Other errors stop immediately. PostgreSQL keeps its single pull. An independent repository digest check is mandatory after success. Stopping the CLI cannot guarantee the daemon stopped its transfer immediately.
- The six demo and sample jobs build the sample client stage from the repository Dockerfile before running Aspire. This populates the runner's build cache for the shared locked publishes and runtime base. Aspire still builds its graph, starts the real containers and checks service health. Cold build failures now have a separate workflow step.
- `SampleNativeSignInTests` covers an empty HTTP 503 at the token endpoint. `SampleCallbackReports` and `SampleCallbackLog` check exact OpenIddict classifications and reject additional logging fields. The original failure cannot be classified retroactively.

Local SDK 10.0.405 build and all seven `SampleNativeSignInTests` passed with zero skips. An empty HTTP 503 produced the fixed RemoteHttpError category, one token request and no session cookie. The ten image controls and the supply chain, browser archive, CI scope, AppHost selection, evidence and code quality checks passed. The Docker warm-up and full acceptance require hosted verification.

[Run 976](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49360872754) completed all six demo builds and all four sample suites successfully. The same SQL Server layer still stalled on three runners after both pulls. Other failures included grant authority checks and browser timeouts in enrollment and retirement. Concurrent browser jobs reached 36. To reduce simultaneous downloads, the verification matrix now runs at most 16 jobs at a time and the browser matrix at most 12. This scheduling change preserves all matrix entries, per-job budgets and coverage requirements. The effect of concurrency on the earlier failures is unproven.

All 2,500 local Host tests passed with `--parallel none`. The earlier parallel run failed two cases in native error injection and the pilot rate window. The [hosted unit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49360872754/job/151907461995) passed with normal parallelism.

[Run 977](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49368661869) still lost the [administrator](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49368661869/job/151935600930) and [critical](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49368661869/job/151935600964) mutation jobs during acquisition. Both SQL Server pulls exhausted the split window. A CLI timeout alone cannot distinguish a stalled transfer from a slow transfer.

The digest-verified SQL Server manifest contains a 502,095,731-byte compressed layer. One uninterrupted 720-second pull allows roughly ten minutes for that layer at 0.84 MB/s plus time for extraction and other layers. This replaces the split window. PostgreSQL retains its single 300-second pull. Both providers require a separate 15-second digest inspection. Pull failures stop the job. All setup time counts against the existing job limit, so a slow download can still exhaust the time available for tests.

Independent review confirmed the unchanged digest checks and highlighted the remaining job limit. In run 976, 18 of 27 successful SQL Server jobs with 20-minute limits spent more than 465 seconds outside preparation. A pull using all 720 seconds plus 15 seconds for inspection would leave only 465 seconds. Local Docker checks passed against cached images on both providers. The ten preparation controls and the supply chain, browser archive, CI scope, AppHost selection, evidence, browser matrix and code quality checks also passed. Hosted cold downloads remain the decisive check.

In [run 978](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49372195127), SQL Server acquisition succeeded after 426 seconds for standard Chromium and 254 seconds for the Chromium retirement group. Both exceeded the previous per-attempt limit.

## Scheduled cleanup · C08

The [SQL Server WebKit sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49372195127/job/151948250271) received a redirect after consent and HTTP 503 from authorization in the independent browser. There was no callback. The hosted diagnostic cannot identify the database state at that moment.

The old cleanup predicate treated every consumed MFA challenge as immediately disposable. A regression that ran issuer maintenance after approval and before code issuance failed on PostgreSQL and SQL Server. A fresh database query found the exact proof missing in both cases. Issuance and UserInfo still require that record. An older issuer running cleanup can reproduce the loss even if the request goes to a new replica.

Cleanup now uses the same eligibility query for backlog telemetry, candidate selection and locked deletion. Independent review identified the separate device deadline and the need to observe pending consent and exact expiry. The [operations guide](../../docs/operations/administrator-accounts.md) describes the retained rows and unchanged capacity. Existing authority checks still reject absent, expired or revoked proof.

With SDK 10.0.405 the single-worker build succeeded with zero warnings after a parallel MSBuild worker exited early. All six focused cases passed locally with zero skips. Each of these ran on PostgreSQL and SQL Server.

- `ManagedConsentHttpTests.Given_EmailConsentWithoutCurrentEmail` runs maintenance during review, after approval, after code issuance and before the real UserInfo request. The proof survives until one second before expiry and is removed at equality.
- `PublicDeviceJourneyTests` runs maintenance after browser expiry and requires successful polling, UserInfo and replay rejection. It checks the stored proof just before the latest possible access-token expiry and its deletion at equality. The final check concerns retained metadata only.
- `CleanupTests` checks ordinary reclamation, bounded batches and unrelated live evidence.

Independent review found no blocking issue in the final eligibility query or provider cases. Managed application selection, administrator selection, mutation controls and code quality passed locally.

## Hosted acceptance

[PR #219](https://github.com/mosesparadise/OpenIdentityAdmin/pull/219) merged as `1063fb2` on 14 December 2026. [Verify foundation](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/attempts/1) passed all 149 jobs on the first attempt for final head `d0b389b01afb4ed5d3fd95b569dcb8dbfc96024e`. Git confirmed that the merged tree matched the tested revision. All 134 database image preparations passed.

| Provider | Ceremony cleanup | Admission | Issuance | Disclosure | Consent in Chromium | Consent in WebKit |
| --- | --- | --- | --- | --- | --- | --- |
| PostgreSQL | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969104821) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969108366) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969108063) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969121335) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969246781) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969254358) |
| SQL Server | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969105400) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969108564) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969108464) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969108389) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969250622) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969258081) |

All four sample suites passed, including the [SQL Server WebKit sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969101216). The [unit suite](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/151969101280), [per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/152014370589) and [final acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49378022752/job/152016329777) passed on this same attempt. Trusted first-party and external preapproval policy remain outside this delivery, as does personal grant management.
