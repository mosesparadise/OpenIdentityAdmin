# Self-service password reset operations and verification

## Enablement

Self-service reset defaults to off. It is independent of [public registration](../041-optional-public-registration/verification.md). Roll out the platform migration and updated binaries to every replica before enabling it. Older workers do not understand the public request marker.

1. Configure the administrator protocol, the canonical HTTPS issuer and `AccountRecovery:Enabled=true` on the issuer. Configure [recovery mail](../036-ordinary-account-recovery/verification.md) including `RecoveryMail:Enabled=true` and the same HTTPS origin in `RecoveryMail:Issuer` on the worker.
2. Provision a random 32-byte key encoded as Base64 through a secret store as `SelfServiceReset:Key`. Use the same reset key on every issuer and worker. Keep it distinct from the worker's `RecoveryMail:Key` and any `PublicRegistration:Key`. Configuration validation is local to each process. An inconsistent issuer or reset key breaks delivery or redemption.
3. Set `SelfServiceReset:Enabled=true` and restart the workers first, then the issuers. From `/account/sign-in`, choose **Forgot password?** and test delivery to a controlled account. Verify the message contains the expected HTTPS issuer and a fixed `/account/reset-password` address. Enter the code and new password in a separate browser. Confirm that a new sign-in is required. Never put the code in a URL or retain the message in test evidence.

## Support and suspension

Everyone who submits a well-formed request sees the same guidance. Delivery requires a matching username and a confirmed mailbox held by only one account. Other holders count even if disabled or unconfirmed. Direct shared-address cases, lost mailbox access and forgotten usernames to administrators. A successful reset preserves any temporary lock deadline. It ends issuer sessions and revokes existing grants and revocable tokens. See the [limits for independently validated tokens](../036-ordinary-account-recovery/spec.md#effect-on-existing-access).

Each database admits up to 30 public requests and 120 public code submissions per separate 60-second window. Registration, ordinary sign-in and administrator recovery remain independent. Repeats for either the account or the normalized address wait 15 minutes, even after success. Delivery has four attempts with 45-second leases. A retry may send another copy of the same code. Neither a retry nor another request extends the 15-minute expiry. A committed administrator request supersedes a public code. A live administrator request or address confirmation takes precedence over a new public request.

Disable the switch across all issuers and workers, restart and drain in-flight requests to suspend. A message already being sent can arrive. Its code cannot be redeemed while the issuer switch is off. Re-enabling with the original key before expiry can make an outstanding code usable again. Wait for all codes to expire before rotating keys or rolling back. Leave the cleanup worker running until it has swept the expired cooldown records. It polls every minute in batches of 64. Downgrade checks for an empty cooldown table and rejects live, unconsumed public requests. Keep the feature off after downgrade.

## Verification scope

[Accepted scenarios](spec.md#success-criteria) · [Implementation plan](plan.md) · [Delivery register](tasks.md)

| Controls | Regression evidence |
| --- | --- |
| SR-01 | [Issuer startup](../../tests/backend/IdentityPlatform.Host.Tests/Features/LocalDemo/LocalDemoIssuerTests.cs) and [worker configuration](../../tests/backend/IdentityPlatform.Host.Tests/Features/Accounts/RecoveryMailConfigurationTests.cs) check opt-in and key requirements. The issuer forms add no management or BFF API operations. |
| SR-02/03 | [Changing ownership and two-issuer redemption](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/SelfServiceResetHttpTests.cs) and [identity checks](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/ResetEvidence.cs) exercise exclusivity, eligibility, binding, purpose, expiry, temporary lockout and replay. |
| SR-04 | The last-slot test uses two distinct subjects, separate proof submissions, shared counters and a stopped SMTP relay. [Worker retention](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountDeletionWorkerTests.cs) checks expired and live cooldowns. [Provider upgrade evidence](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/DeviceKeyUpgradeTests.cs) checks seeded windows and rollback. |
| SR-05 | The administrator intervention and two-issuer tests exercise audit failure, competing recovery orders, stale reviews, issuer sessions, authorization and refresh-token status. [Existing recovery](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountRecoveryHttpTests.cs) covers the shared revocation transaction. |
| SR-06 | [Browser journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/SelfServiceResetBrowserTests.cs) exercises keyboard submission, 320-pixel reflow, light and dark forms, error focus, automated accessibility checks, correction and separate sign-in in a fresh context. |

Architecture review identified the need to charge malformed submissions before query validation. Both handlers now charge before processing form fields. Test review prompted independent subjects for the final admission slots, mailbox reassignment after consumption, credential and privilege changes, administrator rollback followed by redemption and stale review, and explicit checks of the owner's and another subject's grants.

Human screen-reader review and release visual approval remain separate. Firefox follows [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md).

## Local verification

With .NET SDK 10.0.405, all 2,481 host tests and six selected migration tests passed. The administrator executable used `--pre-enumerate-theories on` and class filters for `SelfServiceResetHttpTests` and `SelfServiceResetBrowserTests`. All eight HTTP cases passed on PostgreSQL and SQL Server. The four HTTPS browser runs passed on the same providers in Chromium and WebKit. Local WebKit used the private test trust bundle and engine libraries with host dependency discovery disabled. The first extended closure test attempted to delete a permanent closure record. Both providers denied deletion. The corrected test applies closure last and verifies suppression after the cooldown without weakening database permissions.

Full native discovery matched all 3,225 administrator identities. The 96 selection checks, 16 browser story checks, eight scope checks, code-quality check, AI instruction checks and assurance register integrity check passed. The register check verifies the snapshot only.

## Hosted acceptance

[PR #208](https://github.com/mosesparadise/OpenIdentityAdmin/pull/208) merged as `dcd717cdd099` on 12 December 2026. All 149 jobs passed on `c5cea00e0acd`, and the squash merge preserved the verified tree. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150774027044)

| Database | Persistence | Accounts | Chromium | WebKit |
| --- | --- | --- | --- | --- |
| PostgreSQL | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759481873) | [93 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759482076) | [12 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759575897) | [12 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759576015) |
| SQL Server | [44 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759481785) | [93 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759482040) | [12 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759575954) | [12 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759578147) |

The initial static check flagged six files with unsorted imports. The follow-up commit only reordered imports. The full solution import check passed locally and the complete hosted run passed on the corrected revision.

The Accounts suites include all four self-service HTTP scenarios on each provider. The browser suites include the cross-context reset journey. No cases in these suites were skipped. Contract checks passed for [core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759575118), [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759575091) and [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150759575094). The [coverage check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49013876336/job/150773149272) verified all 120 required inputs and all 17 module floors.
