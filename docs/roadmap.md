# Delivery roadmap and task register

## Migration continuity, verification reliability and issuer capacity

[Engineering tasks](../specs/083-migration-continuity/tasks.md) · [Historical controls](../specs/083-migration-continuity/baseline.md) · [Verification](../specs/083-migration-continuity/verification.md) · 2 of 20 engineering items complete.

The [serviced historical producer](../specs/083-migration-continuity/servicing.md) uses separately locked dependencies and requires a clean audit. The old graph has no active role in the preparation. Strengthen evidence for both native upgrades, investigate intermittent checks and measure issuer contention before changing accounting. R1 remains internal.

## M09-C follow-up · Issuer capacity and token retention

[Engineering tasks](../specs/082-issuer-capacity/tasks.md) · [Operator procedure](operations/issuer-capacity.md) · [Capacity decisions](../specs/082-issuer-capacity/bounds.md) · [Verification](../specs/082-issuer-capacity/verification.md) · 20 of 20 engineering items complete.

Managed machine access now has a separate 110,000-row pool. Other managed tokens retain 20,000 slots. No expired or revoked history is reclaimed. Each issuer now limits protected work to 1,800 requests with at most 600 uncredited attempts per fixed minute. Only a verified machine commit followed by successful server publication earns credit. [Retained-state reads](../specs/082-issuer-capacity/measurements.md) alone exceeded the serialized time allowance on this worker. [Reference throughput and enforcement](../specs/082-issuer-capacity/assessment.md) still require measurement. R1 remains internal.

The [engineering handoff](../specs/082-issuer-capacity/handoff.md) lists the evidence and next work. The migration continuity work above addresses the historical fixture deadline. Investigate intermittent CI failures and reduce serialized accounting cost. At 50 successful exchanges per second an initially empty machine pool lasts 2,200 seconds. Repeated runs require a sustainable storage plan.

## M09-F release convergence · R1 remains internal

[Engineering tasks](../specs/081-release-convergence/tasks.md) · [Requirements](../specs/081-release-convergence/requirements.md) · [Verification](../specs/081-release-convergence/verification.md) · 20 of 20 engineering items complete.

The [convergence assessment](../specs/081-release-convergence/handoff.md) records the tested revision, remaining work and responsible roles. The [2 January reassessment](../specs/082-issuer-capacity/fixture.md) found the approved warnings still present. The historical exception expires at 00:00 UTC on 9 January 2027. Current preparation rejects all advisory warnings. The [capacity follow-up](../specs/082-issuer-capacity/assessment.md) updates the original admission and storage estimates. The reference workload remains open. Browser, human, deployment, independent assurance and certification decisions remain open. M10 stays outside R1.

## M09-E software supply chain, privacy and evidence retention

[Engineering tasks](../specs/080-release-integrity/tasks.md) · [Reproduction](../specs/080-release-integrity/quickstart.md) · [Verification](../specs/080-release-integrity/verification.md) · 20 of 20 engineering items complete.

The [engineering handoff](../specs/080-release-integrity/handoff.md) covers candidate inventory, signed provenance, incident response, privacy, recovery and protected custody. Deployment observations, production signing, nine redistribution decisions, legal review, enforcement and independent assessment remain open.

## M09-D assurance and conformance evidence

[Engineering tasks](../specs/079-assurance-evidence/tasks.md) · [Worklist](../specs/079-assurance-evidence/quickstart.md) · [Verification](../specs/079-assurance-evidence/verification.md) · 20 of 20 engineering items complete.

The [engineering handoff](../specs/079-assurance-evidence/handoff.md) accounts for all 345 ASVS controls. All remain unassessed. Native discovery passed on both databases. Official Config OP execution remains open. [A-001](amendments/A-001-certification-sequencing.md) blocks Basic OP pending mandatory PKCE compatibility. Independent assessment, certification and release approval remain open.

## M09-C performance and capacity evidence

[Engineering tasks](../specs/078-capacity-evidence/tasks.md) · [Reference workload](../specs/078-capacity-evidence/quickstart.md) · [Evidence](../specs/078-capacity-evidence/verification.md) · 20 of 20 engineering items complete.

The [paired rehearsal](../specs/078-capacity-evidence/findings.md) passed on PostgreSQL and SQL Server. The original limit of 37,200 protected requests across two issuers is historical. The [current preflight](../specs/078-capacity-evidence/quickstart.md#review-admission-and-storage-before-running) gives a combined upper bound of 111,600. At least 89,911 successful exchanges are required. Follow the [capacity tasks](../specs/082-issuer-capacity/tasks.md) before the full run. Monthly availability still requires deployment monitoring.

## M09-B release packaging and production readiness

[Engineering tasks](../specs/077-release-packaging/tasks.md) · [Verification](../specs/077-release-packaging/verification.md) · 20 of 20 engineering items complete.

The [release rehearsal](../specs/077-release-packaging/quickstart.md) exercises the packaged hosts and both disposable database engines. Production rollout, proxy and key custody, recovery of external dependencies, reauthentication, fleet rotation and service restoration under real load require separate operator evidence. Intermittent bootstrap and browser failures remain under investigation.

## M09-A interface and accessibility readiness

[Administrator and issuer journeys](../specs/076-interface-journeys/tasks.md) · [Verification](../specs/076-interface-journeys/verification.md) · [Interface inventory](engineering/interface-inventory.md) · 16 of 20 items complete.

T017 · [Responsive layouts and pending visual review](../specs/076-interface-journeys/visual-review.md)

T018 · [Keyboard evidence and pending screen reader review](../specs/076-interface-journeys/keyboard.md)

T019 · [Spacing regressions and qualified WCAG review worksheet](../specs/076-interface-journeys/assessment.md)

T020 · [Trained administrator exercise and offline stopwatch](../specs/076-interface-journeys/timing.md)

Keep the [trained administrator timing exercise](../specs/074-application-readiness/timing.md), qualified WCAG 2.2 AA review, visual baseline approval, intermittent CI failures and nightly browser evidence open. See the [current review record](../specs/076-interface-journeys/review.md).

## Scalar security remediation, 22 December 2026

[Tasks](../specs/075-scalar-parser/tasks.md) · [Verification](../specs/075-scalar-parser/verification.md) · [Dependency review](../eng/contracts/README.md#selected-documentation-viewers)

The protected Scalar viewer now uses parse5 8.1.1 for both HTML consumers. Continue monitoring the build-only Vite advisory and both upstream NuGet identities. The independent security assessment and release decision remain open.

## M09-A — Administrator application creation, 21 December 2026

[Application readiness](../specs/074-application-readiness/tasks.md) · 20 of 20 items complete. The [state inventory](../specs/074-application-readiness/research.md) covers eight profiles, keyboard correction, pending and interrupted submissions, confirmation and one-time disclosure. See the [verification record](../specs/074-application-readiness/verification.md) and [operator guide](operations/application-creation.md). M09-A remains partial.

## M09-A — Workspace, session and sign-in, 20 December 2026

[Tasks T001–T020](../specs/073-interface-readiness/tasks.md) inventory [12 workspace routes and 39 issuer pages](engineering/interface-inventory.md), externalize the shell, session and first seven issuer pages, and preserve keyboard focus and password masking. See the [review evidence](../specs/073-interface-readiness/verification.md) and [manual checks](../specs/073-interface-readiness/quickstart.md). M09-A remains partial.

## M08-C — Public issuer key inventory, 20 December 2026

[Inventory tasks T001–T020](../specs/072-credential-inventory/tasks.md) cover opt-in reporting from one designated instance, live keys.read checks, versioned read contracts, configured roles and expiry alerts. See the [operator procedure](operations/issuer-protection.md#inspect-issuer-keys-and-expiry) and [verification record](../specs/072-credential-inventory/verification.md). Production reporting remains disabled. Operators own provisioning and rotation.

## M08-B — Configuration dashboard, 20 December 2026

[Dashboard items T001–T020](../specs/071-configuration-dashboard/tasks.md) cover bounded health inspection, history, application and audit navigation and an authorized single-application check. See the [operator guide](operations/configuration-health.md#investigate-in-the-administrator-console) and [review record](../specs/071-configuration-dashboard/verification.md). The underlying lifecycle [PR #249](https://github.com/mosesparadise/OpenIdentityAdmin/pull/249) was squash-merged as `19dd420` after all 155 checks passed. Scheduling remains opt-in.

## M08-B — Finding lifecycle, 19 December 2026

[FL01–05](../specs/070-finding-lifecycle/tasks.md) add one versioned issue per managed application and rule, deduplication and recurrence, atomic resolution, scheduled claims and recovery with retirement cleanup. The [Worker option](operations/configuration-health.md#schedule-durable-evaluations) defaults to off. Both Platform migrations guard populated history. See the [verification record](../specs/070-finding-lifecycle/verification.md). No environment was enabled for deployment.

## M08-B — Configuration health checks, 19 December 2026

[CH01–05](../specs/069-configuration-health/tasks.md) cover unsafe redirects, missing PKCE, invalid scope references, expired credentials and excessive token lifetimes. The [operator command](operations/configuration-health.md) reevaluates a page on demand without changing registrations. See the [verification record](../specs/069-configuration-health/verification.md). For persisted results, see the separate Worker procedure above.

## M08-A — Representative audit workloads, 19 December 2026

[AW01–05](../specs/068-audit-workloads/tasks.md) cover a repeatable synthetic fixture, investigation reads, contended backlog recovery, integrity and collector passes, and [two-provider measurements](../specs/068-audit-workloads/verification.md). Each engine handled one million Platform rows for reads and 1,283 live documents for delivery. The [reproduction guide](operations/audit-workloads.md) separates those datasets. M09-C owns reference capacity acceptance. Production destinations, custody and activation require deployment approval. Retention enforcement awaits approved periods, dependency handling and legal holds.

## M08-A — Downstream audit forwarding, 19 December 2026

[AF01–05](../specs/067-audit-forwarding/tasks.md) cover a mutually authenticated loopback contract, bounded verified reads, durable receiver acknowledgements, reconciliation and two-provider fault drills. See the [operator procedure](operations/audit-forwarding.md) and [verification record](../specs/067-audit-forwarding/verification.md). The disposable receiver has no production activation path.

## M08-A — Independent audit evidence, 19 December 2026

[IE01–05](../specs/066-independent-audit-evidence/tasks.md) cover deterministic receipt and file evidence, bounded full-journal scans, verification of separately signed records, two-provider drills and custody procedures. See the [operator guide](operations/audit-evidence.md) and [verification record](../specs/066-independent-audit-evidence/verification.md). Reliable comparison requires a frozen copy, a trusted capture, independent key pinning and an external inventory.

## M08-A — Audit handoff integrity, 18 December 2026

[HI01–05](../specs/065-audit-handoff-integrity/tasks.md) cover canonical file encoding, bounded receipt and journal reads, private file verification, single-store command handling and recovery drills. The verifier identifies inconsistencies in acknowledged handoffs without changing evidence. See the [operator guide](operations/audit-integrity.md) and [verification record](../specs/065-audit-handoff-integrity/verification.md).

## M08-A — Audit retention planning, 18 December 2026

[RP01–05](../specs/064-audit-retention-planning/tasks.md) cover the retention period, bounded journal windows, delivery state, relational and operational evidence holds, and the dual-provider dry run. The explicit Migrator command reports aggregate counts only. No deletion or production policy is enabled. See the [operator guide](operations/audit-retention.md) and [verification record](../specs/064-audit-retention-planning/verification.md).

## M08-A — Operational diagnostics, 18 December 2026

[OD01–05](../specs/063-operational-diagnostics/tasks.md) cover owner-specific delivery counters, bounded audit and job backlog observations, alert transitions and a dual-provider recovery drill. See [queue diagnostics](operations/queue-diagnostics.md) and the [verification record](../specs/063-operational-diagnostics/verification.md). Operators configure external collection and paging.

## M08-A — Audit delivery and outbox recovery, 18 December 2026

[AD01–05](../specs/062-audit-delivery/tasks.md) cover provider-specific delivery state, redacted private files, concurrent claims, retry and recovery, and opt-in service configuration. The Worker delivers Platform records. The BFF delivers its own Browser and Ticket records. See the [operator guide](operations/audit-delivery.md) and [verification record](../specs/062-audit-delivery/verification.md).

## M08-A — Administrator session history, 18 December 2026

[SA01–05](../specs/061-session-audit/tasks.md) cover live authorization, browser transitions, ticket mutations, indexed paging and restricted reports and downloads. See the [operator guide](operations/audit-investigation.md) and [verification record](../specs/061-session-audit/verification.md).

## M08-A — Audit reports and export, 18 December 2026

[AR01–05](../specs/060-audit-export/tasks.md) cover action and outcome counts, UTC activity, linked references, JSON downloads and spreadsheet-safe CSV downloads. Reports cover up to 100 matches in the applied Platform search. See the [operator guide](operations/audit-investigation.md) and [verification record](../specs/060-audit-export/verification.md).

## M08-A — Platform audit investigation, 18 December 2026

[AU01–05](../specs/059-audit-investigation/tasks.md) cover the audit workspace and v1 search, live permissions, sanitized event fields, bounded UTC paging and dual-provider checks. See the [investigation guide](operations/audit-investigation.md) and [verification record](../specs/059-audit-investigation/verification.md).

## M07-D — Protocol interoperability, 18 December 2026

[IO01–05](../specs/058-protocol-interoperability/tasks.md) cover endpoint-specific discovery, supported grants and claims, transport and error handling, direct TLS forwarding isolation, local admission limits and private Config OP automation. See the [endpoint matrix](operations/protocol-interoperability.md), [runner prerequisites](operations/config-op.md) and [verification record](../specs/058-protocol-interoperability/verification.md). Live suite evidence, deployment proxy tests, distributed capacity and certification remain open.

## M07-C — Managed RP-initiated logout, 17 December 2026

[LO01–05](../specs/057-managed-logout/tasks.md) cover optional shared-secret web registration, native hint validation, original browser ownership, explicit confirmation and verified return. See the [integration guide](operations/managed-logout.md) and [verification](../specs/057-managed-logout/verification.md).

## M07-C — Managed UserInfo completion, 17 December 2026

[UI01–05](../specs/056-managed-userinfo/tasks.md) cover native bearer POST interoperability, bounded transports, consented current claims, browser origin enforcement and two-provider verification. See the [integration guide](operations/managed-userinfo.md) and [verification](../specs/056-managed-userinfo/verification.md).

## M07-C — Managed token revocation, 17 December 2026

[RV01–05](../specs/055-managed-revocation/tasks.md) cover native discovery, managed client authentication, exact access-token ownership, offline family revocation and two-provider evidence. See the [client procedure](operations/managed-revocation.md) and [verification](../specs/055-managed-revocation/verification.md).

## M07-C — Authenticated introspection, 17 December 2026

[IN01–05](../specs/054-managed-introspection/tasks.md) cover dedicated API credentials, native discovery and introspection, current human and machine access, and scoped disclosure. See [operator guidance](operations/managed-introspection.md) and [verification](../specs/054-managed-introspection/verification.md).

## M07-B — Managed pushed authorization requests, 17 December 2026

[PA01–05](../specs/053-managed-par/tasks.md) add required PAR for selected shared-secret confidential web clients. The [operator procedure](operations/administrator-accounts.md#require-pushed-authorization-for-a-confidential-web-application) describes the creation choice, client transport and lifetime. See [verification and limits](../specs/053-managed-par/verification.md).

## M06-C — Subject revocation, 17 December 2026

[SR01–05](../specs/052-subject-revocation/tasks.md) add exact subject review, confirmed admission, immediate issuer enforcement, bounded cleanup and explicit recovery in Access. See the [operator procedure](operations/administrator-accounts.md#revoke-all-managed-grants-for-one-user) and [verification scope](../specs/052-subject-revocation/verification.md).

## M06-C — Personal and operator access, 17 December 2026

[AC01–05](../specs/051-personal-access/tasks.md) cover personal withdrawal, managed authorizations, bounded token metadata, issuer sessions and audited single-grant revocation. [Operator instructions](operations/administrator-accounts.md#review-and-withdraw-managed-access) distinguish recorded status from live authority. See [verification and limits](../specs/051-personal-access/verification.md).

## M06-B — Managed offline access, 16 December 2026

[OR07–11](../specs/050-ordinary-refresh/tasks.md) implement [A-012](amendments/A-012-ordinary-refresh.md) for internal development. A reviewed confidential web application needs fresh account-holder approval for each family. Renewal rotates credentials, preserves the original deadline and permits scope reduction. Authenticated replay blocks and revokes that family. [Deployment and recovery](operations/administrator-accounts.md#managed-offline-access) cover both stores, personal withdrawal and the opt-in Development setting. The default remains disabled. See [verification and limits](../specs/050-ordinary-refresh/verification.md).

## Completed — M06-A managed consent trust, 16 December 2026

The owner approved [A-011](amendments/A-011-managed-consent-trust.md). [PR #222](https://github.com/mosesparadise/OpenIdentityAdmin/pull/222) reserved `applications.preapprove` for PlatformAdministrator. The [policy upgrade](operations/administrator-accounts.md#explicit-consent-policy-upgrade) gives existing, new and cloned confidential web clients independent explicit decisions. Missing policy blocks issuance. [Privileged administration](operations/administrator-accounts.md#sign-in-consent-administration) supports first-party designation, external account approval and withdrawal. The issuer now honors reviewed sign-in exceptions after fresh password and MFA. Forced consent is one-time. Unmatched or suspended accounts cannot self-approve. Earlier exceptions require a new privileged review. [Issuer enforcement](https://github.com/mosesparadise/OpenIdentityAdmin/pull/225) and [CT06](../specs/049-consent-trust/tasks.md) cover revocation, invalidation, concurrent confirmations, guarded migrations and recovery. A missing suspension at the final audit save now rolls the change back. Two warmed issuer hosts must deny a withdrawn token within five seconds. [Verification](../specs/049-consent-trust/verification.md) · [Explicit consent regressions](https://github.com/mosesparadise/OpenIdentityAdmin/pull/221).

## Completed — M06-A managed explicit consent, 14 December 2026

Managed application sign-in has separate one-time and remembered approval choices. Each sign-in still requires a password and a new authenticator code. Changed scope policy or an explicit consent prompt requires another review. A valid silent request receives a login error without any account page. [PR #219](https://github.com/mosesparadise/OpenIdentityAdmin/pull/219) · [Plan and scenarios](../specs/048-consent-policies/spec.md) · [Hosted acceptance](../specs/048-consent-policies/verification.md#hosted-acceptance) · [Tasks](../specs/048-consent-policies/tasks.md)

## Completed — M05-D external sign-in for ordinary accounts, 14 December 2026

Operators can configure one fixed HTTPS OpenID Connect provider. Ordinary account holders with an authenticator app can link an external identity with fresh local proof, sign in with the provider and local app, and remove the link without contacting the provider. Federation defaults to off. No account is created or joined by email. [PR #217](https://github.com/mosesparadise/OpenIdentityAdmin/pull/217) · [Operator guide and hosted results](../specs/047-oidc-federation/verification.md#hosted-acceptance) · [Tasks](../specs/047-oidc-federation/tasks.md)

Second-administrator onboarding remains an open continuity dependency tracked in M02-A.

## Completed — M05-C credential loss policy, 13 December 2026

The [credential loss runbook](operations/credential-loss.md) covers partial access, interrupted recovery, complete loss and suspected compromise. Without supported proof, the original account can remain inaccessible permanently. This closes the policy question without adding an override. Second-administrator onboarding remains an open M05 dependency tracked in M02-A. [Tasks](../specs/046-credential-loss/tasks.md) · [Policy walkthrough](../specs/046-credential-loss/verification.md)

## Completed — administrator passkeys, 13 December 2026

Administrators with an authenticator app can add, replace or remove one passkey and use it to sign in with device verification. Each explicit application sign-in requires fresh proof. Replacing or recovering the app retires the administrator passkey. [PR #214](https://github.com/mosesparadise/OpenIdentityAdmin/pull/214) · [Operator guide and hosted results](../specs/045-administrator-passkeys/verification.md#hosted-acceptance) · [Tasks](../specs/045-administrator-passkeys/tasks.md)

## Completed — ordinary passkeys, 13 December 2026

Ordinary account holders with an authenticator app can add a passkey, sign in with device verification, and replace or remove their passkey. Password plus app sign-in remains available. [PR #212](https://github.com/mosesparadise/OpenIdentityAdmin/pull/212) · [Operator guide and hosted results](../specs/044-ordinary-passkeys/verification.md#hosted-acceptance) · [Tasks](../specs/044-ordinary-passkeys/tasks.md)

## Completed — ordinary authenticator apps and recovery codes, 12 December 2026

Ordinary account holders can set up an authenticator, sign in with a password and a fresh app code, and manage recovery codes or replace a device. Using a recovery code requires proof from a replacement app and a separate sign-in. [PR #210](https://github.com/mosesparadise/OpenIdentityAdmin/pull/210) · [Operator guide and hosted acceptance](../specs/043-ordinary-authenticators/verification.md#hosted-acceptance) · [Delivery register](../specs/043-ordinary-authenticators/tasks.md)

## Completed — optional self-service password reset, 12 December 2026

An ordinary password holder can request a reset from **Forgot password?** when the operator enables the feature. It requires the username and a confirmed email address held by no other account. Shared addresses still require administrator help. [PR #208](https://github.com/mosesparadise/OpenIdentityAdmin/pull/208) · [Operator guide and hosted acceptance](../specs/042-self-service-password-reset/verification.md#hosted-acceptance) · [Delivery register](../specs/042-self-service-password-reset/tasks.md)

## Completed — shared password limit for recovery settings, 12 December 2026

Ordinary sign-in and recovery settings now count current-password checks against one limit across issuer replicas. Exhausting the limit leaves live sessions and emailed codes usable. [PR #206](https://github.com/mosesparadise/OpenIdentityAdmin/pull/206) · [OS-02 regression and acceptance](../specs/040-ordinary-issuer-session/verification.md#os-02-recovery-password-regression)

## Completed — optional public registration, 12 December 2026

Public registration is off by default. When enabled, a person with an unused email address can enter a single-use code within 15 minutes, choose credentials and sign in separately. Administrators can continue managing shared mailboxes. [PR #204](https://github.com/mosesparadise/OpenIdentityAdmin/pull/204) · [Operator guide and hosted acceptance](../specs/041-optional-public-registration/verification.md#hosted-acceptance) · [Delivery register](../specs/041-optional-public-registration/tasks.md)

## Completed — ordinary issuer sign-in and sign-out, 11 December 2026

Eligible ordinary password holders can visit `/account` over HTTPS on the enabled issuer. Their session lasts 15 minutes from sign-in. Confirming sign-out ends that browser’s session, and recovery actions require fresh password proof. This completes the sign-in and sign-out slice of M05-B. [PR #201](https://github.com/mosesparadise/OpenIdentityAdmin/pull/201) · [Operator guide and hosted acceptance](../specs/040-ordinary-issuer-session/verification.md#hosted-acceptance)

## Completed — controlled ordinary account deletion, 10 December 2026

An administrator with current `users.delete` authority and recent MFA can permanently close an ordinary account in **Users**. Acceptance blocks the old subject immediately. Cleanup releases the username only after it removes the live profile and credentials. The job receipt expires under the configured retention period, and the subject reservation persists. This completes M05-A. [PR #197](https://github.com/mosesparadise/OpenIdentityAdmin/pull/197) · [Operator guide and hosted acceptance](../specs/039-controlled-account-deletion/verification.md#hosted-acceptance)

## Previous delivery — issuer-confirmed specialist role permissions, 8 December 2026

In **Roles**, an administrator with both `roles.permissions` and `administrators.assign` can review, remove or restore one product permission on a specialist role. The original administrator confirms the exact change at the issuer with a password and an unused authenticator code. PostgreSQL and SQL Server verified member access, one-time confirmation and audit rollback. Chromium and WebKit exercised the workflow on both providers. [PR #194](https://github.com/mosesparadise/OpenIdentityAdmin/pull/194) · [Operator guide and hosted acceptance](../specs/038-role-permission-administration/verification.md)

## Previous delivery — ordinary user claim assignment, 7 December 2026

In **Users → Manage claims**, an administrator with `users.write` and recent MFA can assign a configured attribute to an ordinary account. Each deployment defines its permitted types and values. The default catalogue is empty. Each assignment records one audit event and preserves the issuer’s token and UserInfo disclosure policy. [PR #191](https://github.com/mosesparadise/OpenIdentityAdmin/pull/191) · [Provider and browser evidence](../specs/037-ordinary-user-claims/verification.md#hosted-acceptance)

## Previous delivery — ordinary account recovery, 7 December 2026

In **Users**, an administrator with `users.recovery` and recent MFA can request delivery of a password-reset code to an ordinary account’s confirmed address. Existing password holders can confirm their address at the issuer’s `/account/recovery/account` page. Requesting recovery preserves existing access. Completing the reset ends issuer sessions and revokes application grants and revocable tokens. [PR #188](https://github.com/mosesparadise/OpenIdentityAdmin/pull/188) · [Provider and browser evidence](../specs/036-ordinary-account-recovery/verification.md#hosted-acceptance)

## Previous delivery — ordinary account unlock, 6 December 2026

In **Users**, an administrator with `users.unlock` and recent MFA can clear an enabled ordinary account’s active sign-in lock. The failed-attempt counter resets and one audit records who unlocked the account. Unlock preserves the security stamp, so an unexpired, unrevoked session can resume just as it can after natural lock expiry. [PR #185](https://github.com/mosesparadise/OpenIdentityAdmin/pull/185) · [Provider and browser evidence](../specs/035-ordinary-account-unlock/verification.md#hosted-acceptance)

## Previous delivery — ordinary account disablement, 6 December 2026

In **Users**, an administrator with `users.disable` and recent MFA can review an ordinary account, select a reason and confirm disablement. The change blocks new sign-ins, revokes local sessions and revocable issuer credentials, and records the reason in the same transaction. An API that validates an access token offline can continue to accept it until expiry plus allowed clock skew. Both providers and both browser engines passed on the tree merged at `24b58f2d`. [PR #183](https://github.com/mosesparadise/OpenIdentityAdmin/pull/183) · [Verification evidence](../specs/034-ordinary-account-disablement/verification.md#hosted-acceptance)

## Previous delivery — ordinary user custom role removal, 6 December 2026

In **Users → Manage roles**, administrators with current `users.write` and recent MFA can confirm removal of one assigned custom role. The user’s other memberships and the role’s other members are preserved. PostgreSQL, SQL Server, Chromium, WebKit and deployed Aspire checks passed on the tree merged at `d5f5c20f`. [PR #181](https://github.com/mosesparadise/OpenIdentityAdmin/pull/181) · [Verification evidence](../specs/033-custom-role-removal/verification.md#hosted-acceptance)

## Previous delivery — ordinary user role assignment, 5 December 2026

Administrators with current `users.write` and recent MFA can assign a custom role from **Users → Manage roles**. The editor shows the complete current membership and checks its version before every assignment. PostgreSQL, SQL Server, Chromium, WebKit and deployed Aspire verification passed on the tree merged at `563edfea`. [PR #179](https://github.com/mosesparadise/OpenIdentityAdmin/pull/179) · [Verification evidence](../specs/032-custom-role-assignment/verification.md)

## Previous delivery — custom role creation, 5 December 2026

Administrators with current `roles.write` and recent MFA can open **Roles → Create role** and enter a name. The role starts with no members or permissions. Creation and its audit commit together on PostgreSQL and SQL Server. Chromium, WebKit and the deployed Aspire samples passed on the tree merged at `682e13cf`. [PR #177](https://github.com/mosesparadise/OpenIdentityAdmin/pull/177) · [Verification evidence](../specs/031-custom-role-creation/verification.md)

## Previous delivery — searchable role directory, 5 December 2026

Administrators with `roles.read` can open **Roles** in the Development workspace, search persisted Identity roles by name and distinguish reserved roles from custom roles. The API, browser BFF and both documentation viewers use the current grant. PostgreSQL, SQL Server, Chromium and WebKit passed on the tree merged at `7f882b71`. Role creation, assignment and permission editing remain open in M05-A. [PR #175](https://github.com/mosesparadise/OpenIdentityAdmin/pull/175) · [Usage and hosted acceptance](../specs/030-role-directory/verification.md#hosted-acceptance-on-main)

## Completed — ordinary account creation and profile editing, 5 December 2026

Administrators with current `users.write` authority can create ordinary accounts and edit their usernames and email addresses in the Development Users workspace. Writes require recent MFA. Conditional updates protect concurrent edits, and the profile change and audit event commit together. The account editor merged at `76d844a7` after all 149 checks passed. Roles, claims, permission administration, disablement, unlock, controlled deletion and recovery initiation remain open in M05-A. [PR #172](https://github.com/mosesparadise/OpenIdentityAdmin/pull/172) · [Using the editor](../specs/028-user-account-editor/verification.md#using-the-editor) · [Hosted acceptance](../specs/028-user-account-editor/verification.md#hosted-acceptance-on-main)

## Completed — Scalar and Swagger UI for the management contracts, 4 December 2026

Signed-in administrators can open either viewer from the Development workspace and select the permission-filtered Admin API or Browser BFF document. The Swagger UI bundle includes DOMPurify 3.5.1. All 149 checks passed on the tree merged to main at `2389b669`. [PR #173](https://github.com/mosesparadise/OpenIdentityAdmin/pull/173) · [Hosted verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47445647940) · [Management contract walkthrough](../specs/026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)

## Previous delivery — searchable user directory, 2 December 2026

M05-A’s first increment is on main at `0396272d`. In the Development administration workspace, administrators with the current `users.read` grant can search Identity accounts by username and see each account’s ID, username and enabled state. PostgreSQL, SQL Server, Chromium and WebKit verified the directory. The next M05-A increment is account creation and profile editing. [PR #170](https://github.com/mosesparadise/OpenIdentityAdmin/pull/170) · [Directory acceptance and usage](../specs/027-user-directory/verification.md)

## Previous delivery — managed client profiles, credentials and documentation, 1 December 2026

The user selected M04-B, M04-C and M04-D. The [feature specification](../specs/026-managed-client-profiles/spec.md) and [task register](../specs/026-managed-client-profiles/tasks.md) track protocol prerequisites, credential management, integration examples and protected documentation.

PR152 delivered public device authorization on `main` at `41fff253`, completing T004. Administrators can register and retire a device. The user enters its code at the issuer, completes fresh MFA, and approves or denies the named application and scopes. Both providers verified polling limits, expiry at ten minutes, a single redemption and access to the orders API. [Device verification](../specs/026-managed-client-profiles/verification.md#integrated-device-authorization) · [Device integration guide](../specs/026-managed-client-profiles/quickstart.md#register-and-verify-a-public-device)

PR149 delivered confidential machine clients on `main` at `ff315aa7`, completing T003. Administrators can register a service, copy its one-time secret and assign API scopes. The service can obtain a signed access token for one authorized API audience. PostgreSQL and SQL Server verified issuance, access to the orders API, secret replacement and disablement. [Machine-client verification](../specs/026-managed-client-profiles/verification.md#confidential-machine-clients) · [Service integration guide](../specs/026-managed-client-profiles/quickstart.md#confidential-machine-client)

PR146 delivered public browser registration on `main` at `f551d6bd`, completing T002 alongside PR143’s native client. Administrators register exact HTTPS callbacks and allowed browser origins separately. PostgreSQL and SQL Server journeys verified S256 code exchange, UserInfo, refusal to disclose to another registered client’s origin, and withdrawal of access on disablement. All 149 hosted checks passed. [Browser verification](../specs/026-managed-client-profiles/verification.md#public-browser-registration) · [Integration guide](../specs/026-managed-client-profiles/quickstart.md#public-browser-client)

PR150 delivered T005 on `main` at `1f79cb7d`. Administrators can register and rotate public keys for machine and confidential web clients. Both PostgreSQL and SQL Server verified signed token requests, refusal of reused assertions after rotation, and access to the orders API. The confidential web journey also verified user MFA, consent, S256 and the updated callback. [PR #150](https://github.com/mosesparadise/OpenIdentityAdmin/pull/150) · [Acceptance](../specs/026-managed-client-profiles/verification.md#t005-acceptance-on-main) · [Integration guide](../specs/026-managed-client-profiles/quickstart.md#confidential-web-application-with-a-public-key)

PR147 delivered T006 on main at `c137a9ea`. The editor and guide cover all seven supported registration modes. In the opt-in Development demo, signed-in administrators can read the operations allowed by their current permissions in Scalar or Swagger. T007 is complete. Both database providers and both browser engines passed. Independent review verified 6,909 native executions and all 17 coverage floors. [PR #147](https://github.com/mosesparadise/OpenIdentityAdmin/pull/147) · [Hosted acceptance](../specs/026-managed-client-profiles/verification.md#t006-and-t007-acceptance-on-main) · [Developer guide](../specs/026-managed-client-profiles/quickstart.md#read-the-versioned-management-contracts)

All seven M04-E profiles now have hosted evidence from React registration through token issuance. The final profile was the public browser client. After user MFA and consent, its registered HTTPS origin redeemed the code using S256 and read the user’s subject from UserInfo. Chromium and WebKit passed on PostgreSQL and SQL Server. M05-A general user administration starts with the [user directory](../specs/027-user-directory/spec.md). Manual accessibility, Windows and native app-link association checks remain open. [Public browser acceptance](../specs/026-managed-client-profiles/verification.md#hosted-acceptance-of-the-public-browser-client-journey) · [Public native acceptance](../specs/026-managed-client-profiles/verification.md#hosted-acceptance-of-the-public-native-browser-journey)

## Previous delivery — application cloning and permanent retirement, 15 November 2026

Feature025 completes the selected M04-A clone and controlled-delete journeys for the managed
confidential web profile. The user selected permanent retirement with history retained.
[PR138](https://github.com/mosesparadise/OpenIdentityAdmin/pull/138) delivers cloning;
[PR139](https://github.com/mosesparadise/OpenIdentityAdmin/pull/139) delivers retirement,
squash-merged as `92849d2bb7ec37c13d9e7f6be8f7abf3f23b1466`. Retirement stops new issuance/current UserInfo, hides
the application from the ordinary list, reserves its client ID and preserves native/audit
history. Durable grant revocation remains observable through Retired applications after
reload/re-login or response loss; stopped work requires explicit fresh approval.

[CI618](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/43680949577) and
[retirement acceptance](../specs/025-application-clone-retirement/retirement-acceptance.md)
record the actual reviewed source, original artifacts and qualifications. All 36 feature tasks
are complete for internal development after this reviewed documentation follow-up. Existing
offline JWTs can remain valid until expiry, and remote relying-party sessions are not erased.

The feature025 implementation batch is complete. The Windows Docker Desktop walkthrough remains
a human activity; M05-A general user administration is a later engineering candidate. Broader
M04-B/C profiles and credentials and protected documentation remain separate work. All existing
manual, Firefox/A-009, historical, dormant-refresh, vendor and external release gates stay open.

## Previous delivery — managed application cloning, 15 November 2026

[PR138](https://github.com/mosesparadise/OpenIdentityAdmin/pull/138) is squash-merged as
`0366f5f1ebdca7797edd6dfd6954715b0545dd63`. Administrators can review and clone supported
configuration into a separate disabled application with a fresh one-time secret and no
copied grants, consent or history. Explicit enablement and fresh sign-in remain separate.
[CI611](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/43658815612)
passes all 141 jobs. Independent original-evidence reconciliation verifies 135 archives,
117 ordinary reports / 6,466 native passes, 139 UI and 46 Node cases, 147 mutation kills,
and 114 coverage inputs meeting all 17 unchanged module floors. Four actual clone journeys
pass across PostgreSQL/SQL Server and Chromium/WebKit. Source, tested merge and squash
share tree `3c8c42e678a1c886ae568c8552912594933eb864`.
[Clone acceptance and limitations](../specs/025-application-clone-retirement/clone-acceptance.md).
The covered Host suite passes in 136.721 seconds against its unchanged 180-second bound,
with eight conservative slots and preserved exclusive groups. Earlier failed attempts
and their diagnostic limits remain recorded. Retirement is not delivered by this increment.

## Previous delivery — interactive Aspire sample, 14 November 2026

Feature024 is delivered for internal development. [PR136](https://github.com/mosesparadise/OpenIdentityAdmin/pull/136)
is squash-merged as `f2cccffcf79c0dc40ff2adefd2a778d0ef6db032`; this reviewed documentation
follow-up completes T014. The ordinary Aspire `local-demo` includes a separate managed
sample client and synthetic orders API. Manual administrator UI registration, protected
dashboard configuration, fresh password/MFA consent, current UserInfo, offline JWT API
access and local sample logout are available on main. No custom PowerShell is required.

[CI603](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/43620484227)
passes all 141 jobs. Independent reconciliation verifies all 135 original archives,
117 ordinary native reports / 6,398 passing executions, 143 mutation kills, 132 UI and
46 Node cases, and 114 coverage inputs meeting all 17 module floors. All four real
PostgreSQL/SQL Server × Chromium/WebKit sample journeys pass. Source, tested merge and
squash share tree `ddf5e4a8aa9ae988ff9673c097ba567dd4b17c83`.
[Acceptance, original receipts and limits](../specs/024-aspire-sample-client-api/acceptance.md).

Host runtime 177.315 seconds against its unchanged 180-second bound is a reliability
qualification, not a stability or CI601 root-cause claim. Preserve CI599–CI602,
feature023's unexplained CI590/CI592 failures and the consumed-callback restart limit.
The API's offline revocation limit and sample logout's local scope remain explicit.

**Next practical activity:** perform the actual Windows Docker Desktop
[walkthrough](../specs/024-aspire-sample-client-api/quickstart.md) and record observed results.
Feature025 now delivers M04-A clone/permanent retirement as described above.
M05-A general user administration remains a later candidate slice.
Keep dormant refresh visible; do not activate it or repeat completed implementation.

All six historical findings and human/Windows/Firefox/A-009/refresh/vendor/production/
public-release gates remain open. Draft PR69 is preserved. No expired diagnostic
approval is renewed. Hosted originals begin expiring on 21 November; local/task copies
are not a permanent external archive.

## Previous delivery — consented scopes and UserInfo, 14 November 2026

Feature023 T001–T016 and the selected M03-A–M03-C managed-profile scope are complete
for internal development. [PR134](https://github.com/mosesparadise/OpenIdentityAdmin/pull/134)
is squash-merged as `eb2458ad71a53e949ea8d7e715e66e0a8d5c84dd`. Explicit requested-scope consent, exact native
scope/audience/consented-email issuance and current-authority GET/POST UserInfo are
available on main. The temporary assignment hold is removed; fixed BFF login/logout
and both no-UserInfo-send guards remain intact.

[CI594](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/43588408738)
passes all 136 jobs: 113 native reports/6,300 executions, 140 mutation kills, 132 UI and 46
Node cases, 110 original coverage inputs and all 15 unchanged floors. All 130 original
archives are reconciled; source, tested merge and squash have the same tree.
[Acceptance, reviews and limits](../specs/023-scope-audience-catalogue/consent-acceptance.md).
Acceptance retains CI590's unexplained demo restart and CI592's theme-contrast failures
as reliability qualifications. Current original cases pass without weakening their
assertions. No cause, fix or stable-suite claim is inferred. Preserve CI586–CI593.

Run the [ordinary Aspire walkthrough](../specs/023-scope-audience-catalogue/quickstart.md).
**Historical recommendation, now delivered above:** the Aspire sample relying-party
application and API exercising consent, tokens and UserInfo (M04-D).
No further implementation or renewed SQL diagnostics are part of this completed batch.
All six historical findings and human/Windows/Firefox/A-009/refresh/vendor/production/public-release gates remain open.

## Historical delivery checkpoints

The pending, next-step and assignment-hold statements below describe their dated
checkpoints and are superseded by the current delivery above.

## Accepted baseline — managed policy bindings, 14 November 2026

Feature023 T001–T009 are complete for internal development. T009 is squash-merged in
[PR132](https://github.com/mosesparadise/OpenIdentityAdmin/pull/132) as
`7d4fe56e163f4a6c6133842aa7d4e7c69bdd093f`. Managed interactions now retain bounded current-policy snapshots,
digests and scope/audience references, with additive migrations preserving legacy
rows and histories on both providers. Aspire 13.6.5 fixes the restore-blocking advisories.

[CI581](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/43542395165)
passes all 130 jobs at `4ae6c03e56ab9ca6377b6dea2537f7f405e6b146`: 107 native reports /
6,181 passing executions, 134 mutation kills, 132 UI cases, 46 Node cases and 104
original coverage inputs meeting all 15 unchanged floors. All 124 original archives
were downloaded and reconciled. Independent source/evidence reviews pass; the source,
tested merge and squash share one tree. [Acceptance and limits](../specs/023-scope-audience-catalogue/policy-acceptance.md).

**Nonempty scope assignments still pause application sign-in/token issuance.**
Public managed flows remain exact OpenID-only. **Next: T010 — requested/granted scope
decisions and explicit consent disclosure**, with current-policy and real cache/race
checks. T011 extends issuance; T012–T014 add UserInfo and integrated journeys.
T010–T016 and M03-B/C completion remain open.

Use the [ordinary Aspire walkthrough](../specs/023-scope-audience-catalogue/quickstart.md).
Preserve failed CI578–580 receipts and branches 135/136/138/139; never merge isolated
workflows 136/139 or repeat completed SQL diagnostics. Native artifact downloads work;
no network settings change is needed. Local disk-capacity failures remain failed
receipts. All six historical findings and human/Windows/Firefox/A-009/refresh/vendor/
production/public-release gates remain open. This Markdown follow-up records runtime
acceptance; its lighter checks are not another full runtime execution.

## Previous delivery — application scope assignment, 8 November 2026

Feature023 T001–T008 are complete for internal development. T008 is squash-merged
in [PR130](https://github.com/mosesparadise/OpenIdentityAdmin/pull/130) as
`41a93fd0e795c195670f4bb27299050e42b50ae2`. The existing Aspire application editor now supports explicit
scope assignment/removal with current authority, version/audit atomicity, search,
confirmation and deliberate recovery on both providers.

CI568 at `7eb152a963bf780a7e1ffd428a69af5ccabdb43c` passes all 130 jobs: 107 native reports/6,157 executions,
130 mutation kills, 132 UI cases, 46 Node cases and 104 original coverage inputs meeting
all 15 unchanged floors. Independent reviews pass; the tested merge and squash share
the reviewed source tree. [Acceptance and limits](../specs/023-scope-audience-catalogue/assignment-acceptance.md).

**Nonempty assignments currently pause that application's sign-in/token issuance.**
The UI explains this before save. Clearing all additional scopes restores fresh-sign-in
eligibility; untouched applications retain their original behavior. Extended scope
consent/issuance and UserInfo are not yet available.

**Historical next step, now delivered: T009 — current catalogue policy snapshots and managed-interaction bindings**,
preserving legacy rows and both-provider upgrades. Then T010 consent and T011 issuance;
T012–T014 cover UserInfo and integrated journeys. T010–T016 and M03-B/C remain open.

Use the [ordinary Aspire walkthrough](../specs/023-scope-audience-catalogue/quickstart.md). Preserve failed receipts and
branches 135/136/138/139; never merge isolated workflows 136/139. Do not repeat completed
SQL diagnostics. All six historical findings and human/Windows/Firefox/A-009/refresh/
vendor/production/public-release gates remain open. This Markdown follow-up records
accepted runtime evidence, not another full runtime run.

## Previous delivery — scope and audience catalogue, 8 November 2026

Feature023 T001–T007 and M03-A catalogue management are accepted for internal development.
[PR128](https://github.com/mosesparadise/OpenIdentityAdmin/pull/128) is squash-merged as
`57c11e395d92a3e7d62e64c48a5345fa5c5c0cd2`. **Scopes** and **Audiences** are available through the ordinary Aspire
`local-demo` UI, with search, creation/editing, current references and explicit durable
deletion/status/recovery. The versioned Admin API and fixed BFF enforce current authority,
native CSRF, original approval deadlines and atomic audit on both relational providers.

CI563 passes all 130 jobs at reviewed source `932a71d1e071c3b07abb81f03a9d91f2303c0750`. Its tested merge and squash have
the same tree. Independent evidence review reconciles 107 ordinary native reports with
6,090 passing executions, 128 mutation kills, 111 UI cases, 46 Node contracts and 104 original
coverage inputs meeting all 15 unchanged floors. Both providers and retained Chromium/
WebKit journeys pass. [Acceptance, source bindings and evidence limits](../specs/023-scope-audience-catalogue/acceptance.md).

**Historical next step, now delivered: T008 — explicit application scope assignment**, using an additive versioned
subresource and the existing application editor. Preserve current application versions,
fresh-MFA authority, native scope permissions, old editor behavior and governance ordering
with catalogue deletion. Follow with T009 policy/interaction bindings and T010 consent;
claims and UserInfo remain T011–T014. Catalogue creation alone changes no application
grants or token contents. M03-B/C and feature-wide T015/T016 remain open.

Use the [Aspire catalogue walkthrough](../specs/023-scope-audience-catalogue/quickstart.md); no custom PowerShell is required.
Preserve the original failed receipts, branches 135/136 and frozen provider producer.
Do not merge branch136's isolated workflow or repeat completed SQL diagnostics. All six
historical findings and human/Windows/Firefox/A-009/refresh/vendor/production/public-release
gates remain open. This Markdown follow-up records accepted runtime evidence; its lighter
checks are not another full runtime execution.

## Previous delivery — pilot replay correction, 7 November 2026

Feature022 T001–T009 are complete for internal development. The selected T008,
SQL Server validation and T009 batch is squash-merged in
[PR126](https://github.com/mosesparadise/OpenIdentityAdmin/pull/126) as
`c2e41521ece542a92fa7ddb8867834b3d81b9ee3`. CI553 passes all 126 jobs at reviewed
source `0be053ea3ee09086634ecf981f3bfb1f01917608`; the tested merge and squash have
the same source tree. Independent review verifies 5,899 native executions,
120 mutation kills, 83 UI cases, 44 Node contracts and 100 original coverage inputs
meeting all 15 unchanged module floors. Both providers pass; SQL Distribution
passes 27/27. [Final acceptance, hashes and retention limits](../specs/022-pilot-replay-serialization/acceptance.md).

The initial pilot replay/late-issuance correction is accepted. The existing
administrator UI, application editor, disable/re-enable and grant revocation remain
available through native Aspire. All six historical findings, refresh activation
and Windows/manual/Firefox/A-009/vendor/production/public-release gates remain open.

Historical next step, now superseded by feature023 above: select the next approved roadmap slice; do not repeat feature022 implementation
or SQL diagnostics. Preserve branches130–133, original failed-run receipts and the
frozen provider-compatibility producer. Branch133’s isolated workflow is diagnostic
only and must not be merged. This prose follow-up records accepted runtime evidence;
its lighter documentation checks are not a new full runtime verification.

## Historical checkpoints

The dated notices below retain the state known at each checkpoint. Their pending,
draft and next-step language is superseded by the current delivery above.

**SQL ordering validated — 7 November 2026:** focused run42398907537 passes27/27,
including both deterministic native-read conformance directions and both ordinary
process directions. The actual matched native lock and gate-wait paths are both
observed. Feature022's remaining step is clean exact-head full acceptance and
independent reconciliation before PR126 can leave draft and be squash-merged.
Required inventory is5,899 native executions with every prior mutation/coverage/
browser gate retained. [Current evidence](../specs/022-pilot-replay-serialization/verification.md).

**Latest feature022 validation — 7 November 2026:** CI552 passes123 jobs; the sole
failed producer is SQL cross-process Distribution, followed by failed acceptance
and skipped coverage aggregation. Earlier response/gate-loss/mutation regressions
now pass on both providers. Retained diagnostics show native token-read blocking
before replay reaches the gate UPDATE; the test correction verifies the exact
conflicting native lock under a gate-owning generation. Focused hosted validation,
clean exact-head full acceptance and PR126 delivery remain pending. Main is still
`8f840f5`; no defect closure or merge is claimed. [Evidence](../specs/022-pilot-replay-serialization/verification.md).

**Current feature022 acceptance batch — 7 November 2026:** the user selected T008,
SQL Server validation and T009. Branch132 adds five pilot replay mutation controls,
both-provider required CI jobs and 2,771-case native inventory, preserving every
earlier administrator identity. [PR126](https://github.com/mosesparadise/OpenIdentityAdmin/pull/126)
is draft. Hosted SQL starts and both providers pass the new mutation controls;
CI551 exposed response-contract and test-observer regressions being corrected.
Twenty-two new native-error publication controls bring Host inventory to 1,874.
Required clean exact-head full verification and integrated review remain open; no merge or correction acceptance is claimed by this candidate. See the
[current evidence](../specs/022-pilot-replay-serialization/verification.md).

**Current delivery — 7 November 2026:** [PR124](https://github.com/mosesparadise/OpenIdentityAdmin/pull/124)
is squash-merged into main as `e44667c45d103cdc3d70427577f89b77539f6f22`.
Both post-merge workflows report success. Durable application grant revocation,
progress and explicit recovery are available in the existing native Aspire UI;
use the [grant walkthrough](../specs/021-application-grant-revocation/quickstart.md).
The M04 rows below now reflect that delivery. Feature021 is complete for internal
development; the older draft/checkpoint notices below are historical.

Next correction: [feature022 pilot replay serialization](../specs/022-pilot-replay-serialization/spec.md).
Its [tasks](../specs/022-pilot-replay-serialization/tasks.md) separate reviewed design,
regression, both-provider persistence/runtime work and integrated acceptance. The
initial replay/late-issuance defect remains open until integrated acceptance.
T001 is reviewed and T002 retains the demonstrated old-source failure. T003–T007
are implemented through branch131 source `6860a6b7b155d931b8d7e7757992ddceb1b428a4`:
gate-owned generation, separately durable consumption, failure/deadline/authority
regressions and both real process directions. PostgreSQL demonstrates the corrected
initial-replay invariant. Final-source scoped runs pass 157 protocol, 1,852 host,
25 distribution and 29 persistence cases, with no skips. Required SQL Server execution is still blocked before
container readiness, so these tasks remain unchecked. Native inventory is reconciled;
T008/T009 mutation/coverage/full CI and integrated delivery remain open. Main remains
PR125's planning squash `8f840f5a22836efd4b74ee5883ec98d04d3c6cec`; no new merge is claimed.
See [current evidence](../specs/022-pilot-replay-serialization/verification.md). Refresh,
all six historical findings and Windows/manual/Firefox/A-009/vendor/production/
public-release gates remain open.

**Grant revocation source accepted — 7 November 2026:** feature021 T001–T018 are complete
for internal development. At `2343f2b`, [CI545](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/42319410601)
passes all 124 jobs on its first attempt. Independent reconciliation binds 118 artifacts,
103 native reports/**5,753 passing executions**, 83 UI cases, 44 Node contracts, 110 demonstrated mutation
kills and 100 coverage inputs meeting all 15 unchanged module floors. Independent arithmetic verifies original method bounds and all 100 current-run build
manifests; known-lossy upstream branch summaries are non-authoritative. [Exact receipts](../specs/021-application-grant-revocation/t018-evidence.json) and
[requirement bindings](../specs/021-application-grant-revocation/t018-requirements.json) retain the earlier browser failure and its correction.
Ordinary native Aspire Chromium demos pass on both providers; retained Chromium/WebKit
recovery uses shipped UI and production Worker fixtures. All 2,663 prior administrator
identities remain, with six added. Final-head checks and reviewed squash
are recorded on [PR124](https://github.com/mosesparadise/OpenIdentityAdmin/pull/124);
it stays draft until those gates pass.
Next: use the [grant walkthrough](../specs/021-application-grant-revocation/quickstart.md), then address the separately tracked initial
pilot replay/late-issuance window. Refresh stays disabled; all six historical findings and
Windows/manual/Firefox/A-009/vendor/production/public-release gates remain open.

**Grant coverage correction — 7 November 2026:** CI544 at `c18569e` passes all124 jobs;
reconciliation verifies5,753 native executions, both native demos and110 mutation kills.
Independent coverage review nevertheless proves that the upstream merge loses branch
metadata. T018 stays open. The correction enforces conservative original-method bounds,
unchanged15-module floors and per-cell before/after DLL/PDB/source/collector bindings.
Saved-report feasibility passes; new exact-head CI provenance and acceptance remain required.
PR124 stays draft/unmerged. The initial pilot replay window and all historical/manual/
public-release gates remain open. See [coverage correction](../specs/021-application-grant-revocation/coverage-correction.md).

**Grant final acceptance correction — 6 November 2026:** T018 review added direct retained-key
isolation evidence for actor, application and action: three cases pass on each real provider,
with exact native identity/audit bindings and no failures/skips. CI543 failed one SQL Server
WebKit logout check because response headers preceded navigation commit. The test now awaits
the same exact destination at commit, retaining its single POST and every denial/nonmutation
check. [Local receipts](../specs/021-application-grant-revocation/t018-local-evidence.json) retain the failure and six corrected-source scope passes.
All 2,663 previous administrator identities remain; six are added (2,669 total).
T018 remains open for the corrected browser run and full final-head artifacts/coverage;
PR124 stays draft/unmerged. No production behavior or existing release gate changed.

**Grant browser recovery accepted — 6 November 2026:** feature021 T016 is complete;
**17 of18 tasks** now have acceptance evidence. All four PostgreSQL/SQL Server ×
Chromium/WebKit BrowserProtection cells pass34/34: **136 total, including eight new
recovery executions**, with zero failures/skips. [Exact receipts](../specs/021-application-grant-revocation/t016-evidence.json)
bind the tested `b2464ce` source and native reports. Lost acceptance recovers the same intent
through real permission denial; stopped work rejects a competing stale continuation and
completes only after fresh confirmation. No production code changed. CI542's unrelated
runner shutdown occurred during governance build; the isolated rerun passed and all124
latest jobs succeed at that tested head (status reconciliation). New-head checks and final
artifact/coverage acceptance remain required. Next: **T018 final acceptance**. PR124 stays draft/unmerged;
main, the initial pilot replay window and all historical/manual/public-release gates remain
unchanged.

**Grant recovery/deadline acceptance — 6 November 2026:** feature021 T015 is complete;
**16 of 18 tasks** now have acceptance evidence. PostgreSQL 13/13 and SQL Server 13/13 pass
on identical source: five new deadline/real late-failure cases per provider plus eight
related regressions. Actual request/transaction timeouts preserve atomic state; a genuinely
failed batch cannot erase peer progress, supersede fresh approval or replace success.
No production change was needed. All 2,649 prior native identities remain, with ten additions
(2,659 total). [Receipts](../specs/021-application-grant-revocation/t015-evidence.json) record exact source/report bindings and review corrections.
Prior CI540 at `9d68c04` passed all 124 jobs; new-head full CI remains required. Next: T016
genuine stopped-job and unknown-acceptance browser recovery, then T018 final acceptance.
PR124 stays draft/unmerged; main, the initial pilot replay window and all historical/manual/
Firefox/A-009/production/public-release gates remain unchanged.

**Grant worker authority acceptance — 6 November 2026:** feature021 T012 is complete;
**15 of 18 tasks** now have acceptance evidence. Seven new cases pass on each real provider
with identical final source and no failures/skips: actual actor deletion after partial progress,
post-save account/permission loss, and both genuine governance/batch commit orders with native
lock-wait observation. Existing worker behavior passes; no production change was needed.
All 2,635 prior native identities remain, with 14 additions (2,649 total). [Receipts](../specs/021-application-grant-revocation/t012-evidence.json)
retain source/report bindings and superseded checks. Prior CI539 at `2ff0877` passed all 124 jobs;
new-head full CI remains required. Next: T015 elapsed deadlines and ordered late-failure capture,
then T016 genuine browser recovery and T018 final acceptance. PR124 stays draft/unmerged;
main, the initial pilot replay window and all historical/manual/Firefox/A-009/production/
public-release gates remain unchanged.

**Grant BFF acceptance — 6 November 2026:** feature021 T010 is complete; **14 of 18 tasks**
now have acceptance evidence. PostgreSQL 16/16 and SQL Server 16/16 pass on identical source.
The BFF now normalizes mutation-only upstream errors on read routes, matching its contracts.
All four routes verify strict output, secrecy, original deadlines, browser-generation changes
and explicit recovery. Native 44/44 and Node 44/44 contracts pass; all 2,603 prior native identities
remain and 32 are added. [Receipts](../specs/021-application-grant-revocation/t010-evidence.json)
retain rejected attempts. Prior CI538 at `6d02ec2` passed 124 jobs; new-head CI remains required.
Next: T012 deleted-actor and ordered authority/batch-commit evidence. T012/T015/T016/T018 remain
open. PR124 stays draft/unmerged; main, the initial pilot replay window and all historical/
manual/Firefox/A-009/production/public-release gates remain unchanged.

**Grant admission and status acceptance — 6 November 2026:** feature021 T008 is complete;
**13 of 18 tasks** now have acceptance evidence. Ten focused cases pass on each real provider
with zero failures/skips: current permission/MFA, post-save authority, latest-ten status,
and original HTTP publication/cleanup deadlines. [Receipts](../specs/021-application-grant-revocation/t008-evidence.json)
retain rejected harness/environment attempts and the final source bindings. Prior CI536 at
`9e7293f` passed all 124 jobs; the new head still requires full CI. Next: T010 BFF response
and browser-session boundary verification. T010/T012/T015/T016/T018 remain open. PR124 stays
draft/unmerged; the initial pilot replay window and all historical/manual/Firefox/A-009/
production/public-release gates remain open. Main is unchanged.

**Grant target protection complete — 6 November 2026:** run535 at `bdad762` passes all
124 jobs; independent reports reconcile 586 selected native passes. The remaining persisted
administrator-ID target guard now passes on both real providers with unchanged state,
restoration and authorized same-intent admission. T005/T006 are complete; feature021 is
**12/18 complete**. [Remaining tasks](../specs/021-application-grant-revocation/tasks.md) are T008/T010/T012/T015/T016/T018.
Next: verify this test-only head and complete fresh permission/MFA, deadline/publication
and latest-ten status acceptance in T008, then remaining authority/BFF/browser recovery.
PR124 stays draft; the initial pilot replay/late-issuance window and all historical/manual/
Firefox/A-009/production/public-release gates remain open. Main is unchanged.


**Pilot replay reproduced and bounded correction — 6 November 2026:** prior run534 at
`2a18e68` passes all 124 jobs; both providers verify the new grant target-denial checks.
A controlled PostgreSQL test now reproduces the older replay failure: replay revocation
precedes the winner's token insertion, and later replay omits chain cleanup. The scoped
correction repeats native cleanup for exactly bound, already-revoked pilot codes while
preserving rejection. Controlled tests pass on both providers, including12binding
negatives, actual cleanup-write failure and an unaffected authorization. The initial
replay/late-issuance window remains unresolved; this is not full race prevention.
[Evidence and limits](../specs/021-application-grant-revocation/hosted-verification.md) retain both the original failure and corrected results.
Feature021 remains10/18complete. Next: verify the corrected head, then finish administrator-ID,
current-authority, API/BFF and browser-recovery obligations. PR124 stays draft; main and
all historical/manual/Firefox/A-009/production/public-release gates remain unchanged.


**Grant-revocation race and cross-instance evidence — 6 November 2026:** run533 at
`da6f378` verifies 230 native passes across both grant and managed-issuance suites.
Feature021 T009/T014 are complete; 10 of 18 tasks now have acceptance evidence.
Full CI remains rejected for an unused import (corrected) and an older native code-replay
revocation failure (unresolved; exact assertion retained with safe diagnostics).
New HTTP target-denial checks need hosted execution; administrator-ID, authority,
API/BFF failure and browser-recovery gaps remain explicit in [tasks](../specs/021-application-grant-revocation/tasks.md).
Next: verify the target checks and deterministically isolate the replay ordering, then
finish those remaining acceptance obligations. PR124 stays draft; main and all
historical/manual/Firefox/A-009/production/public-release gates remain unchanged.


**Grant-revocation verified progress — 5 November 2026:** run531 at `0a5fc76` passes all
124 jobs. Raw evidence confirms 50 grant and 24 persistence cases/provider, both native
demos, all four retained protection-browser cells, 110 mutation kills and all 15 coverage
floors. Independent review closes feature021 T007/T011/T013/T017; T001–T004 were already
complete. New issuance-race extensions and two commit-timed cross-instance cases build
and pass source review, with hosted execution pending. Next: verify those additions,
then complete the specific target/authority/API/BFF/browser-recovery gaps in feature021
[tasks](../specs/021-application-grant-revocation/tasks.md). PR124 remains draft; main and historical/manual/release gates stay unchanged.


**Grant-revocation boundary progress — 5 November 2026:** run530 executes 47/48 grant
cases successfully on each provider, including alternate approver, factor generation and
24-hour replay expiry. The missing-lock fixture fails restrictive FK setup; its correction
preserves all constraints and now removes the actor's dependent ceremony material first.
Four additional admission/re-enable cases cover both ordered commits with native lock-wait
observation; build, source review and all 74 selection controls pass. Corrected provider
execution remains pending. Next: verify these cases, finish issuance/cross-instance and
remaining boundary acceptance. PR124 stays draft; historical/manual/release gates persist.


**Grant-revocation inventory correction — 5 November 2026:** run529 passes the UI fix
but stops96native/browser jobs at stale selection-control counts; one further job fails
NuGet restore. The corrected three control suites preserve all prior identities and pass
all 74 selection controls after four reproduced failures. Eight new authority/replay cases
still require hosted execution. Next: verify the corrected candidate and finish ordered
races/native cross-instance acceptance. PR124 remains draft; all existing release gates persist.


**Grant-revocation integrated progress — 5 November 2026:** run528 at `a2f1595`
confirms the Worker correction: both native Aspire demos pass3/3; grant suites pass44
and persistence24 on each real provider; all four protection-browser cells pass32;
all 12new grant behavioral mutants are killed. Feature021 T004 migration verification
is complete. [Raw artifact reconciliation](../specs/021-application-grant-revocation/hosted-verification.md) retains the rejected
119success/four-failure/one-skipped run. The UI polling test now waits for actual async
publication; two WebKit jobs failed NuGet restore. Eight additional authority/replay
cases compile and preserve all2,565prior test identities; execution remains pending.
**Next:** verify the corrected candidate, then finish the remaining ordered races,
cross-instance native enforcement and boundary acceptance. PR124 remains draft; main
and all historical/manual/public-release gates remain unchanged.


**Grant-revocation hosted verification — 5 November 2026:** implementation is published
at `a1b809cb4e0c075dd1475d6a048560fc7481f8d4` in draft PR124. Run527 passes both
ordinary grant lanes and PostgreSQL persistence, but is not accepted. Confirmed corrections
cover imports, the mutation-job timeout assertion and a stale noncompiling permission
mutant. The local-demo graph omitted Worker; it now composes the processor after migrations
with Platform-only access. Both-provider graph cases fail before and pass after this fix.
A prior browser focus check now waits for required focus; NuGet resets remain separate.
Run527 finishes109successful/14failed/one skipped; corrected full acceptance remains open.
See [hosted evidence](../specs/021-application-grant-revocation/hosted-verification.md).
**Next:** corrected hosted execution plus the remaining feature021 authority/race and
integrated acceptance cases. Main, draft status and all historical/manual/release gates
remain unchanged; do not repeat delivered feature020.


**Grant-revocation implementation in progress — 5 November 2026:**
[Feature021](../specs/021-application-grant-revocation/spec.md) on `128-application-grant-revocation` implements the selected
policy: applications must be disabled and remain disabled until revocation succeeds.
Accepted jobs continue after logout/MFA expiry with current effective-account/permission
checks. Neither decision remains pending. Additive migrations, native batches, audit,
worker, API/BFF contracts and the confirmation/progress/recovery UI are implemented in
the worktree. [Partial verification](../specs/021-application-grant-revocation/verification.md) records44 grant cases on each real provider, both-provider Worker restart/contention,
4 native contract cases,44 Node contract controls and83 UI cases. The shared actual
browser/native Aspire grant journey is implemented and compiled. Hosted browser execution,
remaining authority/race edge cases, behavioral mutants and full exact-head acceptance
remain open. PR124 remains draft; main is `dce682f9812d228b41ae7fad1dcb1f6636f40d38`.
**Next:** finish the required boundary/integrated evidence and reviewed delivery; do not
repeat feature020. All historical/manual/Firefox/A-009/vendor/production/public-release
gates remain open. This supersedes the earlier requirements-only checkpoint.


**Managed application lifecycle delivered — 5 November 2026:**
[PR #122](https://github.com/mosesparadise/OpenIdentityAdmin/pull/122) is squash-merged as
`0ce00a22f4534847bb7ae5731ae20bf6b6c3064f`. Main now offers Disable/Re-enable in application details through the ordinary
Aspire `local-demo` profile. Disable stops new sign-ins/token issuance; re-enable requires
fresh issuer proof, preserves credential expiry and cannot revive old artifacts. Existing
grants are retained; bulk revocation is separate. [Accepted evidence](../specs/020-application-lifecycle/verification.md#accepted-internal-delivery--5-november-2026)
records 122 successful jobs,5,531 ordinary native passes,62 UI/44 Node controls, both real
providers/retained browsers/native demos,98 coverage inputs/15 unchanged floors and 98
behavioral mutation kills. Feature020 T001–T017 is complete internally.
**Next:** exercise the local walkthrough from main, then define the separate grant-revocation
slice, including durable jobs and current authority; do not repeat accepted lifecycle work.
Refresh remains disabled. Actual Windows/manual accessibility, Firefox/A-009, all six historical
findings and human/vendor/production/public-release gates remain open. Earlier notices below
retain their historical checkpoints and are superseded by this delivery.

**Lifecycle deadline observation correction — 5 November 2026:** Run521 passes both native demos, both persistence suites, all four protection browser cells and all98 mutation controls, but remains rejected for one older direct browser-body read in the pending OriginalDeadline fixture. The reviewed correction uses actual UI expiry and an opt-in final BFF write witness, retaining original deadlines, completion, single-send and secret-suppression assertions. Corrected local/hosted acceptance remains pending; PR122 stays draft. [Evidence](../specs/020-application-lifecycle/hosted-verification.md#original-deadline-publication-observation-correction). All historical/manual/public-release gates remain open.

**Passive browser observation correction — 5 November 2026:** Run519 passes both WebKit protection suites31/provider, all98 mutation controls and both persistence suites21/provider, but is rejected for SQL demo and PostgreSQL Chromium inspector-body failures. The reviewed correction requires actual UI consumption, exact request/version binding, native authentication of the original displayed credential before replacement, and existing privacy checks without fetch interception or mutation retry. Harness106 and the exact native credential pair pass locally on both providers. Required corrected hosted acceptance remains open; PR122 stays draft. All historical/manual/public-release gates remain unchanged. See [evidence](../specs/020-application-lifecycle/hosted-verification.md).

**Lifecycle verification update — 5 November 2026:** T016 now has exact discovery and both-provider focused mutation receipts at a87a96d. Run518 passes both persistence suites21/provider and both ordinary Aspire demos3/provider; final browser/coverage acceptance remains open. The managed browser fixture now has an explicit creation-time live-clock correction, independently reviewed and locally verified by104 Harness cases, without changing native lifetimes or frozen boundary-test defaults. Historical WebKit timeout causation is unproved. PR122 remains draft; main and all historical/manual/public-release gates remain unchanged. See [verification](../specs/020-application-lifecycle/hosted-verification.md).

**Integrated lifecycle verification — 5 November 2026:** PR122 remains draft. Run517 is rejected (113 successful/eight failed/one skipped jobs). Corrections cover exact upgrade-witness additions, a focused disabled-admission mutation witness, and native demo MFA test-input preparation; finite diagnostics investigate both WebKit second-sign-in completion timeouts. Both full persistence suites pass locally (21/provider; SQL serial verification retains an earlier startup failure), and focused admission passes/provider. Required corrected hosted checks, mutation receipts, coverage and reviewed squash remain open. See [verification](../specs/020-application-lifecycle/hosted-verification.md). Main and every historical/manual/public-release gate remain unchanged.

**Lifecycle implementation checkpoint — 5 November 2026:** Managed application disable/re-enable is implemented on `126-application-lifecycle` for draft PR122. T001–T013 have focused local evidence:44 lifecycle cases per real provider,6 schema cases per provider,44 core contracts,44 contract-tooling controls,42 editor cases,74 selection controls, build/quality/source-secret checks. The final inventory preserves all prior cases. [Verification](../specs/020-application-lifecycle/verification.md) records exact scope and limits. **Next:** T014–T017 integrated hosted browser/native Aspire, complete affected suites/coverage, both-provider behavioral mutants and exact-head reviewed squash. Main remains `b27669f04ad5992ae829c1250bd13f90e8c72446`; PR122 remains draft until acceptance. Use the same ordinary Aspire `local-demo` command; no custom launcher. Grant revocation is separate. Refresh, Firefox and all historical/human/Windows/A-009/production/public-release gates remain unchanged.

**Lifecycle implementation authorized — 5 November 2026:** The user selected issuance disable/re-enable first, with bulk grant revocation separate. Feature020 T001 and its requirements checklists are complete; T002–T017 are in progress or pending evidence. This supersedes the unanswered-choice notice below. Runtime acceptance and all existing release gates remain open.

**Next lifecycle slice planned — 4 November 2026:** [Feature020](../specs/020-application-lifecycle/spec.md) proposes visible managed-application disable/re-enable with current permission/MFA, atomic version/audit, both-provider migrations and genuine issuer enforcement. Its [17 implementation tasks](../specs/020-application-lifecycle/tasks.md) remain unchecked. The scope question about including durable bulk grant revocation is pending; the recommendation is issuance disable/re-enable first. This packet changes no runtime behavior and does not close M04-A/M04-E. The delivered feature019 UI remains available through ordinary Aspire; actual Windows/manual accessibility and all historical/external gates remain open.

**Application creation/editing delivered — 4 November 2026:** [PR #120](https://github.com/mosesparadise/OpenIdentityAdmin/pull/120) is squash-merged as `74e186078c8b98aec3fff0e8e6fb7300dcf8eafa`. Main now provides create/details/edit and explicit one-time secret replacement through the ordinary Aspire `local-demo` UI. The same created registration completes fresh password/MFA, explicit consent and native code/S256 exchange. [Accepted evidence](../specs/019-application-editor/verification.md#accepted-internal-delivery--4-november-2026) records122 successful jobs,5,427 ordinary native passes plus55 UI/44 Node controls,116 artifact bindings,98 coverage inputs/15 unchanged floors and90 behavioral mutation kills. Feature019 T001–T022 is complete internally; this coherent delivery record completes T023. **Next:** run the local walkthrough from main and plan the next visible application lifecycle slice with its issuer/current-authority dependencies. Do not restart accepted issuer/browser implementation or dormant refresh work by default. Refresh remains disabled. Actual Windows Docker Desktop, qualified manual accessibility, Firefox and the precise A-009 certificate deferrals, all six historical findings, human/vendor/production/public-release gates remain open.

The dated notices below retain their historical checkpoint status and are superseded by this delivery.

**Lifecycle passes; demo response observation remains open — 4 November 2026:** T020/T021 remain complete; T019/T022 remain open. [Run508](../specs/019-application-editor/hosted-verification.md#twelfth-candidate--lifecycle-passes-and-demo-body-reads-remain-rejected) passes all four provider/engine lifecycle suites2/2, including the actual Chromium context-owner/BFF-completion path. Both native Aspire demos fail a Playwright inspector body read after successful creation UI/status checks. The [reviewed candidate](../specs/019-application-editor/browser-corrections.md#immediate-creation-response-observation) reads the same response before DOM waits, retaining every response/UI assertion and adding closed private diagnostics; no exact historical cause is inferred. Local build/style/quality, focused privacy regressions and source-secret checks pass. Next: corrected exact-head hosted acceptance and reconciliation. PR120 remains draft/unmerged; main `4c9fb24`, disabled refresh and all historical/human/Windows/A-009/vendor/production/public-release gates remain unchanged.

**Chromium launch prerequisite — 4 November 2026:** T020/T021 remain complete; T019/T022 remain open. [Run507](../specs/019-application-editor/hosted-verification.md#eleventh-candidate--chromium-launch-observation-remains-rejected) passes both native Aspire demos3/3, both managed-mutation lanes and both WebKit lifecycle suites2/2. Both Chromium pending-navigation cases fail before dispatch at the native command-line observer. The [reviewed two-file correction](../specs/019-application-editor/browser-corrections.md#chromium-launch-observation-prerequisite) supplies the command's explicit automation prerequisite only for pending Navigation/Chromium, retaining actual launch-policy/native lifecycle assertions and original deadlines. Local build/style/quality/calibration and scoped reviews pass; corrected exact-head hosted acceptance is next. PR120 remains draft/unmerged; main `4c9fb24`, disabled refresh and all historical/human/Windows/A-009/vendor/production/public-release gates remain unchanged.

**Context-owner and fixture corrections — 4 November 2026:** T020/T021 remain complete; T019/T022 remain open. [Run506](../specs/019-application-editor/hosted-verification.md#tenth-candidate--mutation-and-demo-failures-remain-rejected) finishes113 successful/eight failed/one skipped jobs. SQL WebKit lifecycle passes2/2 and both WebKit pending journeys complete; Chromium pending-navigation observations, PostgreSQL native minimization, both demos and both managed-mutation lanes remain rejected. [Current corrections](../specs/019-application-editor/browser-corrections.md#navigation-ownership-and-asynchronous-native-window-state) require explicit Chromium original-context epoch loss plus real BFF pipeline/response completion, share native-window action/observation deadlines, consider the unused current TOTP value and retain finite mutation diagnostics. Exact hosted causes are not inferred from local passes. The isolated SQL consent diagnostic passes baseline/exact mutant/restored controls but does not accept either hosted suite. Next: finish corrected-source verification and exact-head hosted reconciliation. PR120 remains draft/unmerged; main `4c9fb24`, disabled refresh and every historical/human/Windows/A-009/vendor/production/public-release gate remain unchanged.

**Native completion follow-up — 4 November 2026:** feature019 T020/T021 remain complete; T019/T022 remain open. [Run504](../specs/019-application-editor/hosted-verification.md#ninth-candidate--native-completion-and-presentation-remain-open) passes both ordinary demos3/3 and Chromium output/history/visibility, but rejects all four lifecycle cells. Parent metadata remains stale; actual failed steps govern. [The reviewed correction](../specs/019-application-editor/browser-corrections.md#native-terminal-correlation-and-non-window-boundary-topology) correlates Chromium's raw native terminal signal and uses headless contexts for pending logout/expiry while retaining headed native navigation/visibility. The same instrumented driver, original deadlines, exact request, single-send and no-late-output checks remain. Local build/style/quality,12 driver controls, synthetic ledger calibration and two native sanitizer cases pass. Next: corrected exact-head hosted acceptance and reconciliation. PR120 stays draft/unmerged; main remains `4c9fb24`. Refresh and all historical/human/Windows/A-009/vendor/production/public-release gates remain unchanged.

**Pending-request and demo follow-up — 4 November 2026:** feature019 T020/T021 remain complete; T019/T022 remain open. [Run503](../specs/019-application-editor/hosted-verification.md#eighth-candidate--native-history-observed-pending-completion-still-open) now passes Chromium output/history/native-visibility on both providers but rejects both pending-navigation request-completion joins and the PostgreSQL ordinary demo editor phase. Context-level exact-request terminal observation and bounded source-location diagnostics are under verification; no cause is inferred from missing evidence. PR120 remains draft/unmerged. Native transitions, deadlines, single-send/no-late-output and all historical/human/Windows/A-009/vendor/production/public-release gates remain unchanged.

**Synchronous lifecycle verification — 4 November 2026:** feature019 T020/T021 remain complete; T019/T022 remain open. [Run502](../specs/019-application-editor/hosted-verification.md#seventh-candidate--protocol-observation-remained-insufficient) rejects both Chromium history observations and both WebKit lifecycle command timeouts. Overview metadata is delayed; actual failed job steps/logs are retained without inferring final totals. The next source scopes synchronous trusted-event counters to the two lifecycle scenarios and adds finite, non-disruptive phase diagnostics. Original deadlines, native transitions, empty product storage, one-send and no-late-output assertions remain. PR120 stays draft/unmerged; refresh and all historical/human/Windows/A-009/vendor/production/public-release gates stay open.

**Native lifecycle follow-up — 4 November 2026:** feature019 T020/T021 are complete; T019/T022 remain open. [The sixth hosted run](../specs/019-application-editor/hosted-verification.md#sixth-candidate--native-lifecycle-observation) finishes116success/five failures/one skipped coverage job. Both native Aspire demos, all standard/protection cells and all 12 consent/recovery/authority cells pass. Only the four lifecycle cells and final acceptance fail. The bounded correction receives Chromium unload events without a destroyed-context lookup and joins pending browser/upstream completion without assuming immediate remote disconnect; original deadlines, native transitions, one-send and no-late-output assertions remain. PR120 stays draft/unmerged until corrected exact-head acceptance. Refresh and all historical/human/Windows/A-009/vendor/production/public-release gates remain unchanged.

**Browser fixture follow-up — 4 November 2026:** feature019 T020/T021 remain complete; T019/T022 remain open. Fifth hosted run`41846849133` at`1efd6a7` finishes108 successful/13 failed/one skipped jobs. Both native Aspire demos pass3/3 and all 12 new consent/recovery/authority lanes pass. [Targeted corrections](../specs/019-application-editor/browser-corrections.md#fifth-attempt-fixture-follow-up) preserve diagnostic ordering, exact foreign-media rejection and native visibility through engine-specific disposable driver copies. Unchanged diagnostic controls fail2/2 before and pass2/2 after;11 driver/desktop controls and complete build/style/quality checks pass. Next: corrected exact-head hosted acceptance and evidence reconciliation. PR120 remains draft/unmerged; main`4c9fb24` and all human/external/release gates remain unchanged.

**Browser acceptance implementation — 4 November 2026:** draft [PR #120](https://github.com/mosesparadise/OpenIdentityAdmin/pull/120) continues feature019 T020–T022. T020/T021 remain complete; T019/T022 remain open pending current hosted execution. [New scenario source](../specs/019-application-editor/browser-acceptance-implementation.md) joins the actual UI-created/edited registration to fresh browser password/MFA/consent and server-side token verification, adds permission/expiry/recovery and native history/visibility/late-response cases, and extends both native Aspire demos. Actual discovery preserves all 2,375 prior records and adds ten; all nine browser stories exhaust 71 cases/provider. Ten focused native regressions pass on each database and 77 selection/quality controls pass. [Three hosted attempts](../specs/019-application-editor/hosted-verification.md) retain their failures; the latest has 100 successful jobs, four failed protection lanes, failed acceptance and skipped aggregate coverage. The next candidate corrects the foreign-origin test document without changing product CSP and requires 98 coverage inputs/15 unchanged floors. Main remains `4c9fb24`; PR120 is draft/unmerged. The feature UI can be launched with the ordinary Aspire [local-demo profile](../specs/019-application-editor/quickstart.md). Firefox, blocked local downloads, refresh and all historical/human/Windows/A-009/vendor/production/public-release boundaries remain unchanged.


**Contract and verification checkpoint — 4 November 2026:** branch `123-application-editor` completes scoped [feature 019 T020/T021](../specs/019-application-editor/delivery-checks.md). The complete core-contract gate passes **44 native and 44 exact Node cases**, deterministic generation/TypeScript, five-document compatibility and a clean 76-entry npm audit. [Mutation evidence](../specs/019-application-editor/mutation-controls-evidence.json) records **26 behavioral kills and 52 baseline/restored passes** across both databases. The expired BootstrapTests exception is removed without renewal through cohesive helpers/classes; both providers pass **45 bootstrap cases**, with all 2,375 native cases retained and 46 explicit renames. Existing 55 UI identities, 80 coverage inputs and 15 module floors remain preserved. T022 still requires exact-head full hosted verification, aggregate coverage and retained Chromium/WebKit/native-demo acceptance; T007/T014/T019 remain open. **Next: review the delivery candidate and complete those checks before any squash.** The create/edit/replacement UI is available through the ordinary Aspire [local-demo quickstart](../specs/019-application-editor/quickstart.md). Main remains 4c9fb24; no merge or release acceptance is claimed. Blocked browser downloads are not retried, Firefox remains excluded and refresh stays disabled. All six historical findings and human/Windows/A-009/vendor/production/public-release gates remain open.

**Editor and credential recovery checkpoint — 4 November 2026:** branch `123-application-editor` completes [feature019 T017/T018](../specs/019-application-editor/editor-recovery.md): separate edit and explicit secret-replacement forms, immutable client ID, original-version/deadline binding, manual stale reload, operation-specific uncertainty and bounded one-time output. Genuine issuer journeys prove changed callbacks/new secrets work while old callback/cache/code/secret fail independently. Clean selections pass **107 cases on each provider and 55 UI cases**, with 67 ordinary and 16 browser-story selection controls; all 2,369 prior native metadata records/order and 26 prior editor identities remain exact. [Evidence](../specs/019-application-editor/editor-recovery-evidence.json) records earlier rejected expectations separately and binds a later diagnostic-only assertion correction to three focused passes/provider on the final DLL. Run the ordinary Aspire **local-demo** profile using the [updated quickstart](../specs/019-application-editor/quickstart.md). T019 retained browser journey source is compiled and shared with both native demos, but required Chromium/WebKit executables are absent: T007/T014/T019 acceptance stays open, blocked downloads are not retried and Firefox remains excluded. **Next: T020/T021 contract/inventory/mutation alignment**, reusing implemented endpoints and contracts. Main remains unchanged; no full CI, PR or merge is claimed. The expired BootstrapTests CQ008 exception and unchanged generator advisory GHSA-g3hv-75wg-m249 still block full delivery. All six historical findings and human/Windows/A-009/vendor/production/public-release gates remain open; refresh stays disabled.

**Edit/replacement HTTP checkpoint — 4 November 2026:** branch `123-application-editor` completes [feature019 T016’s actual API/BFF endpoints](../specs/019-application-editor/update-http.md): version-bound PUT changes presentation/callbacks only; explicit secret replacement independently requires current credential permission and fresh MFA, with one-time output. Both use genuine native authentication, BFF CSRF, the existing atomic writer and original deadlines. **59 Applications cases pass on each provider**, plus 1,830 Host, 44 native contract, 40 Node compatibility tests and 67 selection controls. Generated browser contracts include both actions; the existing UI assets remain valid. [Exact evidence](../specs/019-application-editor/update-http-evidence.json) preserves all prior identities and separately records failed attempts. **T017 edit/conflict/replacement forms are next.** `main` and the current create/details UI are unchanged by this endpoint step. Full verification/merge remain blocked by the unchanged expired BootstrapTests CQ008 exception and newly observed GHSA-g3hv-75wg-m249 in the unchanged generator dependency chain; no waiver or unsafe downgrade was applied. T007/T014/T019 browser/native-demo acceptance and all historical/human/Windows/A-009/vendor/production/public-release gates remain open; Firefox stays excluded, blocked downloads are not retried, and refresh stays disabled. No full CI, PR or merge is claimed.

**Edit/replacement atomicity checkpoint — 4 November 2026:** branch `123-application-editor` completes [feature019 T015’s component/provider tests](../specs/019-application-editor/update-atomicity.md). Independent API roots demonstrably contend in each real database; distinct edits/replacements produce one aggregate winner, exact persisted state and one attributed audit. Actual native-save and audit-permission failures roll back complete native/hash/policy/audit snapshots, with original-version recovery. **44 Applications cases pass on each provider**, plus 67 selection controls; all 2,323 prior metadata records/order remain unchanged with 16 additions. [Exact evidence and limits](../specs/019-application-editor/update-atomicity-evidence.json) separate scoped passes from the **failed global quality gate**: an unchanged BootstrapTests CQ008 exception expired 2 November and is not renewed. Production/UI code is unchanged; the prior create/details UI remains available on this branch. **Next: T016 actual If-Match PUT and explicit secret-replacement API/BFF endpoints**, then T017 forms. Feature009 engineering T015 owns the expired partial-class exception, which must be resolved before T022/full verification/merge. Browser/native-demo acceptance, all historical/human/Windows/Firefox/A-009/vendor/production/public-release gates remain open; refresh stays disabled. No full CI, PR or merge is claimed.

**Visible create/details UI checkpoint — 1 November 2026:** branch `123-application-editor` now implements [feature019 T014’s UI](../specs/019-application-editor/create-details-ui.md): explicit registration form, current generated CSRF/POST transport, sanitized details and one-time secret display with original deadlines, synchronous lifecycle clearing, no automatic retry and honest ambiguous-result guidance. The [quickstart](../specs/019-application-editor/quickstart.md) uses the ordinary native Aspire **local-demo** profile; no custom script or separate frontend server is required. Merged `main` remains at the read-only list. [Exact evidence](../specs/019-application-editor/create-details-ui-evidence.json) distinguishes local Node/HTTPS/Host verification from unperformed browser/native-demo acceptance. **T014 stays unchecked** alongside T007’s retained-browser requirement; the documented CDN403 is not retried. Editing/replacement are not yet in the UI. **Next bounded implementation: T015 edit/replacement concurrency and rollback tests**, then T016 endpoints and T017 forms. No feature-wide CI, PR or merge is claimed. Refresh and all six historical findings, human/Windows/Firefox/A-009/vendor/production/public-release gates remain unchanged.

**Created-client journeys checkpoint — 1 November 2026:** branch `123-application-editor` locally completes [feature019 T013](../specs/019-application-editor/created-client-journeys.md). Genuine managed HTTPS tests now prove terminal consent cancellation, original cached-request replay after successful issuance, and both directions of request/client and authenticated-code substitution between two API-created clients. Each rightful client still completes its cryptographically verified exchange. Exact token/authorization, policy, human/audit and administrator authority observations detect unintended writes; prior broad assertions remain defaults. **104 ManagedApplications and 35 Applications cases pass on each provider**, plus 67 selection controls. All 2,315 prior administrator metadata records/order remain exact with six additions. Independent source and [raw-evidence reviews](../specs/019-application-editor/created-client-journeys-evidence.json) pass, with the corrected initial error-name expectation retained separately. Production code is unchanged; T012’s existing success/denial/drift/failure-replay evidence is reused. **Next: T014 visible create/details/one-time-secret UI**, using the already implemented BFF contracts and managed issuer. No new screen, browser acceptance, full CI or merge is claimed here. T007 retained-browser execution and all historical/human/Windows/Firefox/A-009/vendor/production/public-release gates remain open; refresh stays disabled.

**Managed-client code/token checkpoint — 1 November 2026:** branch `123-application-editor` locally completes [feature019 T012](../specs/019-application-editor/native-issuance.md). A genuinely created managed client now completes fresh password/MFA and consent, receives a native authorization code, and exchanges it with Basic authentication and S256 for identity-only access/ID tokens. Actual Admin API use is denied. Earlier durable native consumption survives later issuance rollback; current source/policy, replay, exact native claims, audit atomicity and post-cleanup publication are verified. Final scoped selections pass **310 cases per provider and 1,820 Host cases**, plus 67 selection controls. All 2,213 prior administrator metadata records/order are preserved with 102 additions; independent source and raw-evidence reviews pass. [Source and receipt hashes](../specs/019-application-editor/native-issuance-evidence.json) distinguish final results from retained failures. **Next: close three remaining T013 journey gaps**—consent-cancellation continuation, successful cached-request replay, and substitution between two genuinely created clients—reusing the already proven success/denial/drift/failure-replay journeys, then implement T014 create/details UI. No new UI screen, full feature acceptance, full CI or merge is claimed. T007 retained-browser execution and all historical/human/Windows/Firefox/A-009/vendor/production/public-release gates remain open; refresh stays disabled.

**Managed-client fresh authentication checkpoint — 30 October 2026:** branch `123-application-editor` locally completes [feature019 T011](../specs/019-application-editor/human-authentication.md). Restored native requests now reach real issuer password/MFA and explicit consent forms, with separate browser/purpose binding, shared native replay/budget controls, atomic audit and publication after actual cleanup. Native older-password-hash upgrades retain exact account authority. Final scoped selections pass259 cases per provider and1,773 Host cases, plus67 selection controls; all2,175 prior metadata records/order are preserved with38 additions. Independent source/test/evidence reviews pass; [source and receipt hashes](../specs/019-application-editor/human-authentication-evidence.json) preserve earlier failures, SQL storage recovery and the import-only build provenance limitation. **Next: T012 native request/code consumption and code/token issuance**, followed by T013 whole-created-client journeys and T014 create/details UI. T011 ends in durable approval/cancellation and issues no administrator session/BFF grant or native code/token. T007 retained Chromium/WebKit execution remains pending after the documented CDN403. No complete managed sign-in, create/edit screen, full feature acceptance, full CI or merge is claimed. Preserve the delivered Aspire UI/Applications list, disabled refresh and every historical/human/Windows/Firefox/A-009/vendor/production/public-release gate.

**Managed-client native cache checkpoint — 30 October 2026:** branch `123-application-editor` locally completes [feature019 T010](../specs/019-application-editor/managed-cache.md). Real native anonymous caching and self-redirection use a separate managed browser proof, current locked policy, finite capacity and verified commit/disposal publication. Restored-request decision checks deliberately end in local 503 until managed human authentication is implemented. Final selections pass 31 ManagedApplications + 110 ProtocolAdmission + 35 Applications per provider, 1,761 Host and 67 selection controls; all 2,125 previous metadata records/order are preserved with 50 additions. Independent source/test/evidence reviews pass; [receipt hashes](../specs/019-application-editor/managed-cache-evidence.json) distinguish final results from corrected failures. **Next: T011 fresh managed-purpose password/MFA and explicit consent**, then native code/token and the visible create/details UI. T007 retained-browser execution remains pending after the documented CDN 403. No complete managed sign-in, create/edit screen, full feature acceptance, full CI or merge is claimed. Preserve the existing native Aspire UI/Applications list, disabled refresh and every historical/human/Windows/Firefox/A-009/vendor/production/public-release gate.

**Application create/details HTTP checkpoint — 30 October 2026:** branch `123-application-editor` locally completes [feature019 T008/T009](../specs/019-application-editor/http-endpoints.md). Actual API/BFF POST creation and sanitized GET details use real native bearer authentication, current per-action permission, atomic native/policy/audit writes, native CSRF and original bounded publication. One-time generated secrets are omitted from later reads; unmanaged/system details remain read-only. Both complete Applications selections pass35/provider, plus1,735 Host,44 native contract,38 Node contract and67 selection controls. All2,107 prior administrator metadata records remain exact, with18 additions. Independent source/test/evidence review and [receipt hashes](../specs/019-application-editor/http-endpoints-evidence.json) distinguish final passes from the corrected initial fixture failure. **Next: T010 managed-client native profile/admission/cache/decision flow**, followed by the remaining issuer and visible create/details UI work. T007 retained-browser execution remains pending after the documented Playwright download403; no full feature acceptance, create/edit screen, full CI or merge is claimed. Preserve the delivered UI/list, disabled refresh and all historical/human/Windows/Firefox/A-009/vendor/production/public-release gates.

**Application editor JSON transport checkpoint — 30 October 2026:** branch `123-application-editor` implements [feature019 T007 protection and transport](../specs/019-application-editor/json-transport.md): genuine native antiforgery acquisition bound to the current browser generation, exact fixed create/edit/replacement forwarding, bounded input/output, one-send cancellation and fresh authority validation before publication. Production maps the token GET; write routes await their actual API dependencies. T001–T006 remain complete. **T007 stays unchecked for retained Chromium/WebKit execution:** Playwright's Chromium download receives `403 Domain forbidden` from `cdn.playwright.dev`; WebKit installation was not reached. No browser pass, complete create/edit screen, full CI or merge is claimed. **Next implementation: T008/T009 integrated create/details API and BFF projections**, while preserving the pending browser requirement. [Local evidence and limits](../specs/019-application-editor/json-transport-evidence.json) distinguish provider/Host/contract passes from blocked browser execution and earlier failed fixtures. Preserve the delivered Applications list and every historical/human/Windows/Firefox/A-009/vendor/production/public-release gate; refresh remains disabled.

**Application editor owned-write checkpoint — 30 October 2026:** branch `123-application-editor` now completes [feature019 T001–T006](../specs/019-application-editor/tasks.md) locally. T006 adds current action-specific authority and atomic native-manager/policy/audit writes for create/edit/secret replacement, exact aggregate concurrency, fresh persisted checks and publication only after actual cleanup. Existing ApiRead remains rollback-only. [T006 evidence](../specs/019-application-editor/verification.md#t006-owned-application-writes--30-october-2026) records24 passing Applications cases per provider,1,697 Host cases,67 selection controls, independent source/test reviews and all2,065 prior administrator metadata records preserved plus34 additions. Initial environment and SQL fixture failures remain recorded separately. **Next: T007 JSON antiforgery and fixed bounded mutation transport**, then the API endpoints and actual issuer/UI integration. T007–T023 remain open; this internal component checkpoint does not deliver a create/edit screen or claim full feature acceptance, full CI or a merge. Preserve the delivered Applications list and every historical/human/Windows/Firefox/A-009/vendor/production/public-release gate; refresh remains disabled.

**Protected Applications delivered — 29 October 2026:** [PR #118](https://github.com/mosesparadise/OpenIdentityAdmin/pull/118) is squash-merged as `27ccdf033db5aa7bf13eab26fafd0eda5ffe7a9d`. [Feature 018](../specs/018-application-list/quickstart.md) adds real registration search/paging through React → BFF → independently authorized Admin API, launched by the existing native Aspire `local-demo` profile. [Accepted evidence](../specs/018-application-list/verification.md#accepted-internal-delivery--29-october-2026) binds 100 successful job obligations, 4,869 ordinary passes plus 20 frontend cases, 94 accepted upload/API artifact hashes, 78 coverage inputs/15 unchanged floors and 68 mutation controls. Acceptance explicitly combines 97 retained successes with one bounded SQL startup rerun and dependent gates; the earlier exit 255 cause remains unproven. Raw artifact reinspection was unavailable. **Next user-visible slice: application creation/editing**, including current permissions, concurrency, atomic audit and both-provider/browser tests. Refresh remains disabled; all historical/human/Windows/A-009/vendor/production/public-release gates remain open.

**Visible workspace delivered — 29 October 2026:** [PR #116](https://github.com/mosesparadise/OpenIdentityAdmin/pull/116) is squash-merged as `3547bdf56d8ae1de614dd54e5a2f8d2939f91ddf`. The [native Aspire quickstart](../specs/017-administrator-ui/quickstart.md) opens a real React UI at https://bff.dev.localhost:17444/ with Overview, session details, appearance and genuine fresh sign-in/logout. [Accepted evidence](../specs/017-administrator-ui/verification.md) binds all 96 checks, 90 artifact hashes, 4,745 ordinary passes plus 11 frontend cases, both provider demos, all retained-engine workspace cases, 76 coverage inputs/15 floors and 64 mutation controls. **Next:** M02-D/M04 protected application list, then creation/editing, as user-visible slices. Preserve the delivered UI; do not return to dormant refresh prerequisites as the next item. Refresh remains disabled; all historical/human/Windows/A-009/production/public-release gates remain open.

**Cleanup assertion delivered (28 October 2026):** [PR #114](https://github.com/mosesparadise/OpenIdentityAdmin/pull/114) is squash-merged as `2c06a481fd510c48585e444d2ff07d3ecdd3eebc`. [Accepted evidence](../specs/016-administrator-refresh/cleanup-assertion.md#accepted-internal-delivery--28-october-2026) verifies 95 successful jobs, 89 artifact hashes, 79 raw reports/4,703 passes, 76 coverage inputs / 15 unchanged floors and 64 mutation controls. All prior execution identities are preserved; six persistence cases are added, 15/provider. Native cleanup proof consumption, exact disabled-profile eligibility and one-use owned receipts are delivered as dormant mechanisms. **Next:** original-deadline and single-send ownership through native client revocation scopes and trusted HTTPS, advancing T003/T004 without activating refresh. T003–T022, T005 capacity, T007 profile dependencies and all historical/human/Windows/A-009/production/public-release gates remain open. Reverify remote main and preserve prior work; later dated notices below retain their historical state.

**Native cleanup increment delivered (28 October 2026):** [PR #112](https://github.com/mosesparadise/OpenIdentityAdmin/pull/112) is squash-merged as `5e8719040a9beaddb6e15c1e9197b5a79ec44048`. [Accepted evidence](../specs/016-administrator-refresh/native-cleanup.md#accepted-internal-delivery--28-october-2026) binds95 successful jobs,89 independently verified artifacts,79 raw reports/4,697 passes,76 coverage inputs/15 unchanged floors and64 mutation controls. The22 new native cleanup cases and four permanent demo-navigation controls preserve all prior identities; both real provider demos pass. The original second-sign-in failure retains its unknown cause, separately from the reproduced and corrected navigation-budget defect. T003–T022 remain open. **Next bounded item:** integrated B3 cleanup admission/durable proof and receipt ownership, pre-exchange credential/cleanup capacity, disabled-profile cleanup and retention, then original native-client deadline proof. Product refresh remains disabled. Reverify remote main before continuing; preserve prior work and all historical/human/Windows/A-009/production/public-release gates.

**M02-C native primitives delivered (28 October 2026):** [PR #110](https://github.com/mosesparadise/OpenIdentityAdmin/pull/110) is squash-merged as `5cccabe559f24822d2827f86a7b3ae221a1e723e`. [Accepted evidence](../specs/016-administrator-refresh/native-integration.md#accepted-internal-delivery--28-october-2026) records all95 checks,89 independently verified artifacts,79 native reports/4,671 passes with zero required skips,76 coverage inputs/15 unchanged floors and64 mutation controls. The32 new cases preserve all1,951 prior administrator identities. T003 remains open for genuine native cryptographic/client transport and authenticated cleanup after initial-response loss; no product refresh is activated. Next: prove the fixed-client login-intent cleanup binding through native-authenticated requests, including exact family targeting, late issuance denial and confirmation. Existing historical/human/Windows/A-009/production/public-release gates remain open.

**M02-C planning continuation (28 October 2026):** [Feature 016](../specs/016-administrator-refresh/spec.md) prepares the reviewed administrator refresh packet from remote main `44d86237cafa0c407561e084eb35db64938434e6`. It preserves fresh explicit password/MFA sign-in, immutable session deadlines, server-only credentials, durable two-node ownership, no automatic refresh retry and authorization-wide replay/logout revocation. The [tasks](../specs/016-administrator-refresh/tasks.md) make native OpenIddict7.7.2 characterization T003 the next implementation item; no refresh runtime is delivered. Independent architecture/security/API and test/Aspire planning reviews pass; local documentation checks pass. Normal delivery still requires exact-head hosted documentation checks and squash, recorded by the PR. Existing B3/Aspire work, A-009 precise deferrals, actual Windows T014 and all historical/human/public-release gates remain unchanged.

**Native Aspire and dependency upgrade delivered (28 October 2026):** [PR #107](https://github.com/mosesparadise/OpenIdentityAdmin/pull/107) is squash-merged as `b9fdfc7bf3e18c20efe655cdcfe48bd405c9edd3`. [Exact delivery evidence](../specs/015-aspire-local-entry/delivery.md) records 93 successful jobs, 4,639 native passes with zero skips, 74 coverage inputs/15 unchanged floors and 64 mutation controls. Use the AppHost `local-demo` profile and dashboard initialization; no custom PowerShell is required. SDK selection tracks stable .NET 10.x. Latest compatible packages retain OpenApi/TypeScript constraints and the user-confirmed Playwright 1.63.0 exception for upstream WebKit #43416. Actual Windows walkthrough, all historical/human/production/public-release gates and 14 viewer findings remain open.

**Next bounded item:** complete T003 native characterization and its remaining authenticated cleanup/transport prerequisites. Reverify remote main before continuing; preserve the delivered B3 and native Aspire work. [Current quickstart](../specs/014-local-b3-demo/quickstart.md).

**Local demo implementation delivered (26 October 2026):** [PR #105](https://github.com/mosesparadise/OpenIdentityAdmin/pull/105) is squash-merged as `6e711d5dea45d66742213fd3e9d35e43912b459c`. The [Windows Docker Desktop quickstart](../specs/014-local-b3-demo/quickstart.md) now uses native Aspire and disposable Linux containers, with no WSL terminal; the original PowerShell entry is superseded by feature 015 above. [Exact evidence](../specs/014-local-b3-demo/verification.md#accepted-implementation--26-october-2026) records all 93 CI jobs, 77 finite report summaries/4,606 passes, both-provider genuine runtime flows and disposal, 74 coverage inputs/15 unchanged floors and 64 mutation controls. Review used CI verifiers, finite logs and artifact API digests; independent raw artifact reparse was unavailable. **Actual Windows Docker Desktop walkthrough (SC-001/T014) remains open.** Continue reviewed M02-C refresh specification/planning without repeating accepted B3 or demo implementation. All historical, human, production and public-release gates remain open.

## Current delivery — 26 October 2026

The selected **T012, T016 and T023**, including T003/T004 prerequisites, are internally accepted under A-009. [PR #102](https://github.com/mosesparadise/OpenIdentityAdmin/pull/102) delivers audit provenance (`d18f63f`); [PR #103](https://github.com/mosesparadise/OpenIdentityAdmin/pull/103) delivers the browser matrix and integrated acceptance, squash `724dfcbe45862aa1dfc3623f2a21deb5e06eab8b`. [Exact evidence](../specs/013-administrator-browser-session/browser-login-protection.md#accepted-internal-delivery--26-october-2026) binds all 91 checks, 75 raw reports/4,573 passes with zero skips, 72 coverage inputs/15 unchanged floors, 64 mutation controls and independent reviews. Source, tested merge and squash share tree `f6bacb302978c1a26af07b8d0db5dc370e818691`. T024 is completed by the normal squash of these coherent delivery records; no runtime source changes in that follow-up.

**Next bounded item:** prepare the reviewed M02-C specification/plan for server-held refresh, two-node serialization, rotation/replay, current eligibility and logout revocation. No M02-C packet or refresh runtime is delivered yet. Reverify remote main and read the [current verification map](../specs/013-administrator-browser-session/verification.md) before continuing; do not repeat accepted B3 implementation or revive expired diagnostics.

The accepted secrecy scope uses two same-host HTTPS origins with different ports and supplementary matched final server application headers; WebKit does not expose the native transient cookie through its observed header view. Dedicated distinct-site origin/logout controls pass, while earlier distinct-site secrecy acquisition remains unresolved/unassessed. All four rejected runs are retained. Firefox and the two exact WebKit certificate deferrals, PR #69/issue #70, all six historical findings, 48 human rows, 345 not-assessed controls, production operations and activation/public-release gates remain open. M02-D API authority and M02-E React remain separate.

## Historical checkpoints

The dated notices below retain their original state and are superseded by the current delivery above and its linked evidence.

**Audit prerequisite delivered (26 October 2026):** [PR #102 evidence](../specs/013-administrator-browser-session/audit-correlation.md#accepted-internal-delivery--26-october-2026) records squash `d18f63f64e38fba3c35ad7af24e379d02081f659`, 79 successful checks, 4,493 passing raw executions, both-provider historical preservation, 60 coverage inputs/15 unchanged floors and 64 mutation controls. Acceptance explicitly combines retained successful jobs with one bounded SQL/aggregate rerun. The earlier linkage-absent/pending checkpoint wording below is superseded. Continue the implemented T012/T016 browser matrix and T023 exact-source acceptance; no selected task or external gate is closed.

**Browser matrix candidate (26 October 2026):** [T012/T016 browser implementation](../specs/013-administrator-browser-session/browser-login-protection.md) adds genuine negative login, status/origin/storage/diagnostic and accessible error journeys. Native discovery preserves 1,911 cases and adds 40; required browser and AppHost group collectors are expanded with unchanged execution deadlines and floors. Hosted acceptance and T023 reconciliation remain pending; no selected task or external gate is closed.


**Current B3 batch (26 October 2026):** user-selected T012/T016/T023 includes remaining prerequisites. [Cross-store audit provenance](../specs/013-administrator-browser-session/audit-correlation.md) is under implementation and verification; actual browser negative/security/accessibility coverage follows. No task or external gate closes from this candidate.

**T020–T022 internal delivery (26 October 2026):** [T020 browser acceptance](../specs/013-administrator-browser-session/logout-browser-matrix.md#accepted-internal-delivery--26-october-2026) is delivered by PR #99 squash `34aa033123cfd0a41e8d7a89b64913a0fb091151`; [T021 security controls](../specs/013-administrator-browser-session/security-mutations.md#accepted-internal-delivery--26-october-2026) by PR #100 squash `e228461750842987e6a9aa2be1122f9743ac94c0`. Final T021 evidence passes all 79 jobs, 4,458 raw executions, 60 coverage inputs/15 unchanged floors and 64 baseline/kill/restored controls, including all 52 retained-engine logout browser cases and the reviewed presentation set. [T022 operations handoff](operations/administrator-browser-sessions.md) and [current verification map](../specs/013-administrator-browser-session/verification.md) are delivered through [PR #101](https://github.com/mosesparadise/OpenIdentityAdmin/pull/101), including exact evidence and remaining operational gaps. These three tasks are complete for internal development within A-009.

**Next:** finish T012/T016 actual browser negative/security/storage/stale-tab coverage and reconcile remaining T003/T004 integration/inventory obligations before T023/T024 coherent B3 acceptance. Production cleanup scheduling, cross-store audit linkage, restore/fleet procedures, A-009 restoration, all six historical findings, 48 human rows, 345 not-assessed controls and production/public-release gates stay open. Reverify remote main; do not repeat delivered T020/T021 implementation. The dated checkpoint entries below retain their original state and are superseded by this current disposition.

**T022 handoff candidate (26 October 2026):** the [browser operations handoff](operations/administrator-browser-sessions.md) and [current verification map](../specs/013-administrator-browser-session/verification.md) now document additive provider histories, key ownership, failure truth, bounded cleanup, restore, privilege and audit obligations. Independent operations review and local prose controls pass; documentation acceptance remains pending. T020 corrected browser evidence and T021 mutation execution are tracked separately. Production scheduling, cross-store audit linkage, restore/fleet automation and all human/release gates remain open.

**T021 candidate (26 October 2026):** [Dedicated B3 mutation controls](../specs/013-administrator-browser-session/security-mutations.md) add eight targeted oracles per provider and two required jobs while preserving all 48 existing controls. Native discovery preserves 1,877 prior cases and adds 16. Hosted same-source baseline/mutant/restored evidence remains pending; T021 is unchecked. T020 PR #99 is undergoing corrected-source acceptance, and the T022 operations draft is source-reviewed. No activation or historical gate closes.

**T020–T022 selected (26 October 2026):** the user explicitly selected these three roadmap tasks with required dependencies and tests. The [remaining T020 browser matrix](../specs/013-administrator-browser-session/logout-browser-matrix.md) is under implementation and verification, including distinct-site denial and accessible canonical presentation. T020 is not yet accepted; T021 dedicated mutations and T022 operations handoff follow. Preserve accepted PR #97 evidence, A-009 deferrals and all historical/human/production/public-release gates.

**T020 initial HTTPS journeys and A-010 delivered (26 October 2026):** [Accepted evidence](../specs/013-administrator-browser-session/https-browser-logout.md#accepted-internal-delivery--26-october-2026) records PR #97 squash `b3ad00a6d61e19ccbcbfecc3326d3f6083aaa002`, all 77 exact-head jobs, 4,402 passing raw executions, all twelve PostgreSQL/SQL Server × Chromium/WebKit journeys, 60 directly inspected coverage inputs/15 unchanged floors and 48 mutation controls, with independent architecture/security/test/evidence review. The scoped native form policy correction is delivered. Both rejected runs remain recorded. **Next: extend T020 negative logout/return browser flows**, then distinct-host/cross-site and theme/accessibility evidence. T020 stays unchecked; T012/T016, T003/T004 remaining integration, T021–T024 full B3, A-009 restoration and all historical/human/production/public-release gates remain open. Reverify remote main before continuing; do not repeat the delivered harness or correction.

**Historical approved correction candidate (26 October 2026; superseded by delivery above):** the user approved the [scoped B3 native form policy correction](amendments/A-010-b3-native-form-policy.md). PR #97 now implements that correction and permanent header/origin regressions; corrected-source hosted verification and independent review remain pending. The rejected twelve-browser-case run is retained. T020 remains unchecked, PR97 remains draft/unmerged until exact-head acceptance, and all historical/human/production/public-release gates stay open.

**Historical rejected checkpoint (26 October 2026; superseded by the approved correction above):** [PR #97](https://github.com/mosesparadise/OpenIdentityAdmin/pull/97) adds real HTTPS browser logout journeys, but its [first hosted run](../specs/013-administrator-browser-session/browser-form-policy-evidence.md) fails all twelve new executions while preserving 4,377 prior passes. T020 is incomplete. [A-010](amendments/A-010-b3-native-form-policy.md) proposes the narrowly scoped form policy correction; approval is pending, no product correction is implemented, and PR97 remains draft/unmerged. Historical/human/production/release gates remain open.

**Historical T020 initial HTTPS/browser candidate (26 October 2026; superseded by delivery above):** [Real browser logout](../specs/013-administrator-browser-session/https-browser-logout.md) adds test-only retained Kestrel listeners, genuine password/MFA/native callback and local/confirmed/abandoned issuer logout journeys. Native discovery preserves all 1,851 prior identities and adds six; four new Chromium/WebKit provider cells require 60 coverage inputs. Actual hosted acceptance remains pending. T020 stays open for the remaining adverse-flow/theme/accessibility matrix and distinct-host cookie evidence. Production, A-009 restoration and all historical/human/public-release gates remain open.

**T019 delivered:** [BFF logout acceptance](../specs/013-administrator-browser-session/logout-continuation.md#accepted-internal-delivery) records PR #95 squash `eba29159c32f0b09e28bb6d0e4d65e7dcb980c4e`, all 73 exact-head jobs, independent architecture/security/test/raw-evidence reviews, 4,377 passing raw TRX executions, 305 BrowserSessions cases/provider (51 Lifecycle), 1,601 unit cases, 48 mutation kills and all 56 coverage inputs/15 unchanged floors. T019 is complete internally. **Next: T020 actual HTTPS/browser logout verification**, beginning with the reviewed dual-host harness and genuine password/MFA/callback/local/issuer logout journeys. T003/T004 remaining integration, T012/T016/T020 browser acceptance, T021–T024 full B3, production and all historical/human/release gates remain open. A-009 defers only its named browser issues; it does not waive new Chromium/WebKit work.

**Historical T019 candidate (25 October 2026; superseded by delivery above):** [BFF logout continuation](../specs/013-administrator-browser-session/logout-continuation.md) adds explicit issuer-assisted navigation only after known local commit/disposal, separate bounded remote preparation and one-use unverified return. Source reviews and 25 focused Host controls pass; native discovery preserves all 1,799 prior cases and adds 52. Required both-provider hosted acceptance remains pending; T019 stays unchecked. T017/T018 remain delivered. Production, actual browser/TLS and all historical/human/release gates remain open.

**T018 delivered (25 October 2026):** [Issuer logout acceptance](../specs/013-administrator-browser-session/issuer-logout.md#accepted-internal-delivery--25-october-2026) records PR #93 squash `12c2d2e6e866a407b46c8c1af7525aeb95a123e1`, all 73 exact-head jobs, independent architecture/security/test/raw-evidence reviews, 4,300 passing raw TRX executions, 279 BrowserSessions cases/provider (25 Lifecycle), 1,576 unit cases, 48 mutation kills and all 56 coverage inputs/15 unchanged floors. T018 is complete internally. **Next: T019 BFF logout continuation/return**, preserving local success under remote failure and treating return as unverified issuer status. Both rejected runs remain recorded. Actual browser/TLS, full B3, production and all historical/human/release gates remain open.

**Historical T018 candidate (25 October 2026; superseded by delivery above):** [Protected issuer end-session](../specs/013-administrator-browser-session/issuer-logout.md) adds exact-source native confirmation, audited revocation and guarded native response publication, reusing delivered validation/registration prerequisites. Local builds, 24 Host controls and complete 1,799-case discovery pass; all 1,761 prior identities remain intact. Required both-provider hosted evidence is pending; T018 stays unchecked. Next after acceptance: T019 BFF continuation/return. Production, browser/TLS and all historical/human/release gates remain open.

**T015 delivered (25 October 2026):** [Lifecycle acceptance](../specs/013-administrator-browser-session/lifecycle-verification.md#accepted-internal-delivery--25-october-2026) records PR #91 squash `ae5c1187b44bb6df137479154ae004c5e043284d`, all 73 exact-head checks, independent source/raw reviews, 260 BrowserSessions cases/provider, 1,552 unit cases, 48 mutation kills and all 56 directly inspected coverage inputs/15 unchanged floors. T015 and prior T017 are complete internally. SDK selection now requires exact 10.0.401; the rejected floating-SDK setup run remains recorded. Next: T018 protected issuer end-session/source confirmation, reusing accepted native validation and registration upgrades, then T019. Actual browser/TLS, full B3, production and all historical/human/release gates remain open.

**Historical T015 candidate (25 October 2026; superseded by delivery above):** [Lifecycle verification](../specs/013-administrator-browser-session/lifecycle-verification.md) adds genuine separate-process/key-loss logout, selective restored-row resurrection with explicit invalidation, actual callback-orphan cleanup and protected-start/quota races on both providers. Native discovery preserves all 1,749 prior identities and adds twelve; required Lifecycle jobs retain existing test groups and deadlines. At that checkpoint hosted verification was pending and T015 was unchecked. T017 is already delivered; no historical, browser/TLS, production or release gate closes.

**T017 delivered (25 October 2026):** [Local logout acceptance](../specs/013-administrator-browser-session/local-logout.md#accepted-internal-delivery--25-october-2026) records PR #89 squash `1046d512a2b49936872069f86c8517c6ca788e6f`, all 71 exact-head checks, independent source/evidence reviews, 254 BrowserSessions cases/provider, 1,457 Host cases, 48 mutation kills and all 54 directly inspected coverage inputs/15 unchanged floors. T017 is complete internally. Continue remaining T015 process/restore/orphan cleanup and quota verification; issuer-assisted logout, actual browser/TLS, production composition and all historical/human/release gates remain open.

**Historical T017 candidate (25 October 2026; superseded by delivery above):** Protected local logout and bounded explicit acknowledgement reconciliation were being verified on `091-b3-local-logout`; see [local logout evidence](../specs/013-administrator-browser-session/local-logout.md). At that checkpoint T017 and full T015 were unchecked pending evidence; no production or historical release gate was closed.


**T013/T014 and server-side T012 delivered (25 October 2026):** [Session-use acceptance](../specs/013-administrator-browser-session/session-use.md#accepted-internal-delivery--25-october-2026) records PR #87 squash `c1d699bb0f23c1cf1b7011fc471117303e266392`, all 71 exact-head checks, independent source/evidence reviews, 220 BrowserSessions cases/provider (158 Foundations + 62 Product), 1,440 Host cases, 48 mutation kills and all 54 coverage inputs/15 unchanged floors. T013/T014 are complete internally; T012 remains open for actual trusted-TLS/browser evidence. Next is remaining T015 lifecycle/failure verification, with T017 protected local logout required for callback/logout races. Production composition, full B3 and all historical/human/release/browser-restoration gates remain open.

**T011 delivered (24 October 2026):** [Product callback acceptance](../specs/013-administrator-browser-session/product-browser-callback.md#accepted-t011--24-october-2026) records PR #85 squash `490779b80282ea436d3ec3587f072fae973db682`, all 69 exact-head checks, independent source/evidence reviews, 202 BrowserSessions cases per provider, 1,427 Host cases, 48 mutation kills and all 52 coverage inputs/15 unchanged floors. T011 is complete for internal development. Next is the remaining T012 product-journey verification: repeat sign-in, account/source substitution, pilot/recovery isolation, expired PAR/state and committed authority invalidation, then T013 session status/entry integration. Actual browser/TLS acceptance, production composition and all historical/human/release/browser-restoration gates remain open.

**T010 delivered (24 October 2026):** [Protected login/resume acceptance](../specs/013-administrator-browser-session/protected-browser-login.md#accepted-t010--24-october-2026) records PR #83 squash `b5147d0e28f633e9f42becf8231f437a500afc2d`, all 69 passing jobs, 182 BrowserSessions cases/provider, 1,410 Host cases, 48 mutation kills and all 52 coverage inputs/15 unchanged floors with independent source/evidence review. T010 is complete for internal development. Next is T011 native callback and canonical B1 ticket establishment. Production composition and all historical/human/release/browser-restoration gates remain open.

**T009 delivered (24 October 2026):** [Native browser protocol acceptance](../specs/013-administrator-browser-session/native-browser-protocol.md#accepted-t009--24-october-2026) records PR #81 squash `75b143104f65cdfdc5413ba55635dbe13e5ee64a`, all 69 passing jobs, 158 BrowserSessions cases/provider, 1,381 Host cases, 48 mutation kills and all 52 coverage inputs/15 unchanged floors with independent source/evidence review. T009 is complete for internal development. Next is T010 protected BFF start/resume, then T011 canonical B1 callback; full B3, production activation and all historical/human/release gates remain open.

**Selected three-item batch delivered (24 October 2026):** [T005/T007/T008 acceptance](../specs/013-administrator-browser-session/selected-batch-delivery.md) records normal squashes #78 `e6447e3` and #79 `42c9eda`, each after all 69 exact-head jobs and independent review. Browser coordination, pure browser policy and dedicated fresh password/MFA issuer continuation are delivered internally. Final BrowserSessions passes 143/provider; Host 1,368; all 48 mutation kills, 52 coverage inputs and 15 floors pass. **Next: T009 native B3 request/source-claim composition**, then protected BFF start/resume and callback. Do not repeat delivered work. Full B3, T003/T004 remaining integrations, production activation and all historical/human/release gates remain open; A-009 browser deferrals and PR #69/issue #70 remain open. Earlier dated pending checkpoints below are superseded by this delivery.

**T005 delivered (24 October 2026):** [Browser coordination acceptance](../specs/013-administrator-browser-session/browser-coordination.md#accepted-t005--24-october-2026) records PR #78 squash `e6447e35fc0ec49edfe1acb897818924fd58105f`, all 69 exact-head jobs, independent both-provider/migration evidence, 48 mutation kills and all 52 coverage inputs/15 floors. T005 is complete for internal development. Continue the selected T007/T008 batch in PR #79, with source/local tests implemented and hosted acceptance pending. Product activation and all historical/human/release gates remain open.

**Current implementation batch (24 October 2026):** The user selected **T005, T007 and T008, including required prerequisites**. [T005 source and verification](../specs/013-administrator-browser-session/browser-coordination.md) adds dormant browser coordination with both-provider migrations and tests; hosted acceptance is pending. Continue T007 browser policy and T008 real password/MFA continuation within this same authorized batch.

**Previous implementation direction (23 October 2026):** [A-009](amendments/A-009-roadmap-browser-deferral.md) permits internal B3 roadmap implementation with Playwright/Firefox issues documented and deferred. T006 issuer continuation/completion is accepted below. Continue T005 durable browser coordination, login-intent generations and atomic ticket/audit ordering, then dependent source-session authorization, product callback/cookie and both logout boundaries. Existing browser failures and all historical/human/activation/release gates remain open.

**Delivered B3 prerequisite (22 October):** [native identity/state implementation](../specs/013-administrator-browser-session/native-integration.md) supplies 66 passing focused controls. [Shared Sessions transaction participation](../specs/013-administrator-browser-session/native-transactions.md) now composes ticket/audit writes with an externally owned transaction, permanent failure/overlap denial and final original-expiry checks. Six new provider cases and fourteen preserved BffSessions cases now pass on PostgreSQL and SQL Server. [Exact-source evidence and limits](../specs/013-administrator-browser-session/prerequisite-delivery.md) record PR #71 squash `017bfaa5396e6d2931c99af110faa0710c60e7bb`, all 67 passing checks, 48 mutation kills and all 50 coverage inputs/15 floors. Product routes and activation remain pending.

**Delivered coherent B2 (20 October 2026):** [PR #66](https://github.com/mosesparadise/OpenIdentityAdmin/pull/66) is squash-merged as `42214382f5b6246332fe9b1ecfe00463a5ed9965` after all 67 exact-head jobs pass. Independent review verifies 3,378/3,378 raw executions, zero skips, all 50 coverage inputs/15 unchanged module floors and 48 mutation kills with passing baseline/restored controls. Feature 011 T005–T026, including the requested T005–T009 batch and its required coherent dependencies, are complete for internal B2. Production BFF login, product cookies, API enforcement, refresh and React remain unactivated. [Exact delivery evidence](../specs/011-administrator-issuer-client/b2-delivery.md).

**B3 planning (21 October 2026):** [Feature 013](../specs/013-administrator-browser-session/spec.md) supplies feature 011 T027: request-bound fresh password/MFA, authenticated original session expiry, canonical B1 ticket establishment, browser cookie/CSRF/generation ordering and local plus native issuer-assisted logout. The user explicitly chose a new password/MFA ceremony for every sign-in and both logout boundaries. This is a planning deliverable, not B3 code or activation.

**Delivered native end-session prerequisite (23 October):** [PR #72 evidence](../specs/013-administrator-browser-session/native-end-session.md#accepted-native-prerequisite--23-october-2026) records squash `c21be94f914b6b14179dc2e2c09e7f7879937be1`, all 69 passing jobs, six native cases on both providers, 52 coverage inputs/15 floors and 48 mutation kills. This completes the native validation fixture, not product logout or all of T003. Independent evidence review used exact-source verification, logs and artifact metadata; direct raw-report recount was unavailable.

**Delivered registration contract (23 October):** [PR #73 acceptance](../specs/013-administrator-browser-session/browser-registration-contract.md#accepted-contract--23-october-2026) records squash `98fed50b4a97a20de9a216770c0c5ac489148368`, all 69 passing jobs, 1,215 Host cases, both native provider lanes, 52 coverage inputs/15 floors and 48 mutation kills. Exact B3 metadata is opt-in; B2 defaults remain unchanged.

**Audited upgrade accepted (23 October):** [PR #74 evidence](../specs/013-administrator-browser-session/registration-upgrade.md#accepted-upgrade--23-october-2026) records squash `892267a4b4fc7ea154bba70318cb13b55d536af3`, all 69 jobs, 1,240 Host cases, 35 BrowserSessions cases per provider, 52 coverage inputs/15 floors and 48 mutation kills. The explicit revision-bound upgrade preserves disabled state and atomically revokes pending PAR with sanitized audit.

**Native transport accepted (23 October):** [PR #75 evidence](../specs/013-administrator-browser-session/native-intent-binding.md#accepted-native-transport--23-october-2026) records squash `9f062444d23cbf817905aff5d214ef51c48c294f`, all 69 jobs, 1,270 Host cases, 40 BrowserSessions cases per provider, 52 coverage inputs/15 floors and 48 mutation kills. Canonical native transport is delivered; preserve its 1,321 native test identities.

**Issuer continuation accepted (23 October):** [T006 acceptance](../specs/013-administrator-browser-session/issuer-completion.md#accepted-t006--23-october-2026) records PR [#76](https://github.com/mosesparadise/OpenIdentityAdmin/pull/76) squash `600874938afea432044c3731397ca390453b61ff`, source/tree equivalence, all 69 successful jobs, independent raw evidence for 78 BrowserSessions cases per provider and both upgrade paths, 48 mutation kills, 52 coverage inputs and 15 unchanged floors. T006 is complete for internal development; product routes and complete B3 remain pending. Next is T005 browser generation/intent persistence. Preserve this delivered work and all historical/human/release gates, including the unresolved viewer advisory.

All six historical findings, 48 human rows, 345 not-assessed assurance controls and production/public-release gates remain open. A-004 remains expired and A-005/A-006 concluded. A-009 permits internal B3 development with documented browser deferrals; T028 restoration remains required for browser-support and production/public-release acceptance.

The checkpoint statements below retain their historical dates and results. Earlier pending/unaccepted wording is superseded by the delivered status above; failed evidence and its limits are preserved.

## Historical implementation and review checkpoints

**Current final-boundary continuation (20 October):** [native quota, PAR contention and restored-state evidence](../specs/011-administrator-issuer-client/native-budget-replay-and-restore.md) adds twelve provider cases and explicit PAR expiry boundaries. Local build/discovery preserves all prior identities, total 1,241. Initial hosted admission passes 109/110 on each provider; both new restore cases fail before restoration because the fixture requires a server-only selector from the client. The reviewed fixture correction preserves all oracles; corrected hosted execution is pending. The initial run also retains a PostgreSQL WebKit certificate-negative recurrence and skipped aggregate coverage. Complete exact-head evidence and coherent T005–T009/B2 acceptance before conditional squash. PR #66 remains draft; historical, human and activation/public-release gates remain open.

**Current graceful-process continuation (20 October):** [native client restart and private input controls](../specs/011-administrator-issuer-client/native-client-process-restart.md) adds actual separate-process challenge/callback/replay on both providers, reusing native execution and established process ownership. Local builds, 1,229-case discovery and six non-database framing controls pass; hosted restart execution remains pending. Published `b3bfc6f` passes all 67 jobs: independently verified 3,362 executions, 50 coverage inputs/15 floors and 48 mutation kills. Continue coherent T005–T009/B2 acceptance; PR #66 remains draft and all external gates stay open.

**Current protocol completion/privacy continuation (20 October):** [issuer/client completion and private diagnostics](../specs/011-administrator-issuer-client/native-protocol-completion-and-logs.md) adds eighteen provider cases for issuance commit/cancellation, client state-creation completion and actual client log capture. Local build/discovery/tooling passes with 1,225 cases; hosted execution of this addition is pending. Published `f21f3cb` run 39491080235 passes all 67 jobs, independently verified 3,344 raw executions, 50 coverage inputs/15 floors and 48 mutation kills. Continue coherent T005–T009/B2 acceptance; PR #66 remains draft and all external gates stay open.

**Current wire/registration continuation (20 October):** [native bindings, authorization state and registration drift](../specs/011-administrator-issuer-client/native-wire-and-registration-controls.md) adds 26 provider cases while preserving every prior identity. Published `fc9155` passes all 160 admission cases and all six new security mutation kills with passing original/restored controls. Its terminal run has 64 successful jobs, a PostgreSQL WebKit certificate-evidence failure, failed acceptance and skipped coverage. New source build/discovery/tooling checks pass; hosted execution remains pending. Continue coherent T005–T009/B2 acceptance with PR #66 draft and external gates open.

**Current peer/recovery/mutation continuation (20 October):** [independent issuer replay, actual Sessions read recovery and B2 mutations](../specs/011-administrator-issuer-client/native-peer-and-mutation-controls.md) adds twelve cases and three mandatory security mutation targets. Published `5af4c79` passes all 148 admission cases, including the 24 real authority races; its terminal run has 62 successful jobs, a WebKit enrollment contrast failure, failed acceptance and skipped aggregate coverage. The twelve new cases pass local build/discovery/tooling checks; hosted execution remains pending. Continue coherent T005–T009/B2 acceptance; PR #66 and all external gates remain open.

**Current authority-race continuation (20 October):** [native issuance versus independent committed changes](../specs/011-administrator-issuer-client/native-authority-races.md) adds 24 both-provider/endpoint/order cases using real logout/governance and an explicitly external profile writer. Source reviews and Administrator build pass; new provider execution is pending. Published `17fc6a6` passes all 124 admission controls, including retained-key replacement and explicit HTTPS cancellation. Continue coherent T005–T009/B2 acceptance; PR #66 remains draft and external gates remain open.

**Current state-key/cancellation continuation (20 October):** [native correction and explicit HTTPS cancellation](../specs/011-administrator-issuer-client/native-client-cancellation.md) records 59/60 admission passes per provider at `9a9fc45`, with the missing-retained-signer native exception preserved. The narrow compatibility fix has an unchanged-test original-fail/corrected-pass reproduction; all 1,126 local Host controls pass. Four new provider cancellation cases await hosted execution. Continue coherent T005–T009/B2 acceptance; PR #66 remains draft and all external gates remain open.

**Current durable-client continuation (20 October):** [reached denial controls and credential reload](../specs/011-administrator-issuer-client/native-client-reload.md) records both-provider positive callback, awaited-mutation and concurrent-callback progress at `50d8bb7`, with five later admission failures per provider preserved. Reviewed test corrections and persisted-state reload/retained-key controls are under verification. Continue coherent T005–T009 acceptance; PR #66 remains draft/unmerged and all external gates remain open.

**Current native ID-token correction (20 October):** [public-date regression and signed-response controls](../specs/011-administrator-issuer-client/native-client-identity.md) records a real native original-fail/corrected-pass defect: ID tokens retain public `iat`/`exp`, while state uses private mapped dates. Strict public-date handling, hostile signed-response provider tests and improved quota-race observation are under verification. PR #66 stays draft/unmerged; continue coherent T005–T009 acceptance.

**20 October callback continuation:** [expiry correction and preserved rejection evidence](../specs/011-administrator-issuer-client/native-client-lifetime.md) records the completed `efcd61f5` run: both providers still reject the first positive native callback; SQL foundation also failed. Strict expired-state consumption, observed callback races and safe causal diagnostics are under verification. Continue the coherent T005–T009 batch; PR #66 remains draft/unmerged and all external gates remain open.

**Current callback/HTTPS continuation:** [native round-trip correction and real transport controls](../specs/011-administrator-issuer-client/native-client-https.md) records the callback issuer-representation defect, original-fail/corrected-pass regression, independently generated client keys and pending real HTTPS failure scenarios. Corrected local Host 1,083/1,083 passes. Both-provider callback/mutation/HTTPS acceptance remains pending; continue the coherent batch, with PR #66 draft/unmerged and all external gates open.

**Active correction:** the first native-client hosted run exposed a test-adapter HTTP factory defect and an unused import. The [correction and awaited callback controls](../specs/011-administrator-issuer-client/native-client-composition.md#native-factory-correction-and-awaited-callback-controls) preserve the failed evidence and add real-factory and actual awaited provider controls. Local Host 1,081/1,081 passes; corrected provider execution remains pending. Continue coherent B2 acceptance; no task or external gate is completed here.

**Current B2 implementation (18 October 2026):** [native client composition](../specs/011-administrator-issuer-client/native-client-composition.md) adds the dormant fixed-profile client and two-instance native challenge/callback fixture. All 1,079 Host cases pass; new provider execution and coherent acceptance remain pending. Preceding `d08c96f` passes its 1,483-case subset including both-provider state controls, but full CI retains three failures and skipped aggregate coverage. PR #66 stays draft; T005–T009 and all historical/human/release gates remain open.

**Current native-state continuation (18 October 2026):** [client-state and cryptographic binding implementation](../specs/011-administrator-issuer-client/native-client-state-implementation.md) adds actual native state creation under Sessions quotas, exact native crypto-input observation on client and issuer, and adversarial/provider race controls. All 978 Host and 206 Python controls pass; new database execution is pending. Initializer correction `831f8eb` has independently verified 1,023 units, all 100 admission cases (including six real initializer command cases) and 262 issuer flows; its remaining foundation/aggregate checks are still pending at this checkpoint. PR #66 remains draft/unmerged; complete the coherent B2 dependencies and exact-head acceptance before conditional squash. T005–T009 and all historical/human/release gates remain open.


**Active implementation batch (18 October 2026):** feature 011 T005–T009 and required dependencies/tests are user-authorized. [Verified shared-host source f6584b7](../specs/011-administrator-issuer-client/shared-host-implementation.md#verified-shared-host-checkpoint--18-october-2026) passes all 65 jobs, both providers, combined pilot flows and all 50 coverage inputs/15 floors with independent review. The [native error continuation](../specs/011-administrator-issuer-client/native-error-implementation.md) passes 920 Host controls; its new provider denial/Migrator cases await hosted evidence. [PR #66](https://github.com/mosesparadise/OpenIdentityAdmin/pull/66) remains draft/unmerged. All five tasks remain unchecked pending complete coherent B2 acceptance; native-client, remaining race/quota/failure and final mutation obligations remain. No human or activation/release gate is closed.

**Current delivered checkpoint (17 October 2026):** [PR #64](https://github.com/mosesparadise/OpenIdentityAdmin/pull/64) squash `4e0e5c44172ea4696a480d74006f3ec512e7dcd8` delivers [dormant HTTP response and native client scope ownership](../specs/011-administrator-issuer-client/response-boundary-delivery.md) after all 63 exact-head jobs, 644 unit cases, 22 native foundation cases per provider, 48 coverage inputs/15 floors and 42 mutation kills pass with independent source/evidence reviews. Source, tested merge and squash share tree `fd7d2a87880dd0dba89989e40943e54a8c423157`. Preserve PR #58/#60/#62/#64; do not repeat those prerequisites. Next prove early durable native redemption/assertion consumption across fresh scopes survives later rollback, then quota reservation and issuance commit linearization on both providers. Complete native interoperability, T005/B2, all six historical findings, 48 human rows and activation/public-release gates remain open. Firefox remains deferred only through internal B2 under A-007 and must return before B3 implementation/activation/release. Reverify remote main before acting.

**Prior delivered checkpoint (17 October 2026):** [PR #62](https://github.com/mosesparadise/OpenIdentityAdmin/pull/62) squash `8663ddf4019c2bb7dd4108b03949b17cb97fe26e` delivers [shared request/dispatcher ownership](../specs/011-administrator-issuer-client/request-ownership-delivery.md) after all 63 exact-head jobs, 599 unit cases, 22 foundation cases per provider, 48 coverage inputs/15 floors and 42 mutation kills pass with independent evidence reviews. Source, tested merge and squash share tree `f34247e0e6960a647219bca5adc9cff17de27e13`. Do not repeat this prerequisite or PR #58/#60. Next prove complete HTTP response admission/bounds and native client-created scope propagation, then early durable proof/redemption, quotas and issuance linearization. T005/B2, all six historical findings, 48 human rows and activation/release gates remain open. Firefox remains deferred only through internal B2 under A-007. Reverify remote main before acting.

**Prior delivered checkpoint (16 October 2026):** [feature 011 native ownership](../specs/011-administrator-issuer-client/native-ownership-delivery.md) is squash-merged in [PR #60](https://github.com/mosesparadise/OpenIdentityAdmin/pull/60) as `a4db4228026d2b02cd1d4ba38995fe8e84384752`. The opt-in owner and four native adapters pass all 63 jobs, 552 unit cases, 22 native foundation cases per provider, 48 coverage inputs/15 floors and 42 existing security mutation kills. T005 remains open for shared request deadlines across fresh scopes, actual dispatcher cleanup, early durable proof/redemption, quotas and issuance commit/linearization. Production composition and all human/release gates remain unchanged.

**Prior provider delivery (16 October 2026, Europe/London):** [feature 012](../specs/012-database-provider-plugins/tasks.md) is delivered by [PR #58](https://github.com/mosesparadise/OpenIdentityAdmin/pull/58), squash `f8539bf5aad826319864550c4113609f2205e2e1`. Public project-level relational EF Core registration replaces shared vendor switches; PostgreSQL/SQL Server retain their databases and migration histories. All 63 exact-head jobs, 525 units, 20 foundation cases per provider, 48 coverage inputs/15 module floors and 42 security mutation kills pass. [Accepted source/run/artifact evidence](../specs/012-database-provider-plugins/delivery.md). Feature 011 T005 continued through PR #60 ownership delivery; shared-lifetime/dispatcher and issuance integration remain open. All six findings, 48 human rows and activation/release gates remain open.

**Initial-phase execution scope (15 October 2026):** [A-007](amendments/A-007-initial-phase-browser-scope.md) temporarily defers Firefox while internal B2 roadmap implementation proceeds. Chromium/WebKit, both databases and security mutations remain required; A-007 retained the original nine coverage floors and feature 012 adds six mandatory provider floors (15 total); all full runs require 48 coverage inputs. [PR #56](https://github.com/mosesparadise/OpenIdentityAdmin/pull/56) delivered the native-client/MessagePack prerequisite as `2cfdb55bf128503c5c1b1451d1becad2219430aa` after all 63 amended checks passed. Feature 011 T005 remains open after native ownership delivery; T028 restores Firefox before B3 implementation or activation/release. Deferred Firefox evidence is not a pass.

**Current delivered checkpoint (15 October 2026):** PR [#52](https://github.com/mosesparadise/OpenIdentityAdmin/pull/52) is squash-merged as `ca410c01`. Feature 010 / M02-B1's internal durable protected ticket store passed all 70 exact-head jobs, both-provider native cases, 55 coverage inputs/nine floors and independent architecture/test/security reviews. [Delivery evidence](../specs/010-bff-session-foundation/delivery.md). Production composition remains dormant. All six historical findings and 48 human rows remain open.

**Current B2 planning packet:** [feature 011](../specs/011-administrator-issuer-client/spec.md) fulfills feature 010 T022: fixed administrator issuer/client registration, current-MFA/permission admission, native code/S256/PAR/`private_key_jwt`, durable assertion replay and no automatic mutation retries. Its [tasks](../specs/011-administrator-issuer-client/tasks.md) separate planning and delivered prerequisites from remaining B2 implementation. The [native prerequisite checkpoint](../specs/011-administrator-issuer-client/native-integration-inventory.md) adds the pinned client dependencies and focused native API/transport controls. T004 is delivered in PR #56. [Four installed-manager controls](../specs/011-administrator-issuer-client/native-store-ownership.md) were delivered in PR #57 (`38eb41e`) and characterize the T005 ownership boundary; do not repeat that characterization. The opt-in owner and both-provider/both-store transaction proof are delivered in PR #60. PR #62 delivers shared multi-scope deadlines and actual dispatcher ownership. T005 remains open for complete HTTP response admission/bounds, native client-created scope propagation, early durable proof/redemption, quotas and issuance integration, then the complete reviewed B2 slice. B3 browser login/callback/logout and M02-C/D/E refresh/API/React remain open; stored tickets do not establish current authority.

**Prior engineering delivery:** PR #50 squash `e780cfa9` and PR #53's delivery record `bb377510` retire the witness exception and accept bounded database-image preparation. [Evidence](../specs/009-engineering-standards/witness-delivery.md). Feature 009 T020/T021 are complete; wider T015 remains open. No allowance was renewed.

**Historical planning continuation (15 October 2026, before PR #51 merged):** the user requested delivery progress and approved preparing M02-B scope/dependencies. [Feature 010](../specs/010-bff-session-foundation/spec.md) is the next bounded packet. Its [tasks](../specs/010-bff-session-foundation/tasks.md) separate planning delivery from unstarted protected-ticket-store implementation and later issuer/client/browser/API/React work. Planning supplies no runtime/activation acceptance. All six findings and 48 human rows remain open.

**Historical executable-delivery blocker — resolved by PR #50 delivery:** [PR #50](https://github.com/mosesparadise/OpenIdentityAdmin/pull/50) contained the witness exception retirement but remained draft after failed required PostgreSQL/WebKit CI. Later 1/1 and 30/30 diagnostics passed without reproducing the failed sequence or establishing a correction. Further native diagnostics are paused; [disposition and single-comparison stop condition](../specs/009-engineering-standards/witness-ci-disposition.md). Main's allowance expired on 15 October, so executable delivery required its actual retirement and passing gates. Planning proceeded independently; no exception was renewed.

**Latest delivered checkpoint (13 October 2026):** PR [#48](https://github.com/mosesparadise/OpenIdentityAdmin/pull/48) was normally squash-merged as `f4995183453ba194e8136143f3ec6878fb16a7c9` after reviewed head `2e17aca6` passed all 70 jobs in run `38479414481`, all six mutation suites (42 kills with baseline/restored controls), all 55 coverage inputs and nine module floors. Feature 008 T020/T021 and correction F005 are complete for internal development scope. All six historical findings, 48 human rows and activation/public-release gates remain open. Earlier correction/hold notices below describe prior checkpoints. [Final evidence](../specs/008-administrator-foundation/governance-delivery.md).

**Historical full-CI follow-up checkpoint:** the first correction run exposed a stale shared inventory assertion and newly reported Pkcs advisories. Provider totals are now independently checked as 790/895; Pkcs 10.0.13 replaces both vulnerable resolved versions across all 18 affected lock files. Local locked build, 32 credential controls, 182 Python controls, current 23-project advisory and 233-pair license checks pass. Final exact-head CI remains required; no historical or human/release finding is closed.

**Earlier PR48 correction checkpoint (13 October 2026):** the user authorized fixing the failed checks after requesting a conditional requirements-based squash. The guarded SQL privilege oracle and fixed-population witness fixture are independently reviewed. SQL baseline/restored controls and PostgreSQL controls pass 2/2 each; the SQL omitted-witness mutant reaches its exact unsafe-commit assertion. All 916 prior portable identities remain; 105 SQL-only pure controls give 1,021 total. [Correction record](../specs/008-administrator-foundation/governance-failure-corrections.md). Next: final exact-head full CI, all mutation artifacts, coverage and delivery review. T020/T021 remain pending that evidence; PR48 stays draft/unmerged at this checkpoint. All six findings and 48 unexecuted human rows remain open; A-004/A-005/A-006 are not renewed. Earlier notices below are historical.

**Latest registry investigation (13 October 2026):** registry/manifest requests succeed, but observed layer-download hosts `westcentralus.data.mcr.microsoft.com` and `centralus.data.mcr.microsoft.com` receive proxy CONNECT 403 and are absent from the enforced allowlist. [Evidence and exact configuration handoff](../specs/008-administrator-foundation/sql-diagnostic-readiness.md#registry-access-investigation--13-october-2026). No policy change, image pull or SQL execution occurred; all delivery and release blockers remain open.

**Latest user-requested retry (13 October 2026):** after “Try again,” one additional pinned-image acquisition failed after 10.240 seconds with `forbidden-response-text`; the image remains absent. No SQL experiment ran. [Separate retry evidence](../specs/008-administrator-foundation/sql-diagnostic-readiness.md#user-requested-retry--13-october-2026). PR48, all six findings and acceptance/public-release blockers remain open.

**Current A-006 disposition (13 October 2026):** approved bounded preparation is complete; the one permitted pinned SQL image acquisition failed with the `forbidden-response-text` category, and the image remains absent. No SQL ordinary or mutant experiment ran. [Reviewed disposition](../specs/008-administrator-foundation/sql-diagnostic-readiness.md) records tooling, seeded controls and limits. A-006 concludes with publication; no retry, production correction, full CI or merge is authorized. PR48 remains draft/unmerged, all six findings and human/public-release blockers open.

**Historical A-005 disposition:** [A-005 execution](../specs/008-administrator-foundation/governance-diagnostics.md) has concluded: PostgreSQL2/2 passed; SQL ordinary2/2 and mutant1/1 failed with no retained post-Setup observations. The pinned SQL image is absent locally; causation remains unproven. A-005 authorizes no further execution. [A-006 SQL readiness diagnostics](amendments/A-006-sql-diagnostic-readiness.md) was proposed at that checkpoint and subsequently approved; see the current disposition above. PR48 remains draft/unmerged, T020/T021 halted, all six findings and human/public-release blockers open.

**Historical A-005 diagnostic approval (13 October 2026; now concluded):** the user approved [bounded governance diagnostics](amendments/A-005-governance-diagnostics.md). PR #48 remains unmerged, A-004 remains expired, and all acceptance/public-release blockers remain open. That approval authorized only safe diagnostic instrumentation, seeded controls and the specified focused experiments; those experiments are now finished.

**Delivery hold (13 October 2026):** A-004 expired on incomplete required SQL mutation evidence in PR48. T020/T021 remain incomplete and unmerged; no runtime continuation is authorized. [Verification and proposed diagnostics](../specs/008-administrator-foundation/governance-verification.md). Earlier implementation checkpoints below remain historical observations, not current delivery authority.

This is the living view of **all approved work**, as of 15 October 2026. It supplements the immutable [v0.2 plan](approved-v0.2/06-spec-kit-plan.md), [PRD](approved-v0.2/00-prd.md) and [approval record](approval.md). Dates are status dates, not delivery estimates. No estimate is invented before a feature's dependencies and acceptance work are understood.

**Current merged capability (`main`):** native persistence, both-provider migrations and default health-only Aspire hosts, strict xUnit v3/MTP/coverage/supply-chain gates, AI instructions, durable issuer credentials/encrypted Data Protection, and an explicitly enabled **Development-only first-party login/code-S256 pilot**. Explicitly enabled administrator enrollment, password/TOTP account login, restricted recovery, factor/code replacement and local logout are also implemented. Internal current-permission, atomic-audit and usable-administrator governance is delivered through PR #48. Full pilot/MFA milestone acceptance remains open; the internal BFF ticket store is delivered in PR #52, while browser BFF journeys, React and production management APIs remain unimplemented.

**Current increment:** M02-A increment 3 internal T020/T021 governance is delivered in PR #48 under the current conditional delivery instruction; increment 2 human/overall acceptance and all six historical findings remain open. The T016 design checkpoint merged in [PR #24](https://github.com/mosesparadise/OpenIdentityAdmin/pull/24); [T022 account composition](../specs/008-administrator-foundation/account-composition.md) was squash-merged in [PR #25](https://github.com/mosesparadise/OpenIdentityAdmin/pull/25): independent activation/protection, explicit route/scheme isolation and 31 new regression cases. [T023 protected factor storage](../specs/008-administrator-foundation/factor-storage.md) was squash-merged in [PR #27](https://github.com/mosesparadise/OpenIdentityAdmin/pull/27) with both-provider migrations and 51 Factors cases per provider. Administrator account MFA/login is accepted through PR #30 and recovery/security through PR #31; broader administration remains unavailable. Engineering standards/proportional CI/code-quality enforcement merged in [PR #22](https://github.com/mosesparadise/OpenIdentityAdmin/pull/22); appsettings-backed OpenAPI metadata/viewer regression work merged in [PR #23](https://github.com/mosesparadise/OpenIdentityAdmin/pull/23) as `35873ee`. See [feature 009 tasks](../specs/009-engineering-standards/tasks.md) for separate legacy cleanup.

M02-A increment 1 was squash-merged in [PR #21](https://github.com/mosesparadise/OpenIdentityAdmin/pull/21) as `38535bd`: protected first-administrator bootstrap, permission/governance storage and both-provider migrations. Final revision passed 31 required checks and 1,301 ordinary .NET cases; one restore-only setup retry is recorded on the PR. Bootstrap initially leaves the account disabled pending explicit MFA enrollment.

**Current authentication work:** T025 protected enrollment/MFA login/authoritative account sessions was squash-merged in [PR #30](https://github.com/mosesparadise/OpenIdentityAdmin/pull/30) (`78d77c3`), with all 48 CI jobs, 1,666 required .NET matrix cases and 35 coverage inputs passing. T026 recovery/security/logout was squash-merged in [PR #31](https://github.com/mosesparadise/OpenIdentityAdmin/pull/31) (`c10f9d2`); see the [execution packet](../specs/008-administrator-foundation/recovery-security.md). T027 evidence gates are accepted in PR #33 (`ab8b62d`); T028 automated evidence is accepted in PR #34 (`fafc98d`); T029 scoped operational handoff was squash-merged in [PR #35](https://github.com/mosesparadise/OpenIdentityAdmin/pull/35) as `8792f85`, after final head `eb2cd0a` passed all 62 checks in run `38354470938`. [A-003](amendments/A-003-startup-investigation-sequencing.md) expired at that merge. ADM-OPS-01 remains unresolved and acceptance/public-release-blocking. The subsequent main run `38355735749` failed a separate Firefox synthetic history-readiness control (ADM-EVID-01); it is not clean acceptance. The [investigation](../specs/008-administrator-foundation/startup-investigation.md) records the retained failures, three corrected PostgreSQL diagnostic controls and next evidence requirements. Neither finding has a demonstrated causal correction. T031 was squash-merged in [PR #37](https://github.com/mosesparadise/OpenIdentityAdmin/pull/37) (`1a043c0`) after all 62 exact-head checks passed, adding bounded sanitized startup-transition evidence and 20 diagnostic controls. [T032 browser diagnostics](../specs/008-administrator-foundation/history-diagnostics.md) was squash-merged in [PR #38](https://github.com/mosesparadise/OpenIdentityAdmin/pull/38) (`fbd8ca9`) after all 62 exact-head checks passed. [T019 governance design](../specs/008-administrator-foundation/governance-design.md) is independently reviewed and supplies the usable-administrator, current-permission and supported-recovery contracts plus planned GOV-01–12 scenarios. The design itself supplies no runtime authority. Expired A-003 does not authorize further implementation; the later explicit A-004 approval originally authorized internal T020/T021 governance and subsequently expired. PR #48 delivery follows the current conditional correction/delivery instruction. Human observations keep whole-increment acceptance open, and broader runtime work remains gated. Administrator API/BFF remains unavailable until M02-B–D.

M01-F contract tooling was squash-merged in [PR #20](https://github.com/mosesparadise/OpenIdentityAdmin/pull/20) as `6c64d34`. Production documentation remains unavailable until M02/M04 security/resource acceptance and the separate [vendor activation gate](../eng/contracts/README.md) are complete. [Feature 007 T015](../specs/007-api-contract-foundation/tasks.md) remains partial and activation/release-blocking. Pilot T021 still needs named human assessors, an interactive HTTPS client and recorded manual results; its handoff was delivered in PR #16. M01-E restart/distribution/key lifecycle was delivered in PRs #17–#19; prior evidence remains in [feature 006](../specs/006-issuer-lifecycle/verification.md).

M01-F, Admin BFF/React and the wider R1 product remain open. The five-minute administrator application-creation target remains NFR-09/M09-A, not a pilot-login target. A-001 retains actual certification as a public-release gate; all 345 ASVS controls remain pending/not_assessed.

Milestone numbers below come from the approved product roadmap. Local Spec Kit feature numbers are increments: `001-platform-foundation` and `002-issuer-foundation` both contribute to **milestone 001**. They do not complete milestones 001 and 002.

**Current bounded investigation batch:** T033 was squash-merged in [PR #44](https://github.com/mosesparadise/OpenIdentityAdmin/pull/44) as `65031d7` after all 62 final-head checks passed. Its [Worker packet](../specs/008-administrator-foundation/worker-availability-investigation.md) preserves the earlier failed SQL/WebKit certificate-evidence run. T034 was squash-merged in [PR #45](https://github.com/mosesparadise/OpenIdentityAdmin/pull/45) as `b990745`, completing the [bounded Firefox reconciliation](../specs/008-administrator-foundation/firefox-history-investigation.md). T035 supplies the [acceptance summary](../specs/008-administrator-foundation/acceptance-reconciliation.md), [user-owned Windows/WSL2 assessment handoff](operations/administrator-manual-handoff.md) and [A-004](amendments/A-004-governance-sequencing.md). All 48 proposed manual rows remain not_run. Worker, Firefox, certificate evidence and the new mutation-verifier timeout remain unresolved acceptance/release blockers. [PR #46](https://github.com/mosesparadise/OpenIdentityAdmin/pull/46) was squash-merged as `9e72770` after final head `b034ca7` passed all 62 jobs in run `38395691033`, all 49 coverage inputs and nine module floors. Independent review reconciled all four sanitized mutation artifacts (30 recorded kills, complete baseline/restored controls); raw TRX revalidation and historical causal closure are not claimed. The user explicitly approved A-004 on 13 October 2026 for internal T020/T021 only. The [implementation packet](../specs/008-administrator-foundation/governance-implementation.md) was published before coding; internal implementation and verification are now delivered in PR #48 under the current conditional instruction. All six historical findings and human/release gates remain unresolved, and Admin BFF/API/React remains unavailable.

**Completed engineering batch:** feature 009 T017–T019 cover configuration-test names, the Core permission catalogue and shared lifecycle evidence, each in a separate reviewed squash PR. T017 was squash-merged in [PR #40](https://github.com/mosesparadise/OpenIdentityAdmin/pull/40), retiring27 findings after all62 CI jobs passed. T018 was squash-merged in [PR #41](https://github.com/mosesparadise/OpenIdentityAdmin/pull/41), preserving all permissions and retiring3 more findings after all62 checks passed. T019 was squash-merged in [PR #42](https://github.com/mosesparadise/OpenIdentityAdmin/pull/42), retiring17 fixture findings after all62 checks passed. The batch retired47 exact findings in total (1886→1839), with no new allowances or exceptions. These are bounded portions of the still-open T013–T015 retrofit. That cleanup did not close ADM-OPS-01/ADM-EVID-01 or itself authorize feature 008 T020/T021; the later explicit A-004 decision is recorded above. See the [task packet](../specs/009-engineering-standards/tasks.md#approved-focused-retrofit-batch--13-october-2026).

## Status, ownership and evidence

- **Done:** the bounded task has actual acceptance evidence. PR merge state is recorded separately.
- **Partial:** some acceptance exists; the remaining scope is explicitly listed.
- **Planned:** implementation/required acceptance is outstanding. A planned task is not a verified capability.
- **In progress:** an authorized task is being implemented or verified; its acceptance remains pending.
- **Externally blocked:** an identified dependency prevents its acceptance; independent authorized development can continue.

The implementation lead owns code/tasks/evidence; architecture, test and relevant specialist reviewers independently inspect each increment. Operator/security-assurance owners must supply deployment decisions, independent assessment and external release evidence. AI reviewers do not stand in for these owners. Every implementation feature expands the tasks below into a Spec Kit specification, plan, dependency-ordered file-level tasks, control/test links and verification record before coding.

| Feature / change | Status | Detailed tasks and evidence | Merge state |
| --- | --- | --- | --- |
| Platform foundation, grouped layout, xUnit v3/MTP | Done for bounded scope | [Tasks](../specs/001-platform-foundation/tasks.md), [foundation evidence](../specs/001-platform-foundation/verification.md), [MTP/layout evidence](../specs/001-platform-foundation/verification-mtp-layout.md) | PR #1 merged |
| Durable issuer credentials and Data Protection | Done for bounded scope | [Tasks](../specs/002-issuer-foundation/tasks.md), [evidence](../specs/002-issuer-foundation/verification.md), [operations](operations/issuer-protection.md) | [PR #2](https://github.com/mosesparadise/OpenIdentityAdmin/pull/2) squash-merged as `8079b5e` |
| Configuration references, static analysis and this roadmap | Done | [T014–T018](../specs/002-issuer-foundation/tasks.md), [quality policy](engineering/code-quality.md) | Squash-merged in PR #2 as `8079b5e` |
| Assurance register baseline | Done for bounded scope | [Feature 003 tasks](../specs/003-assurance-register/tasks.md), [register](assurance/README.md) | [PR #3](https://github.com/mosesparadise/OpenIdentityAdmin/pull/3) squash-merged as `df828d6` |
| First-party login and S256 code flow | Partial; bounded implementation and T023–T028/T030 merged; T032 and T021 handoff merged; human execution pending | [Feature 004 spec](../specs/004-first-party-login/spec.md), [32 tasks and acceptance gaps](../specs/004-first-party-login/tasks.md), [current evidence matrix](../specs/004-first-party-login/acceptance-matrix.md), [full issuer backlog](engineering/issuer-flow-backlog.md) | Pilot/operations through PRs #4–#9; corrected browser/mutation acceptance in PR #11 (`bdd45e5`); atomic capacity in PR #12 (`fca82fb`). T029 merged in PR #13. T031/T018 merged in PR #14. T032 squash-merged in PR #15 as `f1b1a4f`; [manual assessment instructions](operations/pilot-manual-assessment.md) and a results template now support the remaining T021 obligation. No human results are recorded; manual/full-feature acceptance remains open. |
| Explicit host and feature composition | Complete; merged | [Feature 005 spec](../specs/005-host-composition/spec.md), [plan](../specs/005-host-composition/plan.md), [14 completed tasks](../specs/005-host-composition/tasks.md), [evidence](../specs/005-host-composition/verification.md), [convention](engineering/host-composition.md) | [PR #8](https://github.com/mosesparadise/OpenIdentityAdmin/pull/8) squash-merged as `64d8ceb`; final head `3241d15` passed all seven gates in [run38090792266](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/38090792266), including603 cases with zero skips and all nine coverage floors |
| Management contract foundation | Done for bounded tooling; production documentation/vendor acceptance remain partial | [Feature 007 tasks](../specs/007-api-contract-foundation/tasks.md), [evidence](../specs/007-api-contract-foundation/verification.md), [commands](../specs/007-api-contract-foundation/quickstart.md) | [PR #20](https://github.com/mosesparadise/OpenIdentityAdmin/pull/20) squash-merged as `6c64d34`; T015 remains open |

| Protected administrator bootstrap and storage | Done for bounded implementation acceptance; whole-increment and human/release acceptance remain open | [Feature 008 tasks](../specs/008-administrator-foundation/tasks.md), [evidence](../specs/008-administrator-foundation/verification.md), [operator instructions](../specs/008-administrator-foundation/quickstart.md) | [PR #21](https://github.com/mosesparadise/OpenIdentityAdmin/pull/21) records final documentation checks and normal squash; bootstrap remains independently accepted; usable local administrator MFA/recovery followed in PRs #30–#31; API/BFF authority remains pending; internal governance enforcement is delivered in PR #48 |

## Milestone 001 — Platform and issuer foundation (partial)

| Task | Status | Deliverable and acceptance |
| --- | --- | --- |
| M01-A | Done | Grouped solution/Features, native Identity/OpenIddict stores, both provider migrations, isolated Aspire, health/telemetry, test/report/coverage infrastructure and evaluated AI instructions. See feature 001 evidence. |
| M01-B | Done | External distinct RSA credentials, encrypted issuer-specific DP, safe startup, reload/wrapper rollover and operator runbook. See feature 002. This does not prove cookie/code/token restart or public-key overlap. |
| M01-C | Partial; baseline verified | [Feature 003](../specs/003-assurance-register/spec.md) imports the complete official catalogue and adds register integrity checks. Final named ownership, applicability, normative crosswalks and product evidence remain pending. Determine applicability across L1–L3, create threat/control/requirement/evidence registers with owners and exceptions; maintain throughout delivery. Do not invent control identifiers or defer mapping until release. |
| M01-D | Partial, feature 004 | One real non-administrator first-party login/S256 code flow: safe explicit synthetic bootstrap, protected themed Razor form, bound browser interactions, named authentication schemes, OpenIddict validation/crypto, Minimal API application decisions, current eligibility and deliberate claims. These implemented paths have both-provider evidence. T031 closes the specified transport matrix; T032 proves representative committed current-authorization denials. [T021 assessment preparation](../specs/004-first-party-login/manual-acceptance.md) tracks the handoff; named human assessors, an interactive HTTPS client, qualified manual UI evidence and full convergence remain open. |
| M01-E | Controlled restart, distribution and key lifecycle delivered through PR #19 | [Feature 006 spec/plan/tasks](../specs/006-issuer-lifecycle/spec.md). Real session/code/token restart and two-instance behavior; single-use code concurrency/replay; staged public JWKS and signing/encryption overlap/retirement. Retain every unbuilt ISS-001–012 acceptance item explicitly. |
| M01-F | Partial | PR20 delivered contract versioning, generation and client compatibility checks. Feature 018 added authenticated application reads. PR147 delivered the protected same-origin proxy and both read-only viewers for the delivered management resources in the opt-in Development demo. CI730 verified both database providers and both browser engines. Broader management resources and public release have separate gates. Protocol routes keep their existing URLs. [Contract foundation](../specs/007-api-contract-foundation/spec.md) · [Viewer qualification](../eng/contracts/README.md) |
| M01-G | Done | Adapt reference configuration, enforce static analysis/formatting, document the full roadmap, and adopt squash merges. Seeded rule failures and both-provider regression passed; see [quality evidence](../specs/002-issuer-foundation/verification-quality.md). |

Dependencies: M01-A/B enable M01-D/E. M01-C starts with feature 003 before the next login slice and continues throughout. M01-F tooling can proceed independently but remains required before accepted management endpoints; actual authenticated docs/proxy acceptance depends on M02-A–D and real resource contracts continue in M04-D. Milestone 001 remains partial until its whole approved acceptance passes. PR #19 final SQL issuer time was 653.141s against the unchanged 660s bound; retain that performance follow-up and isolate new contract work from that invocation.

## Milestone 002 — Secure administrator session (partially delivered)

Prerequisites: issuer flow and durable session/key behavior; minimum administrator MFA, enrollment/recovery and current-permission controls must exist before exposing administrator access. This pulls the necessary subset of milestone 005 forward.

| Task | Deliverable and acceptance |
| --- | --- |
| M02-A | In progress: [feature 008](../specs/008-administrator-foundation/spec.md), three approved increments with separately reviewed task PRs. First increment accepted in PR #21: protected bootstrap, inert pending administrator and explicit permission/governance storage, verified on both providers. T024–T026 ceremony protection, TOTP enrollment/login and restricted recovery/security are accepted in PRs #29–#31. T027 accepted in PR #33; T028 automated scope and T029 handoff merged in PRs #34–#35. T019 design was delivered in PR #39; T033–T035 diagnostic/evidence/human handoff work is delivered in PRs #44–47. T020/T021 current authority and last-administrator enforcement were delivered in PR #48 after all 70 exact-head checks passed. All six historical findings and T028/T029 human/overall acceptance remain unresolved. Second-administrator onboarding remains an M05 lifecycle dependency; role assignment alone does not supply it. The protected application-read API/BFF authority is delivered under M02-D below; broader management actions remain pending. Local B3 browser sessions are delivered below. |
| M02-B | B1 durable protected tickets are accepted in PR #52 (`ca410c01`). [B2 issuer/client integration](../specs/011-administrator-issuer-client/b2-delivery.md) is accepted and squash-merged in PR #66 (`42214382`): current administrator authority, fixed PAR/S256/private-key proof, durable replay/quotas and native client interoperability on both providers. T005–T026 are complete for internal B2; production BFF login/cookies remain dormant. [Feature 013](../specs/013-administrator-browser-session/spec.md) supplies T027 B3 planning with user-selected fresh password/MFA and local plus issuer-assisted logout. A-009 permits internal B3 implementation: its native login/session/logout, cross-store audit provenance and retained-engine browser acceptance are delivered through PRs #102/#103. T003/T004/T012/T016/T023 are internally accepted; the coherent delivery records complete T024. T028 restoration remains required before browser-support acceptance, activation or release. |
| M02-C | [Feature016](../specs/016-administrator-refresh/spec.md) has delivered dormant native prerequisites; activation and T003–T022 remain open. Remaining scope: two-node refresh serialization, rotation/replay response, fail-closed eligibility, CSRF/fixation/origin/proxy controls and concurrency/response-loss tests. |
| M02-D | Protected application-read authority delivered in PR118; PR120 adds current independently authorized create/edit/credential replacement, exact JSON/CSRF transport and original bounded publication on both providers. Remaining management APIs and release acceptance stay open. |
| M02-E | Native Aspire React workspace delivered in PR116, protected Applications list in PR118 and create/details/edit/secret replacement in PR120. Retained browser/theme/reflow/automated accessibility and both provider demos pass. Qualified manual/Windows acceptance remains open. |

## Milestone 003 — Scopes, audiences and claims (approved managed-profile scope delivered)

Prerequisite: milestone 002. Real UserInfo needed for this milestone's approved claim-policy exit must be implemented here; milestone 007 later completes the surface.

| Task | Deliverable and acceptance |
| --- | --- |
| M03-A | Delivered in PR128: scope/audience search/create/edit and durable deletion, current permissions, safe references, concurrency and atomic audits on both databases. See [feature023 acceptance](../specs/023-scope-audience-catalogue/acceptance.md). |
| M03-B | Delivered for the approved managed profile in PR128/PR130/PR132/PR134: finite claim policy, explicit assignment, current-policy bindings, requested/allowed/consented scopes and at most one mapped API audience. See [qualified internal acceptance](../specs/023-scope-audience-catalogue/consent-acceptance.md). |
| M03-C | Delivered in PR134: independently validated native tokens and current-authority scope-filtered UserInfo, exact subject, consented current email, wrong-profile rejection and policy/revocation changes on both providers. Machine activation remains separate. |

## Milestone 004 — Application lifecycle (selected managed-profile lifecycle delivered)

Prerequisites: milestones 002–003 and the actual protocol capabilities being offered. Do not accept an unimplemented grant merely because it is shown in a client profile.

| Task | Deliverable and acceptance |
| --- | --- |
| M04-A | Catalogue/search/paging delivered in PR118; sanitized details/create/edit in PR120; managed disable/re-enable in PR122, with current permission/MFA, atomic reason/audit, concurrency and issuer enforcement. PR124 delivers durable bulk grant revocation, current batch authority, progress and explicit recovery while the application stays disabled. PR138 delivers configuration-only cloning with a fresh credential; PR139 delivers user-selected permanent retirement, retained history/client identity and durable cleanup/recovery. The selected managed-profile lifecycle is delivered; broader profiles and manual/external acceptance remain open. |
| M04-B | PR120 delivers the managed confidential web code/S256 profile with exact HTTPS redirects, Basic authentication, fresh password/MFA and explicit consent. PR134 adds assigned scopes, email policy and UserInfo. PR142 delivers the storage prerequisite. PR143 and PR146 deliver public native and browser S256 clients. Browser clients have per-registration HTTPS origin checks. PR149 delivers confidential machine registration and client credentials with assigned API scopes. PR152 delivers public device registration and issuer-hosted verification. PR150 delivers signed client authentication for confidential web and machine registrations. |
| M04-C | PR120 delivers manager-hashed one-time shared secrets, enforced expiry, immediate explicit replacement and lost-output recovery with no plaintext reread. PR150 adds public-key registration and audited replacement for machine and confidential web applications. The issuer binds each signed assertion to the current credential and consumes its identifier across rotations. Broader credential lifecycle work remains open. |
| M04-D | PR118/PR120 deliver versioned application list/details/write contracts; PR122 adds finite versioned lifecycle contracts; PR124 adds grant-job admission/status/continuation contracts. PR138/PR139 add clone/retirement and retained-status contracts. Admin API/BFF preconditions/CSRF, generated TypeScript and compatibility checks are delivered. PR136 adds the ordinary Aspire managed client/API integration example with reviewed CI603 acceptance. PR141 and PR143 add web and native integration settings, and PR143 adds versioned public native registration contracts. PR149 adds versioned machine registration and service integration settings. PR150 adds versioned web and machine key registration, rotation and profile-specific integration settings. PR147 adds protected read-only viewers and permission-filtered contracts for the delivered management resources. Further resources follow their own roadmap items. |
| M04-E | Hosted registration-to-token journeys passed for all seven supported profiles on both databases. The shared-secret web (CI730), public device (CI740), signing-key web (CI762), public native (CI766) and public browser (CI775) clients completed interactive authorization. Both machine clients (CI751 and CI757) used their tokens to read an order. Provider tests cover credential replacement, disabled clients and concurrent lifecycle changes. PR138 and PR139 cover cloning and permanent retirement with retained history and recovery. Manual and external acceptance remain open. [Public browser acceptance](../specs/026-managed-client-profiles/verification.md#hosted-acceptance-of-the-public-browser-client-journey) · [Profile-by-profile evidence](../specs/026-managed-client-profiles/verification.md#m04-e-application-lifecycle-evidence) · [Retirement acceptance](../specs/025-application-clone-retirement/retirement-acceptance.md) · [Legacy pilot replay](../specs/022-pilot-replay-serialization/acceptance.md) |

## Milestone 005 — Accounts and strong authentication (in progress)

Prerequisites: milestone 001 and secure administration from 002; administrator protection needed by 002 is delivered earlier, not postponed here.

| Task | Deliverable and acceptance |
| --- | --- |
| M05-A | Completed. The directory supports search with `users.read`. The editor supports ordinary account creation and profile edits with `users.write` and recent MFA. Role discovery, custom role creation, assignment and removal for ordinary users are accepted on both providers. [Removal acceptance](../specs/033-custom-role-removal/verification.md#hosted-acceptance) [Assignment acceptance](../specs/032-custom-role-assignment/verification.md#hosted-acceptance) [Role directory acceptance](../specs/030-role-directory/verification.md#hosted-acceptance-on-main) [Ordinary account disablement](../specs/034-ordinary-account-disablement/verification.md#hosted-acceptance) is accepted on both providers. [Ordinary account unlock](../specs/035-ordinary-account-unlock/verification.md#hosted-acceptance) is accepted on both providers. [Ordinary account recovery](../specs/036-ordinary-account-recovery/verification.md#hosted-acceptance) is accepted on both providers, including address confirmation, protected mail delivery and owner-completed password reset. [Ordinary user claim assignment](../specs/037-ordinary-user-claims/verification.md#hosted-acceptance) is accepted on both providers. [Issuer-confirmed specialist role permission changes](../specs/038-role-permission-administration/verification.md#hosted-acceptance) are accepted on both providers. [Controlled account deletion](../specs/039-controlled-account-deletion/verification.md#hosted-acceptance) is accepted on both providers and retained browsers. [Directory acceptance](../specs/027-user-directory/verification.md#hosted-acceptance-on-main) · [Editor acceptance](../specs/028-user-account-editor/verification.md#hosted-acceptance-on-main) |
| M05-B | Issuer recovery settings, address confirmation, protected mail delivery and password reset for existing ordinary password holders are accepted on both providers. [Ordinary issuer sign-in and sign-out](../specs/040-ordinary-issuer-session/verification.md#hosted-acceptance) is accepted on PostgreSQL and SQL Server in Chromium and WebKit. [Optional registration](../specs/041-optional-public-registration/verification.md#hosted-acceptance) is accepted on the same database and browser matrix. The [shared password limit](../specs/040-ordinary-issuer-session/verification.md#os-02-recovery-password-regression) covers recovery settings. [Optional self-service reset](../specs/042-self-service-password-reset/verification.md#hosted-acceptance) and its request limits are accepted on both databases and browsers. [Recovery acceptance](../specs/036-ordinary-account-recovery/verification.md#hosted-acceptance) |
| M05-C | [Ordinary TOTP enrollment, two-step sign-in, app replacement, recovery codes and replay protection](../specs/043-ordinary-authenticators/verification.md#hosted-acceptance) are accepted on both providers in Chromium and WebKit. [Ordinary passkey enrollment, passwordless sign-in, replacement and removal](../specs/044-ordinary-passkeys/verification.md#hosted-acceptance) are accepted with native origin, RP ID and device verification checks. An owner who loses a passkey can still sign in with a password and authenticator app. [Administrator passkey enrollment, sign-in, replacement and removal](../specs/045-administrator-passkeys/verification.md#hosted-acceptance) are accepted on both providers. The [credential loss policy](operations/credential-loss.md) requires containment review and leaves the original account inaccessible when every supported proof is lost. |
| M05-D | [Fixed OIDC federation](../specs/047-oidc-federation/verification.md) binds exact issuer and subject, requires local proof before linking and uses a controlled HTTPS provider in the Aspire test harness. [Hosted acceptance](../specs/047-oidc-federation/verification.md#hosted-acceptance) passed on both providers in Chromium and WebKit. [Mail delivery](../specs/042-self-service-password-reset/verification.md) has separate verification. |

## Milestone 006 — Consent and access lifecycle (in progress)

Prerequisites: milestones 003–005. Distinguish cookie, refresh, token-entry, authorization and offline access-token effects explicitly.

| Task | Deliverable and acceptance |
| --- | --- |
| M06-A | Managed explicit, one-time and remembered consent, scope changes, prompts, maximum age and silent denial in [048](../specs/048-consent-policies/tasks.md). [049](../specs/049-consent-trust/verification.md) covers trusted first-party designation, external preapproval and withdrawal under [A-011](amendments/A-011-managed-consent-trust.md). |
| M06-B | [050](../specs/050-ordinary-refresh/spec.md) covers explicit client review, account consent, current disclosure, narrowing, rotation, replay and personal withdrawal under [A-012](amendments/A-012-ordinary-refresh.md). Internal Development opt-in only. Preserve separate administrator BFF requirements. |
| M06-C | [AC01–05](../specs/051-personal-access/tasks.md) cover owned grants, administrator authorization, token and local session visibility and single-grant revocation. [SR01–05](../specs/052-subject-revocation/verification.md) add durable subject jobs and cross-instance enforcement for managed grants. |

## Milestone 007 — Device and protocol completion (partial)

Prerequisites: milestones 003–006. Implement earlier subsets when required by accepted client/scope/BFF journeys; complete every advertised capability here.

| Task | Deliverable and acceptance |
| --- | --- |
| M07-A | PR149 delivers the milestone 004 client-credentials subset. A confidential service authenticates with HTTP Basic and receives a machine-subject access token for one assigned API audience. PR150 adds signed client assertions against the current registered public key. |
| M07-B | PR152 delivers public device authorization, issuer-hosted confirmation, paced polling, denial, expiry and one-time redemption. PA01–05 add client-specific mandatory PAR beyond the fixed BFF, including authentication, one-browser binding, expiry and direct-request denial. |
| M07-C | IN01–05 deliver audience-bound managed access-token introspection. RV01–05 add client revocation of individual access tokens and offline families. UI01–05 complete the approved managed UserInfo profile. LO01–05 add RP-initiated logout for explicitly registered shared-secret web clients, including browser ownership, native ID token hints, exact redirects, confirmation and CSRF protection. |
| M07-D | IO01–05 deliver the [managed interoperability matrix](operations/protocol-interoperability.md), endpoint-specific metadata, forwarding isolation and local rate checks, and the [Config OP runner](operations/config-op.md). Password, implicit and hybrid stay disabled. Verify the actual deployment and run official plans before release. |

## Milestone 008 — Audit and configuration health (in progress)

Prerequisites: milestones 002–007. Every earlier security mutation already includes atomic audit intent; this milestone adds investigations, dashboards and operational rules.

| Task | Deliverable and acceptance |
| --- | --- |
| M08-A | Platform and administrator session audit search, bounded reports, restricted exports and opt-in private file delivery with recovery delivered. Queue diagnostics, alerts, recovery drills, read-only retention planning and handoff verification delivered. Independent signed snapshot verification delivered. Downstream forwarding rehearsed against a disposable receiver. Synthetic audit workloads measured on both providers. Reference capacity, production custody, real forwarding activation and retention enforcement remain open. |
| M08-B | Five on-demand checks, durable findings, resolution and leased scheduled evaluations with retirement cleanup implemented. Authorized dashboard, issue history, investigation links and interactive rerun implemented. |
| M08-C | Single-instance public issuer certificate inventory, staged and retiring roles and expiry alerts implemented. Operator activation, fleet reconciliation and release evidence remain open. |

## Milestone 009 — Production readiness (planned; certification dependency tracked)

Prerequisites: all R1 milestones above. These tasks verify completeness; testing, security, accessibility and operability accompany each earlier feature.

| Task | Deliverable and acceptance |
| --- | --- |
| M09-A | Complete React/Razor states, externalized English strings, responsive light/dark themes, reviewed visual snapshots, WCAG 2.2 AA/manual checks and timed primary journeys. |
| M09-B | Published containers/assets and production configuration, trusted proxies, least privilege, protected bootstrap, fresh/upgrade/rolling-restart tests, key rotation and both-provider backup/restore drills meeting RPO/RTO. |
| M09-C | Published reference dataset/hardware, 30-minute load tests, latency/error targets, five-second revocation under load, availability monitoring and capacity evidence. Harness timings are not product benchmarks. |
| M09-D | Complete applicable ASVS evidence and independent assessment; security regressions; actual conformance plans and version/configuration-bound Basic OP/Config OP submission package. Basic OP suite compatibility is externally blocked under A-001; Config OP is not blocked by that specific mismatch. |
| M09-E | [Engineering checks and remaining decisions](../specs/080-release-integrity/handoff.md). Complete deployment SBOM, signed provenance, notices/license decisions, vulnerability/incident procedures, retention/privacy/deletion decisions and protected evidence retention. |
| M09-F | [Engineering review and remaining decisions](../specs/081-release-convergence/handoff.md). Reconcile the full candidate after closing the open verification and external evidence gaps. |

## Milestone 010 — Extended parity (later release, outside R1)

M10-A: separately specify dynamic federation, arbitrary relying-party session propagation, overlapping shared secrets, distributed automatic signing-key management, reusable project templates and financial-grade profiles. Each needs its own acceptance and any material scope/security approval. Do not apply conventional R1 refresh assumptions to FAPI without profile-specific analysis.

## Complete PRD allocation

This table assigns every FR/NFR to planned work; it does not mark a whole product requirement complete merely because infrastructure exists.

| Requirement | Owning tasks | Current product status |
| --- | --- | --- |
| FR-01 applications | M04-A/E | Selected managed-profile lifecycle delivered through PR118/PR120/PR122/PR124/PR138/PR139: catalogue, create/edit, enablement, revocation, cloning and user-selected permanent retirement with retained history; broader profiles and manual/external acceptance remain open |
| FR-02 client profiles | M01-D, M02-B, M04-B/E, M07-A/B/D | Partial. The fixed pilot, managed confidential web profile (PR120), public native profile (PR143), public browser profile (PR146), confidential machine profile (PR149) and public device profile (PR152) are delivered. PR150 adds asymmetric authentication to the machine and confidential web profiles. PA01–05 add required PAR for shared-secret web registrations. |
| FR-03 credentials | M04-C/E, M07-A | Partial. PR120 delivers expiring one-time shared secrets and explicit replacement. PR150 delivers public-key registration, rotation and replay-resistant client authentication. Broader credential lifecycle work remains open. |
| FR-04 scopes/audiences/claims | M01-D, M03-A/B/C, M06-A/B | Approved managed-profile scope delivered in PR128/PR130/PR132/PR134: catalogue, assignment, current policy, explicit consent, finite email claims and UserInfo; broader profile/release gates remain open |
| FR-05 users | M05-A/B, M06-B/C, M09-E | Directory search, ordinary account creation, username/email edits, custom role assignment and removal, ordinary account disablement, sign-in unlock, recovery and configured claim assignment are accepted. [Controlled deletion](../specs/039-controlled-account-deletion/verification.md#hosted-acceptance) is accepted, including access cutoff, authority-loss recovery, retention and username reuse. [Post-restore review](operations/deletion-recovery.md) covers the permanent reservation and remaining dependencies. |
| FR-06 roles/permissions | M02-A/D, M05-A | Role discovery, creation, assignment and removal for ordinary users are accepted. Ordinary account claim assignment is accepted under FR-05. Issuer-confirmed permission removal and restoration are accepted for the three specialist roles. |
| FR-07 account/authenticator journeys | M01-D, M02-A, M05-B/C, M07-C | Pilot login and lockout, administrator TOTP enrollment and restricted recovery, ordinary account address confirmation, administrator-assisted and optional self-service password reset, and optional public registration are accepted. Ordinary TOTP, recovery codes and passkey management are accepted. Administrator passkeys are accepted. [Complete loss of proof](operations/credential-loss.md) has no support override. |
| FR-08 consent/grants | M06-A/C | Managed consent in [048](../specs/048-consent-policies/verification.md) extends PR134. PR124 covers application-wide grant revocation. Managed personal withdrawal is covered in [051](../specs/051-personal-access/verification.md). |
| FR-09 protocol | M01-D/E, M02-B/C, M03-C, M06-B, M07-A/B/C/D | Partial. Native pilot and managed code/S256, administrator login/logout, current-authority managed UserInfo, scoped machine client credentials and public device authorization with paced one-time redemption are delivered. PR150 adds signed machine and web client authentication. PA01–05 add mandatory PAR for selected managed clients. IN01–05 add authenticated introspection for managed API access. RV01–05 add managed token revocation. UI01–05 complete the approved managed UserInfo profile. LO01–05 add managed web logout. IO01–05 cover managed interoperability. Deployment and official conformance results remain open. |
| FR-10 access visibility/revocation | M06-C | Application jobs in PR124, personal and operator controls in [051](../specs/051-personal-access/verification.md) and managed subject jobs in [052](../specs/052-subject-revocation/verification.md). External logout remains separate. |
| FR-11 BFF/API protection | M02-A/B/C/D/E | Partial: B3 session flows and protected application/catalogue/assignment/grant operations delivered; refresh activation and remaining management resources stay open |
| FR-12 audit/logging | Every mutation, M08-A, M09-E | Partial: atomic audit accompanies implemented pilot/administrator/application/catalogue mutations; restricted Platform and administrator session investigation, sample diagnostics, export, private file delivery with retry and recovery, bounded queue diagnostics, alerts, retention planning and handoff verification delivered. Synthetic recovery, integrity and collector workloads measured. Retention enforcement, production forwarding and broader operational logging remain open |
| FR-13 rules/dashboard | M08-B | Five rules and persistent lifecycle implemented. Dashboard and atomic manual evaluation implemented in feature 071. |
| FR-14 federation | M05-D | [External login and linking for enrolled ordinary accounts](../specs/047-oidc-federation/verification.md). Dynamic providers remain outside R1. |
| FR-15 keys/inventory | M01-B/E, M08-C, M09-B | Public inventory and expiry visibility implemented. Packaged rollover and historical decryptor recovery exercised in isolation. Production rotation and recovery evidence pending. |
| FR-16 API/docs/contracts | M01-F, M04-D | Partial. PR136 delivered the Aspire client/API example. PR147 delivered protected, permission-filtered documentation for the current management resources. T007 records its hosted acceptance. Further resources follow their respective milestones. |
| FR-17 provider equivalence | M01-A, every affected feature, M09-B/F | Partial: implemented scope tested |
| FR-18 installation/recovery | M01-A/B/E, M02-A, M09-B/E | Packaged installation, upgrade, replacement, bootstrap and isolated restore exercised on both providers. Production operations remain open. |
| FR-19 UI/theme | M01-D, M02-E, every UI, M09-A | Partial. The shared design covers workspace, application, catalogue, scope assignment, grant and Razor journeys and the PR136 sample. Registration adds typed English text and profile controls. Remaining screens and manual checks stay open. |
| FR-20 later parity | M10-A | Outside R1 |
| FR-21 comprehensive tests | Every task, M09-F | [Candidate history and gaps](../specs/081-release-convergence/handoff.md) cover 163 selected mutation executions, permanent regressions and required follow-up. Product acceptance remains open. |
| FR-22 engineering | Every task, M01-G | Ongoing |
| FR-23 AI instructions | M01-A; evaluation per feature | Initial install/evaluation done; ongoing use |
| FR-24 Aspire | M01-A, M02-E, M05-D, M09-F | Partial: native disposable administrator UI and PR136 client/API example accepted on both providers; controlled mail and federation fixtures exercise account journeys. The actual Windows walkthrough remains open |
| FR-25 assurance | M01-C, M07-D, M09-D/E/F | [M09-D evidence checks](../specs/079-assurance-evidence/handoff.md) and [M09-E integrity checks](../specs/080-release-integrity/handoff.md) delivered. Official results and independent assessment remain open |
| NFR-01 security findings | M01-C, feature controls/reviews, M09-D/E | [Triage and retest checks](../specs/080-release-integrity/response.md) delivered. The [Scalar browser parser fix](../eng/contracts/README.md#selected-documentation-viewers) covers the selected protected viewer. Independent assessment remains pending. |
| NFR-02 equal providers | Every persistence/E2E task, M09-F | [Provider inventory](../specs/081-release-convergence/providers.md) reconciled. Complete scenario and observation mapping remains open. |
| NFR-03 reference workload | M08-A, M09-C | [Component measurements](../specs/068-audit-workloads/verification.md) and [full population](../specs/078-capacity-evidence/dataset.md) recorded. Admission blocks the reference workload. Verify separate retained quotas and sustained operation on each engine. |
| NFR-04 latency/error targets | M08-A, M09-C | [Short diagnostic timings and errors](../specs/078-capacity-evidence/findings.md#authenticated-traffic) recorded. The 30-minute reference run remains open. |
| NFR-05 five-second enforcement | M02-D, M06-C, M09-C | Two-instance checks cover application reads and [subject withdrawal at UserInfo](../specs/052-subject-revocation/verification.md) on both providers. [Short traffic checks](../specs/078-capacity-evidence/findings.md#authority-and-contention) cover revocation, disablement and permission removal. Other APIs and reference-load acceptance remain open. |
| NFR-06 RPO/RTO | M01-B/E, M09-B | [Timed native restore and reconciliation drills](../specs/077-release-packaging/verification.md) cover isolated copies. Production objectives remain unverified. |
| NFR-07 availability | M09-B/C/E | [Monthly budget and gap controls](../specs/078-capacity-evidence/quickstart.md#account-for-monthly-service-availability) available. Deployment and monitoring evidence required. |
| NFR-08 no secret leakage | Every feature, M02, M04-C/E, M09-D/E/F | Scoped evidence exists |
| NFR-09 usability/accessibility | Every UI, M09-A | Partial. Workspace, sign-in and application creation have keyboard and browser checks. The [timing exercise](../specs/074-application-readiness/timing.md) awaits trained participants and qualified accessibility review remains open. |
| NFR-10 retention | M08-A/B, M09-E | Partial. Audit dry run, [schedule review](../specs/080-release-integrity/retention.md) and [custody checks](../specs/080-release-integrity/custody.md) delivered. Deployment policy approval, actual holds, enforcement and operational log retention remain open. |
| NFR-11 traceability/coverage | Every task, M01-C, M09-F | [All 39 requirements](../specs/081-release-convergence/requirements.md) allocated. [Coverage boundaries](../specs/081-release-convergence/coverage.md), decision and assertion review remain open. |
| NFR-12 visual/browser regression | Feature/nightly gates, M09-A/F | T027 and PR #12 established the pilot baselines. Workspace, sign-in and [creation reflow](../specs/074-application-readiness/presentation.md) have automated checks. Visual approval, intermittent failures and wider release coverage remain open. |
| NFR-13 independent assurance | M01-C, M07-D, M09-D | Independent assessment pending. Basic OP compatibility remains externally blocked under A-001. |
| NFR-14 reproducibility/contracts | M01-A/F, M02-E, M04-D, M09-E/F | [Build provenance](../specs/080-release-integrity/provenance.md) and inventory checks delivered. Deployment verification remains open. |

## Acceptance applied to every future feature

Use Features inside each affected project; preserve library-owned protocol/Identity behavior. Each Spec Kit task list must cover positive/deny/boundary/expiry/replay/concurrency/cancellation/dependency-failure cases at the meaningful boundary, relevant real browsers and both databases, exact contract changes, atomic audit, shared accessible theme, telemetry/runbooks, permanent defect regressions and independent reviewers. Keep the per-module coverage floors and strict no-skips evidence gate. React→BFF→API→STS E2E may not substitute a fake authentication shortcut.

Follow the [quality policy](engineering/code-quality.md), static-analysis checks and squash-merge convention. Update this register and the feature verification record when acceptance changes. A checked task requires recorded evidence; an open PR is not a merged change.

## External decisions and release gates

[A-001](amendments/A-001-certification-sequencing.md) permits implementation while Basic OP/mandatory-PKCE suite compatibility remains unresolved. It does not permit PKCE exemptions or skipped-as-passed results, and Basic OP/Config OP certification remains a public-release gate. Independent assessment, organizational ISO/SOC evidence and deployment-specific privacy/legal decisions require their qualified owners. Production deployment, Foundation communication/submission, fees and external declarations require separate authorization. No Duende migration is planned.

Engineering update (12 October 2026): [PR #23](https://github.com/mosesparadise/OpenIdentityAdmin/pull/23) squash-merged validated appsettings-backed OpenAPI metadata/viewer labels and encoding regressions. All 34 final CI jobs passed; 1,327 ordinary cases, three contract browsers and all nine coverage gates passed, with the restore-only retry recorded in feature 009 verification. Feature 009 T010–T012 are complete; legacy retrofit T013–T016 remains separate. The merged T016 design checkpoint adds no working MFA journeys.

T022 verification (12 October 2026): implementation head `4ea212d` passed all 34 CI jobs, 1,358 ordinary .NET cases and all nine coverage gates. PR #25 was normally squash-merged as `f9a5156`; this documentation-only follow-up records its acceptance. Shared protection is independent of the pilot; administrator tickets/issuance remain rejected until authoritative sessions are implemented. No working MFA journey or management access is claimed.

T023 verification (12 October 2026): PR #27 was normally squash-merged as `824220b`. Exact head `e356090` passed [all 36 CI jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/38291036878), 1,460 ordinary .NET cases, 25 required coverage inputs and all nine module floors. Both providers executed 51 Factors and 45 unchanged Bootstrap cases in isolated invocations. [Storage verification](../specs/008-administrator-foundation/verification.md#t023-factor-storage--12-october-2026) records accepted reviews, corrections and limits. T024 is next; administrator login, MFA pages, recovery journeys and sessions remain unavailable until later packet acceptance.

T026 verification (13 October 2026): [PR #31](https://github.com/mosesparadise/OpenIdentityAdmin/pull/31) was normally squash-merged as `c10f9d2` after head `14cd9e8` passed [full CI](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/38325799594): all 58 jobs, 1,802 required nonmutation .NET cases with no skips, 45 mandatory coverage inputs and every module floor. Both providers passed 18 Recovery and 21 Security cases, all three browser engines executed 7 Accounts and 5 Security cases per provider, and all seven issuer plus six administrator behavioral mutants were killed per provider with original/restored controls. [Recovery/security verification](../specs/008-administrator-foundation/verification.md#t026--restricted-recovery-and-account-security--13-october-2026-bst) records reviews, fixes and limits. Next: complete feature 008 T027–T029 acceptance reconciliation; T017/T018 remain open until that evidence closes. Then T019–T021 implement current-permission/last-administrator governance. M02-B–D, React/BFF, human assessments and external release gates remain separate.

T027 verification (13 October 2026 UTC): [PR #33](https://github.com/mosesparadise/OpenIdentityAdmin/pull/33) squash `ab8b62d` passed all 58 exact-head CI jobs, 1,802 required nonmutation .NET cases, 45 coverage inputs and every module floor. Shared catalogue preflight and TRX bindings now reject the demonstrated malformed evidence. [T028 evidence work](../specs/008-administrator-foundation/mfa-evidence.md) adds native concurrency/clock edges, actual process failure/restart, cleanup/state races and native clipboard acceptance. It remains in progress; human password-manager and screen-reader results are not claimed.

T028 automated verification (13 October 2026): PR #34 was normally squash-merged as `fafc98d`. Exact head `d4e2a1a` passed all 58 jobs in run `38334770309`, 1,868 ordinary .NET cases, both-provider/all-engine evidence, eight administrator mutations per provider, all 45 coverage inputs and nine floors. The preceding failed/cancelled attempt remains recorded in [MFA evidence](../specs/008-administrator-foundation/mfa-evidence.md). T029's [operations runbook](operations/administrator-accounts.md), [manual assessment](operations/administrator-manual-assessment.md) and [unexecuted results template](operations/administrator-manual-results-template.md) make the remaining handoff visible. Human observations, T019–T021 governance enforcement, M02-B–D API/BFF/UI, legacy engineering debt, M01-F vendor activation and external assurance/certification are still pending.


**T020/T021 implementation checkpoint (13 October 2026):** the approved internal governance service, additive provider migrations and three governance test partitions are implemented locally. Final same-path discovery preserves all510 prior native IDs, display names, type signatures and traits and adds382, giving892 in total:191 governance additions per provider (Policy74, Commands68, Failures49). All191 PostgreSQL governance cases pass across Policy74, Commands68 and Failures49, along with four production route-inventory controls and ordinary unit431. Static analysis including seeded controls passes; nine legacy quality allowances are retired without new exceptions. The ten driver rows/provider comprise eight transport and two real-process controls without database access; they establish owned process-group cleanup, not arbitrary process-fork containment. T020/T021 remains incomplete: exact-head full CI, SQL Server, browser, mutation, coverage and normal PR review/squash remain required. No management API, BFF or React access is activated; A-004 and every historical/human release blocker remain unchanged.


**Historical engineering cleanup (14 October 2026, Europe/London):** feature 009 T020 retires the expiring witness-test CQ004 exception through a behavior-preserving fixture extraction. Source and independent review are in progress; focused both-provider mutation evidence and exact-head full CI remain required before delivery. [Scope and evidence](../specs/009-engineering-standards/witness-refactor.md). The wider T015 retrofit, six historical findings, all 48 human rows and activation/public-release gates remain open.

**Active T005–T009 batch (18 October 2026):** PR #66 remains draft/unmerged. Native PAR source `bc35b905` passed 858 units but failed form extraction on both providers; the reviewed reader correction and 28-case/provider real administrator admission partition await new hosted evidence. All 1,021 prior administrator discovery identities are preserved; coverage obligations increase to 50 without changing 15 floors or deadlines. [Current evidence and remaining integration](../specs/011-administrator-issuer-client/native-consumption-implementation.md). None of T005–T009 or B2 is complete.

**Admission execution (18 October 2026):** source `563cdbc` passes all 28 new real admission cases on each provider and 861 units. The service evidence covers current authority and same-transaction drift/rollback; authorize/exchange and coherent B2 remain open. Both native foundation Platform cases still fail at publication-permit validation. The PAR fixture correction omits an invalid RFC 8707 indicator while retaining the approved `identity-admin-api` scope resource/audience. [Bound evidence and limits](../specs/011-administrator-issuer-client/native-consumption-implementation.md).


**18 October 2026 shared-host continuation (T005–T009):** [verified account source a5a0f463](../specs/011-administrator-issuer-client/account-issuance-implementation.md#verified-account-checkpoint--18-october-2026) passes all 65 hosted jobs. The [shared server composition](../specs/011-administrator-issuer-client/shared-host-implementation.md) adds separately enabled administrator protocol, preserved pilot transport, startup/deadline controls and both-provider combined-flow obligations. Local Host 896/896 passes; new hosted verification is pending. This closes no B2 task or human/release gate; native error and complete native-client acceptance remain required.
