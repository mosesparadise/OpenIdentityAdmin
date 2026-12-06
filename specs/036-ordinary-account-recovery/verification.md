# Ordinary account recovery verification

## Current scope

The Users action and the owner’s password-reset form are behind explicit host settings. A successful reset ends the ordinary subject’s issuer sessions and revokes their existing application grants and revocable tokens. A recovery request alone leaves them usable. An application validating access tokens independently can continue to accept them until expiry plus configured clock skew.

The provider fixture uses a password-bearing Development pilot account with a previously confirmed test address. The account editor creates ordinary users without credentials, and entering an email address leaves it unconfirmed. Owner-authenticated address enrollment and credentialless account onboarding are distinct flows.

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

## Evidence

The SMTP transport test passed locally. It reconstructed the original code after creating a second Worker transport with the same key, delivered it over loopback and verified the received code against the stored digest. The 65 core management and BFF contract tests passed. Seven additional viewer tests require a trusted development certificate and a pinned browser. The pinned browser download returned HTTP 403 in this workspace. Browser contract generation, frontend type checking, deterministic asset checks and 93 workflow-selection tests passed. Local Aspire timed out starting the distributed host for each database before executing the recovery assertions. Provider, browser and outage acceptance remain open. [Implementation PR](https://github.com/mosesparadise/OpenIdentityAdmin/pull/188)
