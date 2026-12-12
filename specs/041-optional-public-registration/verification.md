# Public registration operations and verification

## Enablement

Public registration defaults to off. Use a single canonical HTTPS issuer. The issuer needs administrator protocol configuration and `AccountRecovery:Enabled=true`. The worker needs [recovery mail delivery](../036-ordinary-account-recovery/verification.md) with `RecoveryMail:Enabled=true` and the same canonical issuer as `RecoveryMail:Issuer`.

Provision a dedicated random 32-byte secret as Base64 in `PublicRegistration:Key` through the secret store. Share that registration secret across issuer replicas and mail workers. Use distinct keys for registration and recovery. Set `PublicRegistration:Enabled=true` on each participating process and restart with the new settings. Start the mail workers first. Verify delivery to a controlled recipient. Configuration is local to each process. Mismatched keys or issuer URLs prevent delivery.

On the issuer, open `/account/sign-in` and choose **Create an account**. Only an address unused by every existing account qualifies. The recipient enters the emailed code at `/account/register/complete`, chooses a username and password, then signs in separately. Direct a person with a pre-created account to their administrator. Existing-account recovery has its own proof and account checks.

## Limits and shutdown

A database admits up to 30 registration requests and 120 completions in separate 60-second windows across issuer replicas. The queue holds at most 4,096 requests. One live request per normalized mailbox coalesces repeats. The code expires 15 minutes after the original request. Delivery can try four times, with a 45-second lease per attempt. Relay errors can lead to duplicate copies of the same code. A successful creation removes the pending work in its transaction.

To suspend public registration, disable the switch and restart all issuer and mail worker replicas. Drain in-flight work. Keep the worker running for cleanup. The worker removes expired requests in batches of 64 and polls every minute, even while registration is disabled. A code delivered before shutdown can still be used if registration resumes before its original expiry with the same key. To retire all outstanding codes before re-enabling or rotating the key, wait for expiry and verify the queue is empty. Downgrade requires an empty queue.

## Verification scope

[Acceptance criteria](spec.md#success-criteria) · [Delivery tasks](tasks.md) · [Implementation plan](plan.md)

The Accounts tests use synthetic identities, independent issuer instances, a loopback SMTP receiver and disposable PostgreSQL and SQL Server databases. The browser tests cover keyboard submission, correction in a separate browser, light and dark forms, accessibility and explicit sign-in. Human screen-reader and release visual approval are separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md).

## Regression coverage

| Controls | Executable evidence |
| --- | --- |
| REG-01/02 | [Worker configuration](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/RecoveryMailConfigurationTests.cs) checks opt-in, distinct decoded keys and issuer and expiry binding. [Issuer startup](../../tests/backend/IdentityPlatform.Host.Tests/Features/LocalDemo/LocalDemoIssuerTests.cs) checks the production switch and route availability. |
| REG-02/03/04 | [Registration HTTP](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/RegistrationHttpTests.cs) uses real forms, two issuers, a controlled relay and audit faults. It exercises late address assignment, the expiry boundary, replay, credential correction, sign-in and concurrent redemption. |
| REG-03/05 | [Boundary tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/RegistrationBoundaryTests.cs) race separately proven recipients for a normalized name, then verify correction, account isolation, the last queue slot and the delivery attempt ceiling. |
| REG-04 | [Worker retention](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountDeletionWorkerTests.cs) distinguishes expired and live requests. [Provider upgrades](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/DeviceKeyUpgradeTests.cs) exercise the schema and protected downgrade. |
| REG-01/06 | [Browser journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/RegistrationBrowserTests.cs) checks independent visitor and recipient contexts, 320-pixel reflow, announced errors, keyboard focus, automated accessibility and explicit sign-in. |

## Review and local verification

Architecture review identified a race with mail acknowledgement and expiry cleanup. Consumption now matches immutable challenge fields inside the creation transaction. A concurrent delivery update cannot invalidate proof. Test review added a changed proof suffix, different usernames in the same-code race, an exact issuer page in the mail body and production startup checks. Security review led to worker rejection of reused recovery key bytes and the same public acknowledgement during a request audit failure. A fixed warning reports the failure without including the email, proof or exception.

With .NET SDK 10.0.405, the host test assembly passed all 2,478 tests. Six selected migration tests passed on PostgreSQL and SQL Server. The first SQL Server Chromium run timed out awaiting validation. The journey now observes the response before pressing Enter, requires a successful form response and then checks the expected content and focus. Both providers passed in Chromium and WebKit over HTTPS. Local WebKit used the WPE bundle and private test trust with host dependency discovery disabled. Hosted verification uses the standard browser environment.

The administrator test executable ran with `--pre-enumerate-theories on` and class filters for `RegistrationHttpTests`, `RegistrationBoundaryTests` and `RegistrationBrowserTests`. All six HTTP cases, four boundary cases and four browser runs passed. The complete native discovery matched all 3,215 administrator identities. The 96 selection checks, 16 browser story checks and code-quality check passed.

## Hosted acceptance

[PR #204](https://github.com/mosesparadise/OpenIdentityAdmin/pull/204) merged as `c41a8c03798a` on 12 December 2026. All 149 jobs passed on `b7e534905a68`. The merged tree matches the verified revision. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150667793623)

| Database | Persistence | Accounts | Chromium | WebKit |
| --- | --- | --- | --- | --- |
| PostgreSQL | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655401422) | [89 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655401409) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655460379) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655460470) |
| SQL Server | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655401129) | [89 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655401360) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655460432) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655460505) |

The Accounts suites included the five registration HTTP and boundary cases on each provider. Each browser job exercised account creation and separate sign-in. No cases in these suites were skipped. Human screen-reader and release visual approval remain separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md).

The contract checks passed for [core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655459969), [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655460002) and [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655459943). The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150666820710) verified all 120 required inputs. All 17 modules met the existing floors of 90% line coverage and 80% branch coverage.

The [initial run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48927459431) stopped both historical migration builds on GHSA-fq9x-gv3c-8fxr. The [owner-approved exception](../../docs/approval.md) applies only to Microsoft.Extensions.Identity.Core 10.0.12 in the frozen fixture through 8 January 2027 UTC. Both successful builds retained the warning. Independent review confirmed the scope and expiry. All 24 tests in `python3 scripts/test_supply_chain.py` passed locally, including rejection of the same advisory in an active project. The [active dependency checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48981549470/job/150655400504) passed.
