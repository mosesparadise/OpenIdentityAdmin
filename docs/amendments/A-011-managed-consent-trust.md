# A-011 · Who can waive a managed application's consent prompt?

**Approved on 15 December 2026 for internal development.** The owner accepted the recommendation presented with [PR #221](https://github.com/mosesparadise/OpenIdentityAdmin/pull/221). The [existing tests](../../specs/049-consent-trust/verification.md) protect ordinary registrations. This decision does not designate any application or authorize production rollout.

## Approved decision

Allow an administrator with a dedicated `applications.preapprove` permission and recent MFA to waive the approval screen for **sign-in only** on a specific confidential web application. Limit that permission to PlatformAdministrator. Permit either first-party designation for all otherwise eligible accounts or external preapproval for individually selected local accounts.

The [approved protocol](../approved-v0.2/03-protocol-security.md#authorization-and-consent-state-machine) describes both modes. The [application editor decision of 29 October and disclosure decision of 7 November](../approval.md) require explicit consent. This amendment changes the former for the two cases below. Email and API access retain their current consent requirements. The [management contract](../approved-v0.2/04-data-api-contracts.md) currently separates editing from revocation and does not delegate preapproval.

## User-visible behavior

| Current client policy | Result after fresh password and authenticator proof |
| --- | --- |
| Explicit, including all existing registrations by default | Keep the existing one-time, remembered and cancellation decisions. |
| Trusted first-party | Skip the approval screen only for the exact reviewed sign-in policy. |
| External | Skip the approval screen only for a current approval for this exact application and local subject. Deny an unmatched account, even if it previously remembered an explicit approval. |

Both exceptions require exactly `openid` as the assigned and requested scope, an enabled confidential authorization-code web client, a current credential, an exact registered HTTPS callback and S256 PKCE. The client receives the same opaque subject it would receive after explicit sign-in. No email, API scope, administrator claims, refresh capability or extra session authority follows from designation. Browser-only public clients, native apps, devices, machines, the fixed administrator client and the development pilot stay outside this policy.

- `prompt=none` continues to return the validated native login error without UI. Fresh authentication, maximum age and authentication-time disclosure rules remain unchanged.
- `prompt=consent` forces a one-time review for an eligible user. They can cancel. A forced review cannot create an external approval or admit an unmatched subject.
- Reject additional scopes. Require an explicit return to the ordinary consent policy before assigning them. Never convert a stale or missing external approval into self-service access.

## Administrative controls

1. Verify the new persisted permission and recent MFA on the management API for every decision. Use a protected BFF confirmation with antiforgery, exact application version, policy version and a reason. Preserve preexisting role grants during upgrades. Ordinary application editors, grant revokers, configuration operators and client requests cannot confer this permission. Keep it out of specialist role editing.
2. Show the exact client identity, credential type, callbacks, current scope set and affected population. Verify first-party ownership through the organization's trusted application inventory before designation. For external approvals resolve the immutable local account ID and confirm the selected account. Names and email addresses cannot establish trust.
3. Keep the native registration explicit. Persist a separate mode and version on each eligible application. Initialize new and existing registrations as explicit during creation and upgrade. Missing, unreadable or stale policy must block issuance, including forced one-time reviews. A missing record can never substitute for an explicit setting. Record the application ID, registration and credential revisions, exact scope policy and a distinct decision version. Bind external approval to the subject and current authentication and factor generations. Clones start explicit without approvals.
4. Serialize decisions with application and account changes. Commit the sanitized audit and policy atomically. Require a current version on writes, reject stale confirmations, and preserve an audit trail of approval, withdrawal and use. Keep administrative decisions distinguishable from user remembrance and native code replay families.
5. Recheck authority after MFA, before code issuance, at exchange and at UserInfo. An edit or withdrawal invalidates the old decision. Disable and re-enable, reset, re-enrollment or a later designation must never revive a stale subject approval. Refuse stale in-flight requests. Return to explicit mode only through a privileged change. Revoke affected native authorizations and revocable tokens, including old remembered grants on policy transitions. Verify the five-second platform enforcement objective separately from external offline token expiry.
6. Existing revocation authority can invalidate preapprovals without gaining power to create them. A client-wide grant revocation suspends the designation and invalidates all related approvals. A subject-specific revocation prevents automatic reapproval for that subject, including first-party access. Require a new privileged decision before restoring the affected exception. An account or credential change cannot lift the suspension.
7. Drain incompatible issuer and management replicas before activation. Fail closed on missing authority, storage faults or mixed policy state. Use reviewed migrations with both database providers. Preserve emergency application disable and grant revocation.

[Implementation boundaries and acceptance criteria](../../specs/049-consent-trust/spec.md) · [Implementation tasks](../../specs/049-consent-trust/tasks.md)
