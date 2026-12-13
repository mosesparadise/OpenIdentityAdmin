# Administrator passkeys

[Requirements](spec.md) · [Plan](plan.md) · [Tasks](tasks.md)

## For administrators

1. Sign in at `/account/administrator/login` with your password and authenticator app. Keep your recovery codes somewhere separate from the device. A passkey is optional.
2. Open **Manage passkey** from `/account/administrator/security`. Confirm your current password and enter a fresh app code. Choose **Add passkey** and complete the device prompt. Use a device or security key that supports discoverable credentials and user verification. Wait for the issuer to confirm the change. You will be signed out.
3. Start a new sign-in from the administrator application or the issuer. Choose **Sign in with a passkey**, then **Continue with a passkey**. Verify with the device. Each explicit application sign-in requires fresh proof. If you cancel or the browser lacks support, choose **Use your password instead**. Your password and app still work without JavaScript. If the application request expires, restart from the application.
4. To change the key, return to **Manage passkey** at `/account/administrator/security/passkeys`. Enter your password and an unused app code. Choose **Replace passkey** and register a different key, or expand **Remove passkey** and confirm removal. A failed replacement leaves the previous key active.

One administrator account can have one registered passkey. A credential provider may sync copies to several devices. A successful replacement or removal withdraws every copy from issuer use. Delete unwanted device entries separately. If the issuer response was lost, sign in with your password and app to check the current registration before deleting anything.

Adding, replacing or removing the key ends existing administrator issuer sessions and invalidates pending sign-ins. The app and recovery codes remain usable. An open application may still display an old page until it checks the session. Protected API access and refresh require a current source session. A passkey grants no additional permissions and does not replace separate action confirmations.

If you lose a passkey, use your password and app to replace or remove it. **Recovering or replacing the administrator authenticator app also retires the administrator passkey.** Register a new passkey after signing in with the new app. Regenerating recovery codes invalidates pending proof and keeps the key. A recovery code alone cannot register a key. There is no override for [loss of all credentials](../../docs/operations/credential-loss.md#administrators). [Ordinary accounts](../044-ordinary-passkeys/verification.md) have a separate recovery policy.

## Operating the issuer

Use the canonical HTTPS issuer with its trusted TLS certificate. The relying party ID is the configured DNS hostname. Origin checks include any non-default port. Forward only the trusted public authority. Alternate hostnames, IP-based relying party IDs and embedded pages are unsupported. Changing the issuer hostname can strand credentials.

1. Back up the platform database and durable data protection key ring consistently. Keep the same keys and synchronized UTC on all replicas. Isolate any host with a drifting clock. A challenge lasts at most five minutes. A fresh challenge cannot extend an application request. A successful assertion or account change invalidates older challenges, including those from devices without signature counters.
2. Quiesce old hosts. Apply the matching platform migration with the existing migrator, `20261213010708_AdministratorPasskeys` for PostgreSQL or `20261213010713_AdministratorPasskeys` for SQL Server. Upgrade the issuer, administrator BFF and API together before taking traffic. Verify both sign-in methods and fresh application access.
3. Preserve the native public key, protected `AdministratorPasskey` binding, revocation cutoff, session history and key ring together. Investigate inconsistent records or unreadable keys. Never edit them independently. Roll forward after enrollment. Downgrade is blocked while any binding or passkey session remains, including revoked sessions. Keep device responses, credentials, personal information, cookies and browser traces out of diagnostic reports.

The issuer records device verification as the authentication time for a passkey session. It reports `pop` and `mfa` in the ID token. Password and app sessions retain `pwd` and `otp`. Code exchange verifies the actual method pair and original timestamps. The administrator application continues to keep tokens on the server.

## Review and regression evidence

| Controls | Verification |
| --- | --- |
| AP-01 and AP-03 | [HTTPS tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AdministratorPasskeyHttpTests.cs) exercise fresh proofs, mixed forms, cross-session submission, audit rollback, peer revocation, replacement, removal and stale proof after app or code changes. |
| AP-02 | The same suite submits signed responses from a zero-counter device to two issuer replicas. Exactly one session and one success audit may commit. It checks origin, RP ID, user verification, framing, expiry, substituted application requests, lockout and anonymous denials. [Issuer claims](../../tests/backend/IdentityPlatform.Host.Tests/Features/ProtocolStorage/AdministratorPrincipalTests.cs) and [BFF identity checks](../../tests/backend/IdentityPlatform.Host.Tests/Features/BrowserSessions/BrowserSessionIdentityTests.cs) cover method and timestamp validation. |
| AP-04 | [Browser tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/AdministratorPasskeyBrowserTests.cs) cover the application callback, fallback without JavaScript, keyboard use, themes, automated accessibility and 320-pixel reflow. Chromium uses a virtual CTAP2 authenticator for enrollment, cancellation and sign-in. WebKit checks the fallback. [Provider upgrades](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/DeviceKeyUpgradeTests.cs) check both physical session constraints and downgrade guards. |

Architecture review led to method and source-session checks across issuance and API admission. Security review extended replay invalidation to app, recovery and account state changes. [Governance checks](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Governance/Commands/RevocationTests.cs) verify that unreadable passkey data cannot block suspension or disablement. Experience review clarified expired requests, error announcements and return links. Test review added intent and session substitution cases, the exact expiry boundary, durable results from competing assertions and schema checks across both providers.

Physical device testing, human screen-reader checks and release visual review remain separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md). These results make no certification claim.

## Local verification

The local run used .NET SDK 10.0.405 with locked dependencies, Playwright 1.63.0, Chromium headless shell 1243 and WebKit 2359. The database fixtures used disposable PostgreSQL and SQL Server instances. Run the following from the repository root with the [test prerequisites](../../README.md) in place.

| Command or test selection | Result |
| --- | --- |
| `dotnet tool restore` and `dotnet restore --locked-mode` | Succeeded |
| `python3 scripts/check-static-analysis.py` | Full solution built with zero warnings or errors. Formatting, import and code quality checks passed. |
| `dotnet tests/backend/IdentityPlatform.Host.Tests/bin/Debug/net10.0/IdentityPlatform.Host.Tests.dll --report-trx` | 2,489 passed |
| Persistence test assembly with `--filter "FullyQualifiedName~DeviceKeyUpgradeTests\|FullyQualifiedName~BrowserAuditMigrationTests"` | 6 passed |
| Administrator test assembly with `--filter "FullyQualifiedName~AdministratorPasskeyHttpTests\|FullyQualifiedName~Governance.Commands.RevocationTests"` | 10 passed |
| Administrator test assembly with `--filter "FullyQualifiedName~PasskeyBrowserTests"` for each `IDENTITY_TEST_BROWSER` | 4 passed in Chromium and 4 in WebKit |
| Administrator discovery with `--pre-enumerate-theories on --list-tests json` and native inventory validation | All 3,253 cases matched |
| `python3 -m unittest discover -s scripts -p 'test*selection.py'`, `python3 scripts/test_administrator_browser_stories.py` and `python3 scripts/test_ci_scope.py` | 96 selection, 16 browser story and 8 scope checks passed |

Earlier SQL Server runs exposed a collation mismatch between native and administrator identifiers. Lookup now resolves the native owner before checking the administrator binding. The account lock and credential verification still govern sign-in. Local parallel runs also encountered fixture startup failures and Chromium timeouts. The browser tests now check protected form redirects directly and use an unused app code valid through a counter rollover. The final browser runs were serial, with all cases required and no authentication retries. No test in the listed final runs was skipped.

## Earlier hosted attempt

The [first SQL Server WebKit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49051916386/job/150882859892) on `80b5095d00b7` passed 14 of 15 account cases, including administrator passkeys. The keyboard enrollment test timed out awaiting the security page after app verification in the 1280-pixel light theme. A database health check took 13 seconds and was cancelled. The cause of the browser timeout remains unconfirmed.

The same 15 cases and a separate selection of all five enrollment cases passed locally on SQL Server with WebKit. The [hosted repeat](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49051916386/job/150893506839) passed all 15. The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49051916386/job/150896132712) correctly rejected input from different workflow attempts. These results are diagnostic only.

The enrollment check now waits for the app form to load, uses an unused code valid across a counter rollover, checks that the issuer redirected the verification POST and confirms the code remained valid throughout the request. It still requires the exact security page and automated accessibility checks. The test submits once. The original timeouts, evidence requirements and coverage policy remain in force.

## Hosted acceptance

[PR #214](https://github.com/mosesparadise/OpenIdentityAdmin/pull/214) merged as `f55a366249bc` on 13 December 2026. The [second attempt](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/attempts/2) ran the full workflow on `5b5d2347c99d`. All 149 jobs passed together. The squash merge preserved the verified tree. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150926838745)

| Database | Persistence | Accounts | Chromium | WebKit |
| --- | --- | --- | --- | --- |
| PostgreSQL | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913022265) | [104 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913022472) | [15 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151676) | [15 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151800) |
| SQL Server | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913022270) | [104 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913022447) | [15 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151744) | [15 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151807) |

No cases in these suites were skipped. Chromium used a virtual authenticator. Both engines exercised the password and app fallback. Contract checks passed for [core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151072), [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151113) and [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913151129). The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150925896227) verified all 120 required inputs and all 17 module floors.

### Sample consent follow-up

The [first PostgreSQL WebKit sample job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150897875920) received HTTP 503 on the cloned application's consent submission after password and app verification succeeded. The other sample case and all four account browser groups passed. This resembles the [earlier sample observation](../026-managed-client-profiles/verification.md). The cause remains unconfirmed.

Both sample scenarios passed independently on local PostgreSQL with WebKit and `dotnet coverage collect`. Docker could not restore packages with the local build container's certificate store. The local check used the locked Release builds published on the host, the existing runtime container stages and test-only loopback resolution for the five demo hostnames. The demo services used their internal network for those names. These local results are diagnostic only. The [accepted sample job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49056514634/job/150913022296) used the repository's unchanged hosted build. The full rerun kept all required checks and coverage inputs in the same attempt.
