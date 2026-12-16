# Documentation approval

**Ordinary application refresh (16 December 2026).** The owner accepted the [A-012 recommendation](amendments/A-012-ordinary-refresh.md) presented with [PR #227](https://github.com/mosesparadise/OpenIdentityAdmin/pull/227). This approves internal implementation of reviewed confidential web clients, separate offline consent, personal withdrawal, fixed expiry, rotation and family revocation on reuse. Preserve existing sign-in eligibility and the eight-hour maximum for eligible administrators. [Implementation tasks](../specs/050-ordinary-refresh/tasks.md) track the prerequisites for activation. No production rollout or new account eligibility is authorized.

**Managed consent trust (15 December 2026).** The owner accepted [A-011](amendments/A-011-managed-consent-trust.md) after reviewing the recommendation accompanying PR #221. This authorizes internal development of a dedicated PlatformAdministrator permission with recent MFA, reviewed first-party sign-in and subject-specific external preapproval, limited to `openid` on eligible confidential web registrations. Keep explicit consent for email and API access. [Delivery and verification tasks](../specs/049-consent-trust/tasks.md). No production designation or deployment is authorized.

**Administrator passkeys (13 December 2026).** The owner accepted the recommendation to proceed with [administrator passkey enrollment, sign-in and secure replacement](../specs/045-administrator-passkeys/spec.md) while preserving privileged MFA. The approved PRD permits a registered passkey or password plus TOTP. Each explicit application sign-in continues to require a new verification.

**Ordinary passkeys (12 December 2026).** The owner selected the next three journeys and confirmed the [authenticator prerequisite](../specs/044-ordinary-passkeys/spec.md). An ordinary owner first enrolls an authenticator app. After passkey enrollment, device verification with the passkey can sign in without a password.

**Self-service password reset (12 December 2026).** The owner approved [optional public initiation](../specs/042-self-service-password-reset/spec.md) with the username and a confirmed email address held by no other account. Operators must opt in separately. Shared addresses retain administrator-assisted recovery. The existing successful-reset revocation policy remains in force.

**Optional public registration (12 December 2026).** The owner accepted the recommendation to require an unused email address for public registration. Registration is disabled by default. The mailbox holder chooses credentials after receiving a single-use proof. Administrators may continue to manage shared addresses. [Registration policy](../specs/041-optional-public-registration/spec.md)

**Additional frozen migration fixture advisory (12 December 2026).** The owner approved [GHSA-fq9x-gv3c-8fxr](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr) only for Microsoft.Extensions.Identity.Core 10.0.12 in the isolated producer at `38eb41e06d40b6addbe57e3af839f912645e6dea`. The affected Unicode normalization can cause denial of service. The fixture uses fixed synthetic names with disposable databases and preserves the historical dependency graph. The active project uses patched 10.0.16. This addition takes effect on 12 December 2026 and expires with the original exception at 00:00 UTC on 9 January 2027. All other audit requirements below remain in force.

**Frozen migration fixture advisory exception (10 December 2026).** The owner accepted a 30-day exception for the isolated provider-compatibility producer at `38eb41e06d40b6addbe57e3af839f912645e6dea`. Through 8 January 2027 UTC, it may use Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.12 and Microsoft.Extensions.Identity.Core 10.0.12 with GHSA-47j5-f64q-w7xc, and Microsoft.Bcl.Cryptography 10.0.2 with GHSA-jhxf-6qff-p2jg. Audit the locked graph afresh on every preparation. Each other finding blocks the build. The exception expires at 00:00 UTC on 9 January 2027. The active application and release dependency gates continue to require zero known vulnerabilities. [Identity advisory](https://github.com/advisories/GHSA-47j5-f64q-w7xc) · [Cryptography advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)

**Managed client profile batch (21 November 2026).** The user requested the next
three roadmap items after the feature025 lifecycle delivery and confirmed the
recommendation. M04-B, M04-C and M04-D are selected for internal development
under v0.2. The initial native callback policy is claimed HTTPS. The
[feature plan](../specs/026-managed-client-profiles/plan.md) records the protocol,
authorization and release-evidence dependencies.

**Controlled account deletion (10 December 2026).** The requesting owner accepted permanent closure of ordinary accounts, removal of the live profile and credentials, retention of the opaque subject and sanitized audit, and username reuse after cleanup. The owner also approved a dedicated deletion grant initially held by PlatformAdministrator, with recent MFA for execution. The decision applies to product development. [Approved specification](../specs/039-controlled-account-deletion/spec.md)

**Application lifecycle continuation (14 November 2026):** the user instructed “Please proceed with the
next item in the roadmap” after feature024 delivery and explicitly selected “Permanent
retirement with history retained” for M04-A Delete application. This authorizes feature025
clone and permanent retirement as separately reviewed implementation increments under the
existing v0.2 approval and normal exact-head checks/squash workflow. The selected deletion
behavior stops issuance, revokes grants, hides the normal entry, retains history and reserves
the client ID; it does not authorize physical purge or a new retention policy. The concrete
[specification](../specs/025-application-clone-retirement/spec.md) and
[plan](../specs/025-application-clone-retirement/plan.md) record current permissions, fresh
MFA, atomicity, recovery and verification obligations. No production activation, refresh,
external declaration or historical diagnostic extension is authorized. Existing manual,
Firefox/A-009, historical findings and public-release gates remain open.

**Sample integration continuation (14 November 2026):** the user replied “Please
proceed” after the recommended manual administrator UI registration/protected local
sample setup and offline JWT sample-API validation were presented. This continues
[feature024](../specs/024-aspire-sample-client-api/spec.md) under M04-D, including its
native client/session protection, ordinary Aspire integration, required tests and
reviewed squash delivery. The sample API documents expiry-based revocation limits;
UserInfo separately demonstrates current state. Managed issuer-assisted logout,
refresh/machine activation, production and existing external gates remain separate.

**Catalogue UI batch selection (7 November 2026):** the user selected “T005–T007,
including T004 prerequisites” for the next three tasks. Complete catalogue reads and
durable deletion, then the Admin API, BFF and Scopes/Audiences UI with their required
provider/browser tests and dependencies. Existing M03-B/C authorization remains;
this batch does not declare assignment or consented issuance/UserInfo complete.

**Scope/audience catalogue selection (7 November 2026):** the user selected
“M03-A–M03-C: scope and audience catalogue”, including its UI, dependencies and
tests, after feature022 delivery. This authorizes [feature023](../specs/023-scope-audience-catalogue/spec.md):
real scope/audience management, explicit claim policy, application scope assignment,
consented native token issuance and UserInfo, both-provider/browser verification,
independent review and ordinary reviewed squash delivery. The user additionally
selected “Allow consented email and email_verified”: those claims may come only
from the current Identity account after explicit consent. Username, administrator
roles/permissions and arbitrary user claims are excluded. Existing code-only
applications remain unchanged until explicitly assigned additional scopes.
Refresh and machine-grant activation, all six historical findings and existing
human/Windows/Firefox/A-009/vendor/production/public-release gates remain separate.

**Pilot replay acceptance selection (7 November 2026):** the user selected
“T008, SQL Server validation, and T009” for the three-item batch in
[feature022](../specs/022-pilot-replay-serialization/tasks.md). This continues the
approved LIFE-003/006 correction, including its required provider tests, unchanged
full verification gates, independent review and T009's normal reviewed squash
delivery. Targeted hosted SQL observation and observer-conformance controls are
verification dependencies, not production experiments or a renewal of historical
diagnostic approvals. Production, refresh activation, all six historical findings
and existing manual/public-release gates remain unchanged.

**Application grant-revocation scope selection (5 November 2026):** the user selected
“Continue under recorded approval; recheck account and permission” and then “Follow your
recommendation” to require the application to remain disabled until revocation succeeds.
This authorizes [feature021](../specs/021-application-grant-revocation/spec.md), its durable
job/approval/progress/audit storage, current batch authority, explicit recovery, API/BFF/UI,
ordinary Aspire worker integration, both-provider migrations and required verification,
and normal reviewed squash delivery once exact-head checks pass. Completion does not
re-enable automatically. Existing offline-token/external-session limits and all historical,
manual, production and public-release gates remain unchanged.


**Application lifecycle scope selection (5 November 2026):** the user selected “Stop new issuance; add grant revocation separately” for [feature020](../specs/020-application-lifecycle/spec.md). This authorizes the reviewed disable/re-enable slice, its required issuer enforcement, atomic state/version/audit, UI/contracts, both-provider migrations and verification, and normal reviewed squash delivery. Bulk grant revocation remains a separate follow-on; no existing offline token/session or historical/manual/release gate is waived.

**Application editor scope selection (29 October 2026):** the user answered “all recommended” to feature 019’s three questions: confidential web authorization code/PKCE with a generated one-time shared secret; OpenID-only stable-subject sign-in with explicit consent; existing administrator accounts with fresh password/MFA and no administrator claims. This authorizes the selected usable create/edit journey and its required issuer/authentication/consent, write/audit/concurrency, contract/UI, provider/browser verification and reviewed squash dependencies. Ordinary API catalogue, other client profiles, ordinary-user onboarding, refresh activation and all existing external gates remain separate. The earlier pending-choice checkpoint below is superseded.

**Application creation/editing continuation (29 October 2026):** after PRs #118/#119 delivered the protected application list, the user requested “Please proceed with the next item.” This continues the already approved creation/editing sequence and its required dependencies, verification and normal reviewed squash. [Feature 019](../specs/019-application-editor/spec.md) is a planning checkpoint with pending initial profile/credential, scope and sign-in-user choices; this record does not accept proposed answers or claim implementation. Existing production, external release, refresh and historical/human gates remain unchanged.

**Protected application list continuation (29 October 2026):** after delivery of PRs #116/#117, the user requested “Please proceed with the next item.” This continues the already approved visible-first sequence with [feature 018](../specs/018-application-list/spec.md), including protected server-side access-token retention, independent Admin API current authorization, real application-list UI and required native Aspire/provider/browser verification. Refresh activation, creation/editing, production and external releases remain separate; no existing gate is waived.

**Visible-product sequencing authorization (29 October 2026):** the user approved the recommendation to prioritize a runnable React shell using existing BFF sessions, followed by a protected application list and application creation/editing. [Feature 017](../specs/017-administrator-ui/spec.md) implements the first visible slice before further dormant refresh work. Existing code-only sessions may expire and require fresh sign-in; no refresh activation or API authorization bypass is authorized. The existing frontend project hierarchy and approved React/design stack apply. Required tests, independent review and normal squash delivery remain authorized; all historical/human/production/public-release gates remain open.

**Compatibility implementation decision (28 October 2026):** stable package updates retain Playwright1.63.0 because the latest1.64.1 ships a confirmed WebKit CSP regression. The [bounded decision/evidence](../specs/015-aspire-local-entry/dependencies.md#playwright-compatibility-exception--28-october-2026) preserves every CSP/browser obligation and the other upgrades. This is the stated recommended latest-compatible implementation choice after an optional preference question, not a claim of additional user approval or a new test waiver.

**SDK/package upgrade authorization (27 October 2026):** the user additionally requested **“upgrade the .NET SDK to 10.x instead of pinning to a specific version”** and **“update all packages to the latest version.”** Stable .NET 10 major-line roll-forward and current stable package updates are authorized with compatibility/security review and required verification. Lock files remain exact; frozen historical provider-compatibility producers remain evidence of the old implementation. The optional compatibility question was presented; implementation uses the stated recommended latest-compatible choices (Microsoft.OpenApi2.13.0 and TypeScript5.9.3) while preserving scope. This is an implementation choice, not a claim of additional user approval. Latest3.11.0/7.0.2 conflict with the current latest supported stack/generator; no incompatible restore override is used.

**Aspire local entry correction (27 October 2026):** the user stated **“I want to be able to run the project via Aspire without any custom PowerShell scripting.”** This authorizes [feature 015](../specs/015-aspire-local-entry/spec.md): native AppHost launch and dashboard initialization, replacing the feature 014 PowerShell entry points while preserving the selected Windows Docker Desktop, disposable-state, real enrollment/MFA, provider, protection and release boundaries. Normal required verification and reviewed squash delivery remain authorized. No production or historical gate changes.

**Local demo authorization (26 October 2026):** after the recommendation to make the accepted B3 flows runnable locally before M02-C, the user requested **“Please proceed with the next item”** and selected **“Windows Only (with Docker Desktop)”** and **“Disposable per run (recommended for this initial demo)”**. This authorizes [feature 014](../specs/014-local-b3-demo/spec.md): explicit Development-only local activation, disposable Linux containers controlled from Windows, existing account bootstrap/enrollment and B3 sign-in/logout, with required verification and normal reviewed delivery. It does not authorize production activation or change authentication, filesystem, TLS or release gates. This is new bounded local-development authority, not renewal of an expired diagnostic approval.

**Approved B3 form-policy correction (26 October 2026):** the user replied **“Approved”** to the recommendation to implement [A-010](amendments/A-010-b3-native-form-policy.md), complete required verification and independent review, and squash PR #97 only when checks pass. This authorizes the scoped form-document referrer/CSP changes while preserving exact Origin, native antiforgery and every authentication/transaction guard. Production/public-release authority and all historical/human gates remain unchanged.

**Current roadmap continuation (22 October 2026):** the user explicitly requested actual roadmap implementation with Playwright/Firefox blockers documented and bypassed. [A-009](amendments/A-009-roadmap-browser-deferral.md) records this new authority, superseding the pre-B3 Firefox sequencing hold while preserving concrete authentication/transaction requirements and external acceptance gates. Continue feature 013 implementation; do not restart diagnostic-only loops.

**Current provider continuation (15 October 2026):** the user approved project-level relational EF Core providers, migration of both existing implementations with databases/history preserved, and reusable conformance tests. [A-008](amendments/A-008-database-provider-plugins.md) records this authority; [feature 012](../specs/012-database-provider-plugins/spec.md) governs implementation before resuming feature 011 T005. All existing external gates remain open.

**Current continuation (15 October 2026):** the user explicitly requested roadmap implementation and exclusion of Firefox testing for the initial phase. [A-007](amendments/A-007-initial-phase-browser-scope.md) records the approved scope through internal B2 development, the unchanged non-Firefox gates and mandatory restoration before B3 implementation/activation/release. This supersedes the Firefox-only delivery hold for PR #56 after all amended exact-head checks pass. All six findings, 48 human rows and release blockers remain open. No expired diagnostic approval is renewed.

**Current engineering continuation (14 October 2026, Europe/London):** after PR #48 and its delivery record in PR #49 were squash-merged, the user instructed **“Proceed with your recommendation”** to resolve the witness-test size exception before its 15 October expiry. Feature 009 T020 is the bounded T015 cleanup, with unchanged native behavior, focused verification, all required exact-head CI, independent review and normal squash delivery. [Scope and evidence](../specs/009-engineering-standards/witness-refactor.md). All six historical findings and human/activation/public-release gates remain open; A-004 stays expired and A-005/A-006 concluded.

**Historical correction request (13 October 2026):** the user asked to review PR48 requirements and squash if everything checks out, then explicitly asked **“Can you fix the failures?”** This authorized the reviewed failure corrections and their necessary focused/full verification; conditional squash remained subject to every required exact-head check and review. [Correction scope and evidence](../specs/008-administrator-foundation/governance-failure-corrections.md). A-004 remained expired and A-005/A-006 concluded. All six historical findings and human/public-release blockers remained open. PR48 was draft/unmerged at this checkpoint; [final internal delivery](../specs/008-administrator-foundation/governance-delivery.md) supersedes that state. No production activation or external release was authorized.

The notices below retain their historical checkpoints; their environment and execution states are not the current correction status.

**Latest registry investigation (13 October 2026):** registry/manifest requests succeed, but observed layer-download hosts `westcentralus.data.mcr.microsoft.com` and `centralus.data.mcr.microsoft.com` receive proxy CONNECT 403 and are absent from the enforced allowlist. [Evidence and exact configuration handoff](../specs/008-administrator-foundation/sql-diagnostic-readiness.md#registry-access-investigation--13-october-2026). No policy change, image pull or SQL execution occurred; all delivery and release blockers remain open.

**Latest user-requested retry (13 October 2026):** after “Try again,” one additional pinned-image acquisition failed after 10.240 seconds with `forbidden-response-text`; the image remains absent. No SQL experiment ran. [Separate retry evidence](../specs/008-administrator-foundation/sql-diagnostic-readiness.md#user-requested-retry--13-october-2026). PR48, all six findings and acceptance/public-release blockers remain open.

**Current A-006 disposition (13 October 2026):** approved bounded preparation is complete; the one permitted pinned SQL image acquisition failed with the `forbidden-response-text` category, and the image remains absent. No SQL ordinary or mutant experiment ran. [Reviewed disposition](../specs/008-administrator-foundation/sql-diagnostic-readiness.md) records tooling, seeded controls and limits. A-006 concludes with publication; no retry, production correction, full CI or merge is authorized. PR48 remains draft/unmerged, all six findings and human/public-release blockers open.

**Historical A-005 disposition:** [A-005 execution](../specs/008-administrator-foundation/governance-diagnostics.md) has concluded: PostgreSQL2/2 passed; SQL ordinary2/2 and mutant1/1 failed with no retained post-Setup observations. The pinned SQL image is absent locally; causation remains unproven. A-005 authorizes no further execution. [A-006 SQL readiness diagnostics](amendments/A-006-sql-diagnostic-readiness.md) was proposed at that checkpoint and subsequently approved; see the current disposition above. PR48 remains draft/unmerged, T020/T021 halted, all six findings and human/public-release blockers open.

**Historical A-005 diagnostic approval (13 October 2026; now concluded):** the user approved [bounded governance diagnostics](amendments/A-005-governance-diagnostics.md). PR #48 remains unmerged, A-004 remains expired, and all acceptance/public-release blockers remain open. That approval authorized only safe diagnostic instrumentation, seeded controls and the specified focused experiments; those experiments are now finished.

**A-004 expired on 13 October 2026:** PR48 required SQL governance mutation evidence was incomplete. T020/T021 delivery is halted and PR48 must not merge. See the [verification record](../specs/008-administrator-foundation/governance-verification.md) and [approved diagnostic-only A-005](amendments/A-005-governance-diagnostics.md), which permits only its bounded investigation. All historical and human/public-release blockers remain open.

On 13 October 2026 (Europe/London), the requesting user explicitly approved [A-004](amendments/A-004-governance-sequencing.md): **“I approve A-004: implement T020/T021 under its documented conditions, retaining all four findings and outstanding human acceptance as acceptance/public-release blockers.”** This authorizes only feature 008's internal governance work, with pre-code inventory/review, full exact-head verification and normal squash. It expires at final T020/T021 delivery, matching recurrence or scope expansion under the amendment's conditions. Worker, Firefox, certificate-evidence and mutation-verifier findings and human/release acceptance remain unresolved. API/BFF/React activation and production release are not authorized by this exception.

On 13 October 2026 (Europe/London), the requesting user approved [A-003](amendments/A-003-startup-investigation-sequencing.md) by stating **“Proceed with your recommendation”** in direct response to the recommendation to squash PR #35 under that amendment. The exception permits only that normal squash after exact-final-head checks and review; it expires at merge or recurrence. ADM-OPS-01 remains unresolved and acceptance/public-release-blocking. No later implementation, unexecuted human assessment, deployment or external declaration is authorized through this exception. PR #35 records the final checks and merge state.

Current delivery note: the A-002 sequencing exception remains expired. Its reproduced theme finding now has an [accepted corrected-source disposition](../specs/004-first-party-login/verification.md#completed-corrected-source-acceptance-and-disposition); final documentation-head checks and squash delivery are recorded on PR #11. The approval and recurrence entries below preserve their historical scope.

On 10 October 2026, the requesting user stated: **“Version 0.2 is approved.”**

This approves the complete ten-document v0.2 package and its AI skills/subagents, without amendments, and authorizes implementation through GitHub Spec Kit. The archive checksum is `25b113118d0430d44749513f5bef606e787a7f3e1e61c4d9c77937a0bc9acbe5`. The documents under approved-v0.2 preserve the original snapshot wording; this record supersedes their awaiting-approval status.

Production deployment, external certification publication/payment and legal declarations remain separately authorized actions. The mandatory-PKCE/Basic OP compatibility gate is not waived.

Amendment A-001 was approved on 2026-10-10: implementation proceeds with mandatory PKCE; Basic OP suite compatibility is tracked separately and remains a public-release certification dependency. Target repository: https://github.com/mosesparadise/OpenIdentityAdmin.

Amendment [A-002](amendments/A-002-browser-investigation-sequencing.md) was approved on 2026-10-11: **“I approve A-002: merge PR #10 and complete T028 under the documented conditions, keeping T027 unresolved and release-blocking.”** This permits the reviewed PR #10 squash merge after exact-head gates and T028 through its own reviewed squash merge. It expires immediately after T028 merges or on recurrence of the contrast finding, whichever occurs first. T027 remains incomplete and release-blocking; no existing test, coverage floor, deadline, external gate or certification criterion is waived.

A-002 delivery references: [PR #10](https://github.com/mosesparadise/OpenIdentityAdmin/pull/10) squash-merged as `3310d4b`; [PR #11](https://github.com/mosesparadise/OpenIdentityAdmin/pull/11) delivers T028 and records its exact-final-head checks and squash status. The exception is exhausted immediately when PR #11 merges. T027 remains unresolved and release-blocking; proceeding to any subsequent task requires its evidence-based disposition or a separate explicit extension.

**A-002 expired on recurrence before T028 merged.** SQL Server/WebKit reproduced the contrast finding on PR #11 head `7b6b936` in [run 38129076793](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/38129076793). PR #10 remains merged; PR #11/T028 acceptance and merge are blocked. The [captured evidence and investigation limits](../specs/004-first-party-login/verification.md#a-002-expiry-and-captured-contrast-recurrence) retain T027 as unresolved and release-blocking. No later progression occurs under this expired exception.


On 11 October 2026, the authorized investigation reproduced the theme inheritance defect, tested the exact selector intervention against a failing original, and verified the corrected canonical stylesheet with permanent regressions. Source `7dc6086` passed all 17 checks/793 ordinary cases with zero failures/skips in [run 38139630540](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/38139630540), plus the focused regression, both mutation jobs and all coverage floors. This satisfies A-002's existing reproduced-defect closure criteria; it is not a new approval or renewed sequencing exception. T027/T028 source acceptance is complete, subject to the same exact-final-documentation-head checks before the authorized PR #11 squash merge. T030/T029, full pilot/manual/external acceptance and production/public release requirements remain open.

**Ordinary issuer account session (10 December 2026).** The requesting owner approved the proposed first-party account session for existing eligible ordinary password holders. The fixed lifetime is 15 minutes from sign-in. Confirmed sign-out ends only the current browser session. Recovery actions require fresh password proof. [Approved session policy](../specs/040-ordinary-issuer-session/spec.md)
