# Initiate ordinary account recovery

An identity administrator reviews an ordinary account in **Users** and asks the issuer to send recovery instructions. The account holder receives a short-lived email, opens the issuer’s reset form and chooses their own password. The administrator receives an acknowledgement. Only the holder of the recovery credential can complete the reset. [FR-05 and FR-07](../../docs/approved-v0.2/00-prd.md) · [Approved management contract](../../docs/approved-v0.2/04-data-api-contracts.md)

## Administrator request

Expose the approved `POST /api/v1/users/{id}/recovery-requests` through the versioned management API and the same-origin browser BFF. Require the current `users.recovery` grant, recent MFA, explicit confirmation and a version from the reviewed account. The browser also supplies its mutation proof. Use the existing ordinary-account protections for self, bootstrap, enrolled administrators, privileged role members and machine subjects. Publish the permission-filtered contract in Scalar and Swagger UI.

The selected account must be enabled and already have a local password and an established, confirmed recovery address. The request accepts no recipient, callback address or password. The acknowledgement describes receipt of the request. It must never display the email address, delivery status or recovery credential. Initiation alone has no effect on the current password, sign-in lock, sessions or application grants.

## Recipient and delivery

Use ASP.NET Core Identity for password reset. An address entered during account creation or changed in the profile editor is unconfirmed. Control of a newly supplied mailbox alone cannot establish ownership of an existing account. For a credentialed account whose address is unconfirmed, M05-B must provide a way for the signed-in owner to reauthenticate with their existing credential and prove control of the exact mailbox. Bind both proofs to the same account, address and version. Accounts created without a password need a separate onboarding flow. [Profile editor](../028-user-account-editor/spec.md) · [Profile writer](../../src/persistence/IdentityPlatform.Infrastructure/Features/Users/UserProfileWriter.cs)

Commit the request, sanitized audit and durable mail work in one transaction. Bind the request to the subject, confirmed address, security stamp, purpose and expiry. The Worker rechecks eligibility before sending. A queued request for an old address must never be redirected to a newly entered one. Retrying delivery after a worker restart must preserve the original credential and deadline. Duplicate delivery must never allow a second password change. Use an operator-configured issuer origin and protect recovery material in storage and transit. [Transactional outbox](../../docs/approved-v0.2/04-data-api-contracts.md) · [Worker and AuthServer responsibilities](../../docs/approved-v0.2/02-architecture.md)

The issuer renders a server-side reset page. Opening or previewing the email link cannot change a credential or consume the request. On explicit submission, recheck the account binding and password policy and consume the request atomically with the password change and sanitized audit. A simultaneous second submission must fail. Use generic public failure responses, bounded lifetimes and rate controls. Keep credentials out of logs, telemetry, referrers, administrator responses and application-managed browser storage.

## Owner recovery settings

On 7 December 2026 the requesting user approved an account-only issuer page for existing password holders. The owner enters their username and current password at `/account/recovery/account`. The issuer checks the password and native lockout for this request. An owner may also enter their exact stored unconfirmed address to receive a separate mailbox challenge. Confirmation requires the emailed code at the fixed issuer form. Each visit that requests an account action requires fresh password verification. No client registration, authorization grant, reusable login cookie or protocol continuation is created. Privileged accounts and accounts requiring a second factor use their existing sign-in flows.

## Effect on existing access

End the subject’s issuer sessions and revoke their outstanding revocable tokens and application grants when the owner successfully sets the new password. An application may then require fresh sign-in and consent. Independently validated access tokens may remain usable until expiry plus configured clock skew. The requesting user selected this policy on 6 December 2026. Sending the notification has no revocation effect. [Published revocation semantics](../../docs/approved-v0.2/00-prd.md)

## Acceptance

| Requirement | Evidence required before delivery |
| --- | --- |
| FR-05, FR-11, FR-16 | Exercise the actual Users form, API and BFF with the recovery-only grant. Verify fresh MFA, conditional writes, CSRF, keyboard confirmation and cancel, protected targets and both permission-filtered viewers. |
| FR-07 | On PostgreSQL and SQL Server, deliver to a controlled Aspire mailbox. Follow the message in an independent recipient browser and submit a new password. Prove the new password works and the old one fails using the issuer’s real sign-in flow. |
| FR-07, FR-12 | Exercise address change, disabled account, credentialless account, expiry, duplicate mail, concurrent redemption and replay. Verify that the exact original account binding and a single successful reset are enforced. |
| FR-12, NFR-11 | Fail the audit write, interrupt mail delivery and restart the worker. Verify rollback, recovery of pending work, bounded attempts and the absence of usable recovery material in normal diagnostics. |
| FR-05, FR-07, NFR-05 | Check active sessions, authorizations, revocable tokens and independently validated access tokens before the request and after redemption against the selected access policy. |

The Aspire mail sink belongs to automated acceptance. No production mail provider or external delivery domain is required to verify this increment. [Verification plan](../../docs/approved-v0.2/05-verification-operations.md)
