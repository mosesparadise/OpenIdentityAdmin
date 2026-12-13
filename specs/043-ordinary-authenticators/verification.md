# Ordinary authenticator apps and recovery codes

[Requirements](spec.md) · [Plan](plan.md) · [Delivery register](tasks.md)

## Operator guide

These pages are part of [ordinary issuer accounts](../040-ordinary-issuer-session/verification.md). They use the same account enablement, HTTPS authority, administrator protocol prerequisites and durable protected Data Protection ring. Registration and self-service reset remain independent. No additional secret, database migration, third-party QR service or outbound delivery is needed for the authenticator itself. Roll out the new issuer version to every replica before enrolling users. Older binaries reject enrolled owners. A rollback can interrupt access for these users. Restore service with a compatible issuer and the original keys.

Keep UTC synchronized on every issuer and device. The native Identity authenticator uses real UTC. Use a supported authenticator with six-digit, 30-second time-based codes. Session and setup deadlines use issuer time. Protect database backups and key-ring backups separately. Keep the original key material available for every enrolled factor, including across key rotation. A missing key, corrupt record or inconsistent two-factor flag blocks the affected operation. Investigate issuer identity, key access, clock agreement and database health. Never repair access by clearing an enrollment flag or manually removing the token row. After restoring an old database, treat restored credentials, recovery verifiers and replay history as potentially stale and contain access until reconciled.

## Account holder journeys

1. At `/account`, choose **Set up an authenticator app**. Enter the private setup key in your app. Submit your current password and the code from that app within five minutes. Save all ten recovery codes somewhere secure, separate from your device. Leaving the result page closes the only display of that set.
2. Use your password and a fresh app code to sign in. Wait for the next code if you just used one. Completing the password step again replaces the previous five-minute challenge. The account page session lasts 15 minutes. It cannot grant administrator or application access.
3. From the account page you can **Replace authenticator app** or **Replace recovery codes**. Both require your current password and a fresh code from your existing app. Replacement also requires proof from the new app. If you lose the device, enter your password and choose **Lost your device? Use a recovery code**. Enter the new key in your replacement app and submit one saved recovery code with a code from the new app. After a failed recovery, restart setup with a new key. A recovery code cannot open an account session.

Enrollment, replacement and regeneration invalidate previous codes and end the owner's issuer sessions. They leave application grants unchanged. If you lose the response, try signing in with the app you just verified. If successful, generate another set of recovery codes. If the change never committed, the original credentials still apply. Enrolled accounts need administrator help for a forgotten password. A [completed password reset](../036-ordinary-account-recovery/spec.md#effect-on-existing-access) revokes grants and revocable tokens and preserves the app requirement. If you lose the app and all codes, check for a working passkey and follow the [credential loss guide](../../docs/operations/credential-loss.md#ordinary-accounts). There is no password-only or email-only override.

## Security and verification

All four forms use fixed issuer destinations, HTTPS, antiforgery and bounded fields. The setup envelope is encrypted and bound to its route and browser credential. Each enrolled account has one private encrypted Identity token record. It holds the app key, a bounded replay history, a pending challenge identifier and irreversible verifiers of ten randomly generated 128-bit recovery codes. Administrator factor selection remains separate. The shared password budget and native lockout protect password and factor checks. The issuer stores accepted app codes inside the encrypted record for replay checks, discards expired entries at the next successful use and rejects clock rollback before the last acceptance. Active challenges are superseded by a new successful password check and invalidated by factor or security stamp changes.

| Controls | Evidence |
| --- | --- |
| OA-01 and OA-02 | [Enrollment and two-issuer race](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinaryAuthenticatorHttpTests.cs) verifies setup expiry, browser binding, antiforgery, password throttling, storage confidentiality, audit rollback, session termination and a single winner. The repeated-password scenario checks replay, changed stamps, flag mismatch, reset exclusion and native lockout. |
| OA-03 | The lost-device and rotation tests use [independent codes and real forms](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AuthenticatorEvidence.cs). They check wrong proof, recovery rollback, obsolete codes, renewed sign-in and administrator-assisted password reset. |
| OA-04 | [Production composition](../../tests/backend/IdentityPlatform.Host.Tests/Features/LocalDemo/LocalDemoIssuerTests.cs), [route isolation](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/CompositionTests.cs) and [transport checks](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/OrdinarySessionPageTests.cs) exercise disabled routes, anonymous entry, forged submissions and unsupported destinations. [Browser tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/OrdinaryAuthenticatorBrowserTests.cs) cover keyboard-only enrollment, error focus, 320-pixel reflow, light and dark accessibility checks, recovery and sign-in. Do not capture screenshots or traces of private forms. |

### Review dispositions

Architecture review led to separate protected storage for ordinary credentials and explicit native material selection under the account transaction. Security review confirmed the need to preserve lockout across successful password steps and bind session reads to the exact factor generation. Protection diagnostics are suppressed on the production ring. The browser binding also stays inside the protected envelope. Test review identified a stale recovery submission that could redisplay the installed setup key. Failed recovery now returns neither key nor setup ticket. Tests also cover stale credentials and mismatched state.

The initial Chromium and WebKit checks measured a 2.85 to 1 contrast ratio on the recovery result link in dark mode. The ordinary text-link rule now excludes primary actions, which retain the shared foreground and background token pair. The original accessibility assertion remains in place.

Human screen-reader and release visual approval are separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md). Passkey origin, RP ID and user verification remain separate M05-C work.

### Hosted timing

The [first SQL Server Accounts run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49025417138/job/150796733154) spent 3 minutes 38 seconds on setup. Both groups passed all 97 tests, but the 20-minute job deadline interrupted coverage collection. That run did not qualify for acceptance. Both providers now have ten additional minutes for setup and evidence processing in the Accounts jobs. The test step still has 20 minutes, each test group still has 660 seconds and coverage requirements are unchanged.

## Local verification

The .NET SDK 10.0.405 builds completed without warnings. The host test executable passed all 2,483 cases. The administrator executable with `--pre-enumerate-theories on` and class filters for `OrdinaryAuthenticatorHttpTests` and `OrdinaryAuthenticatorBrowserTests` passed eight HTTP cases and four HTTPS browser journeys across PostgreSQL and SQL Server. Both Chromium and WebKit passed the original accessibility check after the contrast correction. Local WebKit used the private test trust bundle and engine libraries with host dependency discovery disabled.

Native discovery matched 3,235 administrator test identities. The 96 selection checks, 16 browser story checks, eight scope checks, repository quality check, AI instruction checks and assurance snapshot integrity check passed. These checks do not constitute an independent security assessment.

## Hosted acceptance

[PR #210](https://github.com/mosesparadise/OpenIdentityAdmin/pull/210) merged as `b6112fa65165` on 12 December 2026. All 149 jobs passed on `f267f73b6e70`. The squash merge preserved the verified tree. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150820356096)

| Database | Persistence | Accounts | Chromium | WebKit |
| --- | --- | --- | --- | --- |
| PostgreSQL | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807486524) | [97 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807486873) | [13 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807577937) | [13 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807578033) |
| SQL Server | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807487232) | [97 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807486706) | [13 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807577923) | [13 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807578040) |

The Accounts suites include all four authenticator HTTP scenarios on each provider. Each browser suite includes enrollment, recovery and a fresh two-step sign-in. No cases in these suites were skipped. Contract checks passed for [core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807577364), [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807577349) and [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150807577351). The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49028698628/job/150819162031) verified all 120 required inputs and all 17 module floors.
