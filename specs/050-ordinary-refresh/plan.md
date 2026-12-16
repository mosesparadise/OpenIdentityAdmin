# M06-B verification plan

For OR01–05 use the existing Administrator Aspire fixture, native issuer endpoints and management-created application on both stores. Extend the existing managed HTTP and remembered-consent scenarios so rejected requests have a positive control in the same client and database. Preserve the reviewed test inventory, deadlines and coverage gate. No new host, persistence, migration, dependency, browser UI or management contract.

- OR01 and OR02 use the published discovery document and fresh S256 requests. Compare the complete managed journey digest before and after rejection. Confirm that a later legitimate login succeeds.
- OR03 uses independent signature verification, public timestamps and the matching native token records. Check positive duration, the configured maximum and the original interaction cutoff.
- OR04 and OR05 use the real client authentication mechanism and token endpoint. Verify the early transport error shape and the absence of side effects across the request pair. Require UserInfo to accept the original token. Keep the existing two-family replay test as a distinct positive control for native revocation.
- Preserve disposable credentials only in memory. Use boolean assertions for credential-bearing values. Retain sanitized outcomes only.

Apply the [approved policy](../../docs/amendments/A-012-ordinary-refresh.md) against protocol ownership, session separation, atomicity, revocation, replay and migration constraints. Keep the current issuance restrictions until the approved prerequisites pass. [Checklist](checklists/requirements.md)

## Implementation boundaries for review

The owner approved the following stages. The ordinary deployment remains disabled. Isolated issuer fixtures explicitly opt into the Development profile.

| Stage | Design and acceptance on PostgreSQL and SQL Server |
| --- | --- |
| Client review · FR-02/06/11/12 | Add a separate permission and audited, version-bound confirmation. Default off on backfill, create and clone. Check stale preview, MFA expiry, registration edits, unsupported clients and migration replay. Verify direct API authorization independently of the BFF. |
| Account decision · FR-07/08/19 | Preserve the enrollment checks in `ManagedHumanCandidates` and `CeremonyAccount`. Reject ordinary account-page credentials. Test forced review, declining offline access, cancellation, remembered approval and administrator self-withdrawal in both themes with keyboard and accessibility checks. |
| Session and disclosure · FR-04/09 | Introduce a revocable offline session bound to the original MFA and an independent family authorization. The existing `ManagedTokenBinding`, `ManagedIssuance` and `UserInfoAuthority` rely on the expiring interaction. Keep their original path intact. Select the offline path only with verified native family linkage. After interaction cleanup, prove renewal and UserInfo beyond five minutes, strict denial at the absolute cutoff and denial after withdrawal. Narrow, omit and then try restoring scopes. Check resource removal and current email values. |
| Rotation · FR-09/12 | Use server-scheme validation, native managers, encrypted refresh tokens, fixed expiration and a strict product deadline check. Verify the predecessor was durably consumed before a separate issuance transaction. Confirm no usable successor on a failed save or audit. Test failures before consumption, after consumption and after commit but before publication. Keep recovery independent of retrying a token request. |
| Replay · FR-09/10, NFR-05 | Use two hosted issuers with deterministic waiters. Race duplicate requests and delayed issuance against withdrawal. Prove at most one replacement, explicit authorization and linked-token revocation, unrelated-family survival and a durable audit. Check first denial within five seconds. Exercise sign-out, reset, factor replacement, disablement and retirement. |

[OpenIddict 7.7.2 characterization](../016-administrator-refresh/native-integration.md) shows why the last two stages need product checks. Native equality can pass even at zero clock skew. Disable reuse with a null reuse leeway, including for a missing redemption date. Observe native redemption status explicitly. Native replay can revoke linked tokens while leaving the authorization valid. Keep the new family blocked if the revocation commit is uncertain. Verify these outcomes again through actual authenticated HTTPS before enabling refresh.

## OR06 · Upgrade authority and defaults

Use version four of the platform permission catalogue. Keep receipts from versions one through three readable. Validate the exact previous grant set under the governance lock. Reserve room for one claim, change the role stamp and advance the authority revision once. Fail on conflicting claims or a newer receipt. Provision an independent disabled policy per managed confidential web registration, including retired registrations. Reconcile defaults after creation and cloning. Compare populated schema snapshots and reject missing or changed defaults on downgrade.
