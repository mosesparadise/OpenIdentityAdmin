# When an account holder loses credentials

**If every supported proof is gone, leave the original account inaccessible.** Support can guide the holder through existing issuer flows and refer suspected compromise for containment. Support cannot establish ownership by interview, issue credentials or override a missing proof. This applies even to the last administrator. Access may be lost permanently.

Use this guide for local issuer accounts. The [product requirements](../approved-v0.2/00-prd.md) and [administrator recovery rules](../../specs/008-administrator-foundation/governance-design.md#recovery-and-mandatory-security-enforcement) govern these decisions.

## Take the report safely

1. Give the same guidance regardless of whether a username exists. Never disclose account status, roles, enrolled methods, addresses or delivery results. Ask only which types of proof the person can still use. They enter secrets only at the known HTTPS issuer or in their own authenticator.
2. If a device or mailbox might be in someone else's hands, [escalate immediately](#contain-risk-and-close-the-case). A report alone must never trigger a password change, lockout, disablement or revocation.
3. Check for service issues through authorized channels. Multiple failures can indicate clock drift, issuer or key-ring changes, or a database outage. Follow [issuer operations](administrator-accounts.md) to restore service. Respect lockouts, suspensions and disabled states. A failed attempt alone does not establish total loss.
4. Check for another device with a synced passkey, saved recovery codes or an unexpired recovery interaction. Keep working credentials until the outcome of any interrupted change is known. Never replay an ambiguous submission automatically. Use the appropriate [administrator](administrator-accounts.md#lost-responses-abandonment-and-factor-loss) or [ordinary](../../specs/043-ordinary-authenticators/verification.md#account-holder-journeys) instructions.

Suggested public reply

> Use the sign-in and recovery options at your usual issuer address. Check whether another device has your passkey or you saved recovery codes separately. Please keep passwords, codes and links private. Tell us if a device or mailbox may be compromised. We can explain the available steps but cannot replace missing proof or confirm account details.

## Ordinary accounts

Choose the route for the action the holder needs. Being able to sign in does not guarantee they can change a factor.

| Remaining proof | What the holder can do |
| --- | --- |
| Working [passkey](../../specs/044-ordinary-passkeys/verification.md#for-account-holders) with device verification | Sign in at `/account` for a 15-minute account session. This grants no application or administrator access. The key alone cannot replace an app, regenerate codes or manage passkeys. |
| Password and current authenticator app | Sign in, then use the password and a fresh app code to replace or remove a lost passkey, replace the app or regenerate codes. App replacement also requires proof from the new app. |
| Password and unused recovery code after losing the app | Choose **Lost your device? Use a recovery code** after the password step. Prove the replacement app and submit the saved code. Save the new codes separately and sign in again. A recovery code alone cannot open a session. |
| Forgotten password with access to an established, confirmed mailbox | Check the password reset options below. For an enrolled account the holder still needs the app or the recovery-code route above to complete password-based sign-in. |
| Password alone after losing the app and all codes | No second-factor reset. Check for a working passkey for sign-in. If none remains, follow [total loss](#contain-risk-and-close-the-case). |

If you previously [linked an external identity](../../specs/047-oidc-federation/verification.md#account-holder-journey), you can sign in with that provider and your current local app while federation is enabled. This cannot replace the password for managing factors or recovering a lost app. A password reset preserves the link. If the provider account might be compromised, remove the link using local proof and refer the incident for containment.

**A lost ordinary passkey can remain usable after app recovery.** App replacement invalidates the old codes and issuer sessions, preserves passkeys and leaves application grants unchanged. Replace or remove a missing key explicitly with the password and fresh app proof. This withdraws all synced copies from issuer use.

### Forgotten ordinary password

- If [public reset](../../specs/042-self-service-password-reset/verification.md) is enabled (off by default), eligible password-only holders can choose **Forgot password?** at `/account/sign-in` with their username and confirmed mailbox. Another account with the same address, even disabled or unconfirmed, prevents public delivery. Enrolled holders need administrator help for password reset.
- An authorized administrator with `users.recovery`, recent MFA, a reviewed account version and explicit confirmation can [initiate a reset](../../specs/036-ordinary-account-recovery/spec.md#administrator-request) for an eligible enabled ordinary account with a password. Only the existing confirmed address can receive it. Escalate shared or suspect mailboxes for risk review. Never rely on a mailbox the holder cannot control securely. An address supplied in a ticket or changed in the profile cannot establish ownership.
- Requesting a reset leaves access unchanged. Only the holder submits the short-lived, single-use proof and chooses the password. [Successful completion](../../specs/036-ordinary-account-recovery/spec.md#effect-on-existing-access) ends issuer sessions and revokes existing grants and revocable tokens. It preserves lockout, app and passkey enrollment. With a saved code, the holder can now use the new password to recover the app. Without the required proofs, stop.

## Administrators

- An active administrator can use a [verified passkey](../../specs/045-administrator-passkeys/verification.md#for-administrators) or password and app at `/account/administrator/login`. A passkey alone cannot reset a password or manage keys. There is no administrator email reset.
- If a passkey is missing, use **Manage passkey** with the password and a fresh app code to remove or replace it. Regenerating codes leaves the passkey active.
- If the app is missing, prepare the replacement app **before** spending a recovery code. With a password and an unused recovery code, use [restricted recovery](administrator-accounts.md#lost-responses-abandonment-and-factor-loss). Redemption ends prior sessions and enters `RecoveryRequired`. Only app replacement is available. Passkey sign-in is blocked. Finish in the same browser within five minutes of password verification. Redeeming the code does not restart the clock. If that binding is lost or expires, start again with the password and **another** unused code. If the last code was consumed and no valid continuation remains, stop.
- Replacing or recovering the administrator app retires the administrator passkey. Use the password and a fresh code from the new app to register a new key.
- A lost pending bootstrap password has no recovery shortcut. The bootstrap receipt cannot be reused. A session, role assignment or another administrator's approval cannot substitute for missing proof.

## Contain risk and close the case

1. **Refer suspected compromise to the incident owner.** Report the affected service, UTC time, opaque case or audit references, remaining capabilities and uncertain outcomes in the restricted incident channel. Keep credentials, recovery URLs, cookies, screenshots, identity documents and personal details out of support evidence. Use authorized state and sanitized audit to reconcile completed changes. Leave uncertain outcomes open for review.
2. **Assess containment independently.** Loss of proof leaves existing access possible, including access by someone holding the device. With independent grounds and current authority, use [ordinary disablement](../../specs/034-ordinary-account-disablement/spec.md) where eligible, with `users.disable`, recent MFA, reviewed version, confirmation and the applicable reason. Verify the committed result and revocation outcome. Independently validated tokens can remain usable through expiry and allowed clock skew. Follow approved service containment procedures for residual exposure.
3. **Protect administrator continuity.** Use only existing [governance checks](../../specs/008-administrator-foundation/governance-design.md). Voluntary removal of the last usable administrator's authority must fail. A nominee, role assignment or saved code does not establish a usable successor. Second-administrator onboarding remains a dependency. Mandatory security enforcement still applies even if nobody can sign in. If no usable administrator remains, escalate loss of administration to the incident owner, preserve evidence and use only authorized infrastructure containment. Record that administration may remain unavailable indefinitely.
4. **Record the outcome.** Distinguish restored sign-in, sign-in with limited management options, and no supported recovery. Track containment separately. If no proof remains, close the recovery request without changing the original identity. If valid proof later becomes available, reassess through normal issuer checks. Where separately authorized, a person may use ordinary onboarding for a distinct new identity. Never transfer the old subject, grants, roles, linked identities or data as part of onboarding. [Deletion](../../specs/039-controlled-account-deletion/spec.md) and name reuse cannot recover the old identity.

Never accept personal trivia, an email match, a support ticket or a live session as substitute proof. Do not impersonate the holder, edit records or security stamps, clear MFA, unlock as a workaround, reopen bootstrap or roll back a database to revive credentials. Any future exception requires a separately approved security amendment defining the threat model, equivalent identity proofing, authenticated authority, audit, notification, revocation and failure handling before implementation.
