# Ordinary account recovery verification

## Current scope

The Users action and the owner’s password-reset form are behind explicit host settings. A successful reset ends the ordinary subject’s issuer sessions and revokes their existing application grants and revocable tokens. A recovery request alone leaves them usable. An application validating access tokens independently can continue to accept them until expiry plus configured clock skew.

Password verification in recovery settings and ordinary sign-in use the [same database limit](../040-ordinary-issuer-session/verification.md#using-the-account-page). The limit does not consume or extend a previously issued code.

Visit `/account/recovery/account` on the issuer to sign in to recovery settings. Enter the current username and password. To verify an address, also enter the exact email saved on the account, then submit the code received there at `/account/recovery/confirm-address`. The password authorizes this one request. The page creates no reusable session or application grant. An ordinary account needs a local password, native lockout enabled and no enrolled second factor. Native Identity must also be able to update the profile to record failed password attempts. If a legacy username fails current Identity validation, an administrator can correct it in the account editor. Credentialless account onboarding remains a separate flow.

The provider fixture exercises a password-bearing account outside the Development pilot and an unconfirmed pilot profile. It checks that the standalone account can sign in without any protocol session or authorization and uses the pilot’s existing protocol session to test revocation after reset.

## Running the provider scenario

Run the following from the repository root with the repository SDK, Docker and the standard Aspire test prerequisites. The theory runs once on PostgreSQL and once on SQL Server. It uses an ephemeral loopback SMTP relay and synthetic credentials.

```sh
dotnet run --project tests/aspire/IdentityPlatform.Administrator.Tests -- --filter-class '*.AccountRecoveryHttpTests'
```

The scenario checks the authorization code, issuer session, application grant and standalone refresh token created before the request. It checks audit rollback, duplicate administrator acknowledgement, concurrent issuer submissions, the old and new passwords, and the distinction between the requesting administrator and the account holder in the audit.

## Host configuration

| Host | Setting | Purpose |
| --- | --- | --- |
| Management API and AuthServer | `AccountRecovery:Enabled` | Opts into the management action and issuer reset pages. The issuer also requires its administrator protocol configuration. |
| Worker | `RecoveryMail:Enabled` | Enables durable dispatch. |
| Worker | `RecoveryMail:Issuer` | Fixed HTTPS issuer origin used for the link in the message. |
| Worker | `RecoveryMail:Host`, `RecoveryMail:Port`, `RecoveryMail:From` | SMTP relay and envelope sender. TLS is required except for a numeric loopback relay in Development. |
| Worker | `RecoveryMail:Username`, `RecoveryMail:Password` | Relay credentials if the relay uses authentication. Supply the password through the host’s secret configuration. |
| Worker | `RecoveryMail:Key` | Base64-encoded 32-byte random key supplied through the Worker’s secret configuration. Use the same key across replicas and restarts so retries deliver the original code. |

A request has a 15-minute lifetime. A worker claims it before SMTP and allows up to four delivery attempts. The email carries the code separately from the issuer URL. Acknowledgement by the administrator API does not establish delivery. The schema downgrade checks for unexpired, unconsumed requests before dropping the queue.

## Hosted acceptance

The feature merged at `db469197` with the same source tree as `1a0f5500`. All 149 verification jobs passed. [PR #188](https://github.com/mosesparadise/OpenIdentityAdmin/pull/188) · [Final acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146583842776) · [Coverage by module](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146577758123)

| Check | PostgreSQL | SQL Server |
| --- | --- | --- |
| Accounts, 58 authentication cases and 20 administration cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741810) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741656) |
| Provider and migration verification | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741271) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741325) |
| Accounts in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558843687) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558843722) |
| Accounts in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558843984) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558844152) |
| Deployed Aspire LocalDemo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741414) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741358) |

The native provider scenario verifies that an ordinary password holder outside the Development pilot can use recovery settings without receiving an issuer session, client grant or token. The administrator’s direct API and cookie-backed BFF calls run with only `users.recovery`. The BFF rejects a missing antiforgery proof, and both transports reject the operation after the grant is withdrawn. The browser scenario exercises the Users action, keyboard cancellation and focus restoration using the administrator’s normal directory access.

Both databases exercised the real hosted mail worker, including interruption, restart, expiry, exhausted attempts, changed profile details, a stored verifier that no longer matches the delivery key, and a newly privileged account. The owner’s concurrent reset submissions produce one change and audit. The provider scenario verifies that failed audit persistence rolls back the password and revocations, the original password fails after success, and the new password works.

The original verification run found Worker line coverage below the 90% minimum. Startup and configuration tests now reject malformed issuer origins and relay settings, and verify that a production relay must support TLS before it can receive an envelope. The final run measured 199 of 204 lines (97.5%) and a conservative lower bound of 72 of 74 branch outcomes (97.3%) for Worker. [Host tests](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558741327) · [Per-module results](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146577758123)

The API and BFF recovery contracts use permission-filtered versioned documents. The contract suite exercised Scalar and Swagger UI in Chromium and WebKit. [Core contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558841724) · [Chromium viewers](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558841670) · [WebKit viewers](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47798627342/job/146558841786)

Local verification included 175 frontend tests, 65 core contract tests, 2,421 host tests including 19 focused mail tests, and migration model checks for both providers. Local PostgreSQL exercised the owner and reset flow. Local SQL Server container creation exhausted the available Docker storage. A later PostgreSQL run timed out while starting Aspire, before reaching the scenario. Hosted verification above covers the accepted revision on both providers. Delivery used disposable SMTP mailboxes. Production configuration and deployment are separate operator actions.
