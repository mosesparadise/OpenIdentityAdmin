# Delivery plan

First pin the current trust boundary. Use the existing native descriptor tests and real HTTPS registration fixtures. Change only the consent type in disposable storage to simulate configuration drift, check for a local denial and compare persisted state. Restore the explicit type and exercise the normal request. Verify one-time decisions independently of remembered approval. Keep the existing test identities, production behavior and workflow selection.

The second stage depends on [A-011](../../docs/amendments/A-011-managed-consent-trust.md). It requires a privileged operation, consent policy persistence, transactional audit, management API and BFF contracts, generated client and accessible review UI. The issuer must revalidate the exact decision during issuance, exchange and UserInfo. No configuration or role change is part of the first stage.

[Requirements review](checklists/requirements.md)

## Authority upgrade · CT04a

Use the versioned bootstrap catalogue and the platform database migrations. On populated installations verify the full previous PlatformAdministrator bundle and room for one more claim under the governance limit. Serialize upgrade with role and governance changes, insert one permission, rotate the role stamp and advance the authority revision. Preserve version 1 and 2 receipts for replay. A version 3 receipt prevents rollback to an incompatible binary. A new permission by itself cannot waive a consent prompt.

## Explicit application consent policies · CT04b

Store one decision per confidential managed web application. Use the existing application ID as the primary key and a restrictive foreign key to the lifecycle record. The first schema allows only `explicit` at decision revision 1. Client edits and credential changes retain that decision. Existing interaction checks still bind registration revision, credential revision and scope policy. A later privileged exception must carry its own reviewed bindings and decision version.

Backfill both secret and key profiles, including disabled and retired registrations. Preserve every native descriptor, remembered grant and lifecycle revision. Creation and cloning write the new row in the existing audited transaction. Verify the stored decision after the audit save and recheck the source on clone. Issuer reads use the existing governance scope and an untracked primary-key lookup. Browser, native, device and machine profiles have no dependency on the relation.

Before privileged transitions are implemented, any missing, aliased or unsupported web decision fails closed. A missing decision cannot prevent emergency disablement, retirement or grant revocation. No management contract, credential, session or disclosure change is part of this step.

## Privileged administration · CT04c

Keep the consent subresource independent of general application edits. Both authenticated hosts require persisted preapproval permission and MFA younger than five minutes, including on reads. The BFF validates browser origin, application antiforgery proof and the original session on publication. Both documentation viewers use the generated contracts.

Use an operator attestation after comparison with the organization’s inventory. No inventory API is configured. For external clients, replace a bounded set of up to 16 immutable local IDs in one review. Resolve each active account and bind its security stamp, authentication generation, enrollment revision and factor generation by digest. The preview binds the entire replacement, reason, session, factor verification time, registration and current policy. Confirmation repeats validation under governance and account locks.

Advance registration and decision versions together. Revoke native access in batches inside the same transaction and independently check the final rows, audit intent and decision witness before commit. The existing operation budget bounds all batches. An incomplete operation rolls back. Lost publication requires a fresh read. Reject additional scope assignment until explicit consent is restored. Cloning checks the source witness without copying its policy.

## Issuer enforcement · CT05

Share the registration digest between the management API and the issuer. Bind exception requests to the verified policy fingerprint in the existing permission digest. Keep subject IDs, stamps and factor history out of that cache. After MFA verify the authenticated account, the decision and any subject suspension. Repeat the check at code issuance, exchange and UserInfo. Preserve the explicit path and its existing scope and remembrance rules. Never search for remembered grants on the exception path.

Order decisions and subject-wide revocation by the revision advanced under the governance lock. Save one digest and latest revocation revision per subject in the revoking transaction. Bind the preview to the latest revocation so intervening changes require review. Client-wide revocation already requires disablement, which advances the registration revision. Refuse a legacy exception without a decision sequence. A privileged replacement must be strictly newer than the subject suspension.

## Acceptance · CT06

Use the same authenticated HTTPS calls and provider-specific database wait observers as production-path tests. Commit two competing policies from independently reviewed inputs at the same version. Hold the governance row until both requests are observed waiting, then require a single durable winner. Distinguish a registration edit from a subject revocation that leaves the application version unchanged.

Start a monotonic measurement at the database callback for the exact withdrawal. Warm the same token at the primary issuer and an independent HTTPS issuer using the same canonical issuer and database, then check both responses in parallel. Count the full time to the last completed UserInfo denial. Test in-flight approvals and codes separately. Keep a per-subject marker through the final audit save, including password resets that find no native tokens.

Compare the complete predecessor and successor snapshots around a witnessed historical decision. Exercise recovery against an actual registered application. Maintain the UI confirmation, keyboard, theme, callback and exchange assertions for withdrawal. Keep the five-second online validation check separate from offline JWT expiry and sustained-load performance acceptance.
