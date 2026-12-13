# Ordinary passkeys

[Requirements](spec.md) · [Plan](plan.md) · [Tasks](tasks.md)

## For account holders

1. Sign in at `/account`. If you have no authenticator app yet, follow [authenticator setup](../043-ordinary-authenticators/verification.md#account-holder-journeys) and save your recovery codes away from your device.
2. Open **Manage passkey**. Confirm your password and a fresh app code, choose **Add passkey** and follow your device prompt. Use a device or security key that supports discoverable credentials and user verification. The issuer confirms the change and signs you out.
3. Choose **Sign in with a passkey**, then **Continue with a passkey**. Verify locally with the device. The account session lasts 15 minutes and gives no application or administrator access.
4. **Replace passkey** installs a new credential and withdraws the old one together. Use a different supported authenticator. To stop passkey sign-in, expand **Remove passkey**, review the effect and confirm removal with your password and a fresh app code. Remove unused copies from your device or password manager separately.

The issuer accepts one registered passkey per ordinary account. A provider may sync that credential to several devices. Replacing or removing it affects every copy. These changes end issuer sessions and pending sign-ins. They retain existing app recovery codes and application grants. Completing a password reset still revokes grants and revocable tokens, preserves enrolled factors and invalidates outstanding sign-in challenges.

If the prompt is cancelled or your browser lacks WebAuthn JSON support, choose **Use your password instead**. Your password and app still work without JavaScript. Losing the passkey alone does not require administrator intervention. If you lose both the passkey and the app on the same device, [recover the app](../043-ordinary-authenticators/verification.md#account-holder-journeys) and then remove or replace the passkey. Changing the app alone leaves the passkey active. If every credential is lost, [contact support for containment guidance](../../docs/operations/credential-loss.md#contain-risk-and-close-the-case). There is no email-only override.

Device storage and issuer storage are independent. Only the issuer success page confirms the change. If the response was lost, check the account with password and app before deleting device copies. A failed enrollment can leave an unused entry in the device manager.

## Operating the issuer

Use the existing [ordinary issuer account settings](../040-ordinary-issuer-session/verification.md), the canonical DNS hostname over HTTPS, a trusted TLS certificate and the durable protected key ring. The exact browser origin includes a non-default port. The RP ID is the configured issuer hostname. Forward only the trusted public authority. Other origins, frames, host aliases and an IP-based RP ID are unsupported. A hostname change can strand existing credentials. Keep password plus app access available.

Upgrade every replica before enrollment. Earlier issuers cannot read the extended protected record and can interrupt access. Roll forward with compatible binaries and keys. Maintain synchronized UTC across all replicas. Isolate an issuer that drifts or moves backward. A challenge lasts five minutes and must be newer than the last committed sign-in with a passkey or credential change. Clock skew can reject fresh proof or distort the ordering of concurrent changes.

Back up and restore the native passkey table, protected ordinary factor records and key ring consistently. The native row holds the public key. The protected factor record binds its fingerprint and replay cutoff. Do not edit the two records independently. Preserve the original keys across rotations and investigate any mismatch before enabling access. No migration or management API change is required. Keep device responses, form state, personal information and browser traces out of diagnostic reports.

## Review and regression evidence

| Controls | Verification |
| --- | --- |
| PK-01 and PK-03 | [Provider tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinaryPasskeyHttpTests.cs) use [signed synthetic credentials](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/PasskeyDevice.cs) and real HTTPS forms. Check password and app proof, failed verification, expiry, antiforgery, readback, audit rollback, replacement, removal and password reset. |
| PK-02 | A zero-counter device signs for independent issuer replicas. The same response can open only one session. Check exact origin, RP ID, user verification, embedded requests, changed challenges, current lockout, session counts and audits. |
| PK-04 | [Host checks](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/OrdinarySessionPageTests.cs) cover unsafe routing, form ambiguity and clock rollback. [Browser checks](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/OrdinaryPasskeyBrowserTests.cs) exercise keyboard navigation, themes, 320-pixel reflow, automated accessibility and no-script fallback. Chromium uses a virtual CTAP2 authenticator. WebKit covers the manual route. |

Architecture review prompted independent readback of the native subject, key and counter before commit, a 900-byte credential ID ceiling for both providers to respect SQL Server's clustered key limit, and a version marker that protects passkey bindings from older writers. Security review prompted a monotonic replay cutoff even during a backward clock step and a hashed session binding for protection purposes. Test review added durable race counts, lockout, failed device verification and cancellation focus checks.

Physical device and platform-specific WebAuthn evaluation, human screen-reader testing and release visual review remain separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md). These results make no certification claim.

## Local verification

Using .NET SDK 10.0.405, locked restore and analyzer builds for the host and administrator test projects completed without warnings. The host executable passed all 2,485 tests. Native discovery with `--pre-enumerate-theories on --list-tests json` matched 3,245 administrator test identities. All 96 selection, 16 browser story and eight scope checks passed. The repository code-quality check, AI instruction validation and assurance snapshot integrity checks passed.

The administrator executable with `--pre-enumerate-theories on` and the `OrdinaryPasskeyHttpTests` and `OrdinaryPasskeyBrowserTests` class filters exercised PostgreSQL and SQL Server over HTTPS. Both providers passed the four HTTP scenarios and the two browser runs with no skips. Local WebKit used the private test trust bundle and engine libraries with host dependency discovery disabled.

### Public-client browser observation

The [first SQL Server Chromium Applications job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49036379911/job/150832204570) stopped in `PublicBrowserSignIn` while waiting for the registered callback after consent. The issuer recorded an authorization redirect. The original observation could not establish whether the callback document reached the browser. The passkey script returns immediately on that consent page because it has no passkey form. The unchanged case passed locally in Chromium on both providers. The cause of the hosted timeout remains unconfirmed.

The [public-client test](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/PublicBrowserSignIn.cs) now starts its exact callback wait before the single consent click and checks for a successful top-level callback response. Failure diagnostics report only known route categories and HTTP statuses. The original callback correlation, PKCE, token, UserInfo and durable issuance checks remain required. Neither the browser deadlines nor the issuer changed. The strengthened case passed locally on both providers in Chromium and WebKit. The revised [SQL Server Chromium Applications job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843181436) passed all 27 cases with no skips. The original run is excluded from acceptance.

## Hosted acceptance

[PR #212](https://github.com/mosesparadise/OpenIdentityAdmin/pull/212) merged as `5ae528c3db98` on 13 December 2026. All 149 jobs passed on `73d1c7f3580b`. The squash merge preserved the verified tree. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150856699960)

| Database | Persistence | Accounts | Chromium | WebKit |
| --- | --- | --- | --- | --- |
| PostgreSQL | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843136229) | [101 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843136214) | [14 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843181374) | [14 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843181387) |
| SQL Server | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843136260) | [101 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843136465) | [14 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843181378) | [14 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843181447) |

No cases in these suites were skipped. Chromium used a virtual authenticator. Both engines exercised the password and app fallback. Contract checks passed for [core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843180841), [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843180818) and [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150843180778). The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49039717507/job/150854154611) verified all 120 required inputs and all 17 module floors.
