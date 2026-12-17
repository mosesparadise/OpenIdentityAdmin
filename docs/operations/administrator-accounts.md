# Administrator accounts: operation and recovery

This runbook covers local administrator enrollment, password and authenticator login, restricted recovery, security actions and logout for controlled evaluation. For other sign-in options and incident handling, see [administrator passkeys](../../specs/045-administrator-passkeys/verification.md) and [credential loss](credential-loss.md). Production deployment and certification require separate approval. See the [roadmap](../roadmap.md), [feature tasks](../../specs/008-administrator-foundation/tasks.md) and [automated MFA evidence](../../specs/008-administrator-foundation/mfa-evidence.md).

## Start a controlled Windows/WSL2 evaluation

Use new synthetic identities, a disposable authenticator profile and an isolated password-manager vault. The current private-file credential adapter runs on Linux; on Windows run .NET, Docker integration and Aspire within WSL2. Follow the [WSL2 prerequisites](first-party-pilot.md#windows-with-wsl2) for the pinned SDK, Docker and HTTPS. Windows browser trust and Linux process trust are separate. Trust only the intended public development certificate; never bypass certificate errors or copy an issuer private PFX into the browser trust store.

1. Restore/build the pinned repository with `dotnet restore --locked-mode` and `dotnet build IdentityPlatform.slnx --no-restore`.
2. Privately configure `Database__Provider=PostgreSql` or `SqlServer`, `Identity__AdministratorAccounts__Enabled=true` and `Pilot__Enabled=false`. Supply the complete [issuer-protection configuration](issuer-protection.md), including distinct signing, encryption and wrapping keys and a private Linux key-ring directory. Use protected configuration; do not put secrets in shell arguments, history, checked-in settings or recordings.
3. Run `dotnet run --project src/aspire/IdentityPlatform.AppHost --no-build` in WSL2. AppHost supplies the actual canonical HTTPS issuer and secret resource configuration. Wait for the ordinary Migrator schema upgrade to complete and the `auth` resource to become healthy.
4. In another WSL2 terminal, privately configure the same live platform database's runtime connection and invoke the explicit [administrator bootstrap procedure](../../specs/008-administrator-foundation/quickstart.md#invoke-separately-from-schema-upgrade). Retain its operation ID before submission. Bootstrap is not automatic; it creates one disabled, enrollment-pending account and permanently consumes its receipt. A pilot account cannot substitute for this account.
5. Open the `auth` resource's HTTPS endpoint from the authenticated Aspire dashboard, then `/account/administrator/enrollment`. The dashboard URL is not the issuer URL. These local account journeys need no OAuth relying party.

Aspire's default database containers are disposable and are removed on shutdown. This is not durable account hosting. Do not assume retained credential files can restore a deleted database. Repeat the controlled assessment on the other provider using a separately provisioned synthetic environment.

## Feature activation

Both switches default to false. Complete issuer protection and current schemas are required for either enabled account family.

| Pilot enabled | Administrator accounts enabled | Available behavior |
| --- | --- | --- |
| false | false | Foundation/protection profile: health endpoints; no login journey. |
| true | false | Development-only pilot login and its bounded OIDC flow. |
| false | true | Administrator enrollment/MFA/recovery/security pages; no pilot OIDC flow. |
| true | true | Both isolated account families; pilot still requires Development and its explicit bootstrap/client setup. |

An administrator session grants local account-status/security access. It does not authorize Admin API/BFF, documentation routes or OAuth requests. A password-only interaction and recovery-code redemption do not grant a full account session. Enabling accounts neither creates an administrator nor reopens bootstrap.

## Supported journeys

| Journey | Procedure and security boundary |
| --- | --- |
| Enrollment | Submit bootstrap username/password at `/account/administrator/enrollment`. Add the displayed setup key manually to a TOTP authenticator; no QR workflow is implemented. Confirm a current six-digit code, preserving leading zeroes. Save all ten single-use recovery codes from the successful response, then use **I have saved my codes**. |
| Ordinary login | Start at `/account/administrator/login`; submit password, then TOTP through its bound `/account/administrator/mfa` continuation. Never construct or share an interaction URL as a substitute for the browser binding. |
| Restricted recovery | Have the replacement app ready. Choose **Use a recovery code**, submit the password and one unused recovery code. Finish within five minutes of password verification. Redemption revokes old sessions and permits only replacement setup. Confirm the new authenticator to obtain a session and new codes. The old factor cannot restore full authority while recovery is required. |
| Voluntary replacement | From account status, choose **Replace authenticator**, supply fresh password and unused current TOTP, then prove the new key. Until completion the old factor remains usable. Completion revokes old sessions and replaces recovery codes. |
| Code regeneration | From account status, provide fresh password and unused current TOTP. Save the ten new codes immediately. Old codes and local sessions are invalidated; the completing browser receives a replacement session. |
| Local logout | Choose **Sign out**, then POST its confirmation. GET does not revoke anything. Only the current stored account session is revoked; this is not OIDC or global logout. |

Password/step-up interactions expire after five minutes. GET does not extend freshness. Account sessions have a thirty-minute idle ceiling and eight-hour absolute ceiling. Stored eligibility, security stamp, authentication/factor generations and session revocation are rechecked; a cookie alone is not authority. Correct passwords do not erase the shared factor-failure budget. Five failed attempts can impose a five-minute lockout across nodes/browser jars; wait for the supported policy and begin a legitimate fresh interaction. Process restarts, new cookies or direct database edits are not lockout recovery procedures.

## Lost responses, abandonment and factor loss

Do not automatically retry ambiguous security mutations. Keep the authenticator's newly configured key until the outcome is reconciled, without retaining it in logs or support tickets.

| Boundary | Supported next action |
| --- | --- |
| Password-admission response lost | Start a fresh password interaction; no recovery verifier has necessarily been consumed at this point. |
| Recovery redemption committed, but its new binding/response lost | Old sessions may already be revoked. Start with fresh password and another unused recovery code. Do not replay the consumed verifier. |
| Setup GET response lost, original binding retained | Reopen that bound stage within its original expiry. The same staged key can be read; GET does not renew the password proof. |
| Enrollment/replacement completion response lost | Codes from a committed completion cannot be redisplayed. If the newly installed factor works, authenticate afresh and deliberately regenerate codes with fresh proof. A failed login does not prove the earlier transaction rolled back. |
| Regeneration response lost | Old codes/sessions may already be invalidated. The installed factor remains the supported way to authenticate afresh and explicitly regenerate. |
| Voluntary replacement abandoned | Use the existing factor; staging alone does not replace it. |
| Restricted recovery stage expired | Use fresh password and another unused recovery code. Remaining codes work until successful replacement invalidates the old set. |
| App and codes lost | An active administrator may still have a working passkey. Restricted recovery blocks passkey sign-in. Check for a valid bound continuation. See [administrator credential loss](credential-loss.md#administrators). |
| No remaining proof, or pending bootstrap password lost | Follow [incident and containment guidance](credential-loss.md#contain-risk-and-close-the-case), including for the last administrator. There is no manual reset or bootstrap reopening. |

Recovery codes appear only in the successful completion response. Refresh/back navigation must not be used as a recovery-code archive. Never capture setup keys, passwords, codes, cookies, antiforgery values or protected payloads in screenshots, HAR files, HTML dumps, traces or issue reports.

## Health, telemetry and incident triage

`/alive` means the process is alive; `/health` checks configured readiness. Neither proves a complete login, usable historical keys, healthy cleanup under sustained load, safe backup restoration or last-administrator availability. Use controlled synthetic journey probes only under an appropriate operational plan; do not replay real one-time proofs.

Enabled administrator composition subscribes the host's OpenTelemetry metric provider to these exact meters. With the existing OTLP endpoint configuration, they can be sent to the configured collector; Aspire supplies its local telemetry endpoint. The host-exporter regression verifies registration/export to an in-memory reader, not a deployed dashboard or collector. Confirm collector reachability, access controls and actual receipt in each deployment before relying on an alert.

| Meter / instrument | Meaning and limits |
| --- | --- |
| `IdentityPlatform.Administrator.Ceremonies` / `administrator.ceremony.decisions` | Counter with only `outcome`: `verified`, `replay-denied`, `capacity-denied`, `locked`. Verification occurs inside a mechanism; it does not prove the surrounding transaction committed or a login succeeded. |
| Same / `administrator.cleanup.backlog` | Histogram samples eligible metadata row counts, tagged only by `category`: `interactions`, `sessions`, `browsers`, `replays`. It is not a continuously current gauge or total database size. |
| `IdentityPlatform.Administrator.Cleanup` / `administrator.cleanup.deleted` | Counter of a successfully returned pass's removed rows. Categories commit independently; earlier deletion can commit before a later category fails, so this counter can undercount committed deletion. |
| Same / `administrator.cleanup.deferred` | Untagged counter of failed passes that are deferred to a later tick. It does not identify the failing dependency or prove data loss. |

No user identifiers, IP addresses, interaction IDs or credentials are metric dimensions. There are no separate audit/database/protection failure counters in this increment. Do not infer exact security/audit accounting or an availability SLO from these instruments. Administrator-disabled hosts do not subscribe to them; pilot activation alone does not opt in.

| Symptom | Bounded response |
| --- | --- |
| Generic invalid proof/form or 400/401/403 | Do not infer whether an account exists. Check the current journey, original binding, expiry and supported proof. Start a legitimate fresh interaction where needed; preserve antiforgery and TLS checks. |
| 413 or rate/concurrency rejection | Reduce request size or rate and wait. Current front-door limits are process-local; distributed account budgets are separate. Do not repeatedly resubmit one-time credentials. |
| 503 with `X-Identity-Incident` | Record the generated reference, UTC time, provider, exact deployed revision and non-secret operation category. Administrator-only composition logs warning event **1002** under `IdentityPlatform.AuthServer.Features.Accounts.Shared.AccountRequestProtection`; pilot-enabled composition uses its existing event **1001**. A started/interrupted response may have no incident header. |
| Cleanup backlog/deferred increases or capacity denial | Check authorized infrastructure health, locks and scheduler operation. The scheduler runs every sixty seconds with at most one hundred rows per category and a shared five-second pass deadline. Allow the next scheduled pass after recovery; no blanket retry is added to security mutations. |
| Clock/replay denial | Check trusted host time synchronization and infrastructure clock history. Persisted watermarks prevent rollback from reopening proof; restarting processes or deleting replay rows is not remediation. |
| Protection startup/request failure | Check private file access and the correct complete key inventory through the [protection runbook](issuer-protection.md). Never print raw provider exceptions, key XML, PFX contents or configuration secrets. |

Retained ceilings include 10,000 global interaction rows, 10,000 browser budgets and 32 retained sessions per user. Expiration alone does not free their physical occupancy; cleanup must commit. Admission refuses unsafe new allocations instead of evicting still-needed state. Existing eligible nonallocating work can remain usable. The design's twenty-four-hour healthy cleanup objective is not a measured production retention/SLA guarantee. Cleanup never removes audit history, bootstrap receipts or account clock watermarks.

A managed sign-in consumes the MFA challenge before the user decides whether to grant access. Cleanup keeps that record through the browser interaction's expiry. For approved devices it keeps the record through the native device deadline plus one access-token lifetime (300 seconds), since the device can redeem just before expiry. These rows still count against the interaction ceiling. Keeping the record does not extend a login, token or grant. Drain older issuer replicas before rollout because their maintenance jobs can delete proofs still in use.

## Durable state, upgrades and restore limits

For any later durable hosting, preserve the exact canonical HTTPS issuer, database and complete encrypted Data Protection ring across instances and restarts. Retain every required current/historical wrapping decryptor and revocation file. Factor protection is issuer-bound. Keep runtime DML credentials separate from schema credentials and run reviewed provider migrations through the ordinary Migrator before enabling the new host version. Quiesce old writers for a coordinated upgrade unless a separately reviewed mixed-version strategy proves compatibility; current lifecycle tests do not establish arbitrary rolling schema upgrades.

The database includes the permanent bootstrap receipt, factor/authentication generations, interactions, sessions, consumed recovery/replay state, revocations and audit history. Back up this security state with the complete ring/key inventory through a protected operational process. Do not restore just a factor row, reset the receipt, create a fresh ring to hide damage, or return to an older database and assume spent credentials remain spent. A database rollback can resurrect consumed-proof/revocation history. The accepted restart tests preserve the original database and keys; they do not prove arbitrary backup restoration, disaster recovery, RPO or RTO. Those procedures need separate design, authorization and evidence before production use.

### Consent preapproval permission upgrade

Drain all older replicas before applying `ConsentPreapprovalPermission` with the Migrator. Different binaries expect different platform permission sets. Keep the issuer and management services offline until the schema and binaries agree. For an initialized installation check that only PlatformAdministrator gained `applications.preapprove`, its role stamp changed, the authority revision advanced once and the original bootstrap receipt remains intact. Reopen pending administrator reviews against the new revision. The permission alone leaves all consent prompts unchanged.

The upgrade stops on inconsistent bootstrap evidence, a preexisting preapproval permission, an incompatible platform bundle or a full role. Preserve the evidence and investigate the discrepancy before proceeding. Never repair the bootstrap receipt by hand. Existing version 1 and 2 receipts remain valid for replay. Installations initialized with version 3 block downgrade past this migration. Use a compatible forward release for recovery.

### Explicit consent policy upgrade

Keep earlier writers and issuers drained through `ExplicitApplicationConsent`. Earlier writers cannot initialize consent rows. The Migrator backfills exactly one `ApplicationConsentPolicy` row for each `managed-web-v1` and `managed-web-key-v1` lifecycle record, including disabled and retired applications. Confirm a matching application ID, mode `explicit` and revision 1 on each. No policy is granted to unmanaged native descriptors. The upgrade does not enable any client or change an existing user grant.

Missing policy blocks managed web issuance and UserInfo. Reapplying an already completed migration cannot reconstruct missing decisions. Preserve evidence, disable the affected client and use existing grant revocation as needed. Investigate the integrity failure and reconcile against protected history before restoring service. Downgrade refuses missing decisions. Keep replicas offline and inspect actual migration history after any failed multi-step downgrade, since an earlier step may already have committed.

### Offline access authority upgrade

Drain older replicas before the Migrator applies `OfflineAccessAuthority`. Keep the issuer, management services and worker on the matching release. Check migration history on the selected database before restarting. This migration alone never enables renewal.

- On an initialized installation, verify only PlatformAdministrator gained `applications.offline`. Its role stamp changes and the authority revision advances once for this migration. Repeat any pending administrator review. Receipts from versions 1–3 keep their original version and operation ID. A new bootstrap writes version 4.
- Verify a single disabled decision at revision 1 for every confidential managed web registration, including clients with a signing key, disabled clients and retired clients. Other profiles have no decision. Existing sign-in choices, native credentials and grants are unaffected. A clone starts with its own disabled decision.
- Stop on inconsistent bootstrap ownership, an incompatible platform permission set, a conflicting offline grant, a full role or a missing policy. Preserve restricted diagnostics and inspect history. Replaying a completed migration cannot repair a deleted decision. Do not edit the receipt or infer a decision from current consent. Reconcile against a verified backup or use a reviewed forward repair.
- A version 4 receipt blocks downgrade to an incompatible binary. An older receipt alone does not guarantee a safe rollback. Check for missing policies and grant drift. Inspect actual history after a failed multi-step rollback before attempting recovery.

### Managed offline access

Apply `OfflineGrants` after `OfflineAccessAuthority` on the selected provider. It adds a separate session table and permits reviewed policies. Keep the updated browser bundle, BFF, API and issuer together. The separate access-policy operations support `offline`. Existing consent-policy clients still see explicit sign-in while offline approval is active. They receive a conflict if they attempt to replace it. Downgrade refuses retained families, non-default decisions or incomplete or surplus policy coverage. Preserve the database and reconcile a failed upgrade or downgrade against migration history. Never clear family records to force rollback.

The issuer defaults to code sign-in for these clients. Only a disposable LocalDemo issuer in Development may opt in with `ManagedRefresh__Enabled=true`. Keep all replicas aligned. Confirm discovery, then test with a disposable client. Production and the fixed administrator BFF are outside this setting. Turning off issuance does not by itself revoke earlier access.

1. Sign in as PlatformAdministrator with recent MFA. In application details choose **Review sign-in consent**. Both `applications.preapprove` and `applications.offline` are required. Use a current confidential web registration with exact HTTPS callbacks and S256. Return sign-in exceptions to explicit consent before enabling offline access.
2. Review the client, scopes, credentials, revocation impact and reason. Preview and confirm the versioned change. Use GET, POST preview and PUT confirmation on `/api/v1/applications/{id}/access-policy` or its `/bff` equivalent. Supply `offline` with an empty subject list. Send the same strong registration ETag and policy version for review and confirmation, and include browser antiforgery proof on both submissions. The native grant permission and the independent policy must agree. After an edit, rotation or disablement, check current eligibility and repeat review. A stale confirmation requires a new preview.
3. Request `offline_access` with `prompt=consent`. The enrolled account holder supplies a password and fresh authenticator proof. Only **Allow sign-in and offline access** creates a family. Signing in once or cancelling creates no refresh token. Allow at most eight hours from original MFA, shortened by the original credential deadline. Use the returned scopes. Narrowing persists and removing offline access ends renewal.
4. To stop just one approval, use **Withdraw offline access** on the issuer’s account security page at `/account/administrator/security`. Account-page sign-out and closing the browser leave the approval active. To withdraw client-wide, preview and confirm `explicit` and check the affected grants. External validators can still accept a signed access token for its remaining lifetime plus clock skew. Third-party sessions are independent.

#### Lost response or suspected reuse

Serialize refresh requests per family. There is no retry grace period. A lost response may follow committed consumption or issuance. Stop using the affected family, withdraw it and obtain fresh interactive approval. Never log the request, token, assertion, password or secret.

Review the original approval correlation alongside `managed-offline-renewed`, `managed-offline-withdrawn` and `managed-offline-replayed`. Confirm the blocked state, native authorization status and every linked credential on the authoritative database. A block without completed revocation evidence requires reconciliation. Keep it blocked, use the existing grant revocation operation to finish containment, recheck on another issuer and preserve restricted evidence. Never reopen a spent credential or delete the replay history.

### Review and withdraw managed access

An enrolled administrator who signed in to a managed application can open **Account security** on the issuer at `/account/administrator/security`. Check the client, scopes, time and decision type. Withdrawing remembered consent ends all access issued through that decision. Withdrawing an individual grant does not remove a separate approval. Offline access keeps its dedicated withdrawal action. The account page uses the current administrator session. Ordinary account-page authentication does not qualify for managed sign-in.

In **Access** at `/grants`, operators with `grants.read` can inspect the authorization and token records of managed clients. The fixed administrator client and pilot are outside this list. Use exact user and client IDs, recorded status and optional UTC dates. The first date is inclusive and the second exclusive, at most 31 days apart. Continue with unchanged filters or refresh after concurrent changes. A stored valid token can already be expired or ineligible. Payloads, token identifiers and token values are excluded.

Local sessions require `sessions.read`. They record issuer sign-in, not a downstream application association. The administrator end time uses the earlier idle or absolute limit. An open record alone cannot establish account eligibility. Session handles, tickets, stamps and cookies are excluded.

To end one authorization, match the subject, client and authorization ID, select **Revoke**, choose the account request or security review reason and confirm after recent MFA. The API checks `grants.revoke` and the original verification time. A failed audit rolls back the transaction. If the response is lost, refresh and check recorded state before any explicit repeat. A repeat on an already revoked decision returns its state without another transition. Check the authorization target and actor in the durable audit. Personal actions use `grant-withdrawn`. Operator actions use `grant-revoked-account-request` or `grant-revoked-security-review`.

Revocation cannot recall previously released data or end an application's own session. The five-second check covers UserInfo on two warm issuer instances sharing a primary database. External validators that accept signed tokens offline can continue until token expiry. Remote logout and reference-load acceptance remain separate work.

### Revoke all managed grants for one user

Apply the provider’s `SubjectRevocation` migration using the one-shot Migrator before starting the updated hosts. Coordinate the issuer, management hosts and Worker upgrade. An older issuer cannot enforce pending jobs. Back up the database and verify restore first. Both downgrade paths refuse to discard recorded job history.

1. In **Access → Authorizations**, choose **Review user** on a row or enter the exact user ID and choose **Review all grants**. The count spans all managed human applications, including records outside the current filters. Check the user ID and scope before continuing. Up to 2,000 authorizations can be reviewed at once. A larger set fails closed. Escalate it without attempting a partial bulk operation.
2. Check for an existing job. For a new decision, choose the account request or security review reason and confirm after recent MFA. The operator needs both `grants.read` and `grants.revoke`. **Confirm suspend preapproval** is available even with no current grants. The user can still sign in. Existing first-party and external preapprovals require a new privileged decision. The operation leaves other users, machine identities, the fixed administrator client, pilot and issuer sessions alone.
3. At commit, the issuer blocks the selected grants, including affected code and device exchanges, UserInfo, remembered approvals and managed renewal. Native status can lag during cleanup. Later independent grants stay outside the job. Select **Refresh review** to check the latest committed counts. The Worker handles up to eight authorizations per transaction and verifies live revocation permission before and after processing. A stopped job retains its protection.
4. For **Stopped**, check the approver’s current authority, clock, primary database and original grant records. Restore service and verify audit integrity. Review the exact user, job and remaining count, select a reason and **Confirm resume** with fresh MFA. The original membership and progress carry forward. Restoring permission alone cannot resume a job. Never delete pending targets or edit progress manually.
5. Reconcile the job ID with the audit events `subject-revoke-<reason>`, `subject-grants-advanced`, `subject-grants-stopped`, `subject-resume-<reason>` and `subject-grants-revoked` as applicable. An empty decision finishes on admission. Treat job references and user IDs as restricted operational data.

For an ambiguous result, reopen the review by user ID before making another decision. The versioned management operation is `/api/v1/subject-revocations`, with `/bff` prefixed on the cookie surface. GET accepts exactly one of `user` or `jobId` and requires read permission. POST uses the current review version, confirmed reason, `resumeJobId` set to null and a fresh UUID `Idempotency-Key`. For recovery supply the stopped job ID and its job version. The browser also requires the existing grants antiforgery proof. A 202 response includes the job ID and status URL. Replay only the identical request with the original key and current authority. A conflict requires a fresh review. No background browser retry runs.

### Sign-in consent administration

Drain earlier issuers and writers before applying `ConsentAdministration` and then `ConsentSuspension` after `ExplicitApplicationConsent`. Check migration history, policy coverage and the versions of all replicas before resuming traffic. Existing explicit decisions remain valid. **An exception saved before this upgrade stays inactive until a privileged operator reviews and confirms it again.** Earlier decisions lack the sequence needed to establish whether a later revocation took precedence. Use the [acceptance evidence](../../specs/049-consent-trust/verification.md) and complete the recovery drill before a separately authorized rollout.

1. Sign in with recent MFA and `applications.preapprove`. Open **Applications**, select an editable confidential web client, and choose **Review sign-in consent**. Check its exact client ID, credential type, registered HTTPS callbacks, scope list and population. An exception requires an enabled registration with a current credential and only `openid`.
2. For first-party designation, match ownership, client ID and every callback against your organization's trusted inventory. Stop if that evidence is incomplete. The operator attests to this check. The service has no direct inventory connector.
3. For external preapproval, copy the immutable local IDs from **Users**. Enter the complete list of 1–16 distinct accounts, one per line. The service resolves each against the current active MFA enrollment. Confirm the returned IDs independently. Omitted accounts lose approval. Never use a display name or email as a substitute for the ID.
4. Select the reason and preview the replacement. Confirm only after checking the affected accounts. A fresh exception restores preapproval for its entire eligible population, including previously suspended accounts. If access must stay suspended for some accounts, do not designate the application as first-party. Every saved change revokes **all** existing native grants and revocable tokens for this application, including remembered approvals. Cloning creates an independent explicit decision.
5. To withdraw, choose **Withdraw exceptions and require explicit consent**, preview and confirm. This also allows later scope assignment. Restoring explicit consent does not restore revoked grants. After interruption or a version conflict, reload the policy and review the audit trail before making a fresh decision. Do not replay a confirmation.

### Require pushed authorization for a confidential web application

Upgrade all issuer, API, BFF and UI instances together before enabling this choice. Older hosts may reject the additional native permission, requirement or management fields. Existing registrations keep their current behavior. The fixed administrator BFF keeps its separate mandatory PAR and signed assertion policy.

1. In **Applications**, create a **Confidential web application with required PAR**. The v1 application creation body accepts `requirePar` set to `true` for this shared-secret profile. Omission or `false` keeps direct authorization. Verify the requirement in application details. Edits and credential rotation preserve it. A clone inherits it and starts disabled with its own credential. To change the choice, register a separate client and plan the transition.
2. From the client backend, send an HTTPS form-encoded POST to the issuer's `/connect/par` with HTTP Basic client authentication. Include `response_type=code`, an exact registered `redirect_uri`, `scope` including `openid`, fresh `state` and `nonce`, and a fresh PKCE `code_challenge` with `code_challenge_method=S256`. Keep the verifier on the backend. Omit body credentials, `client_id`, `request_uri`, browser Origin, query parameters and duplicate fields. Silent prompts are unsupported.
3. Expect HTTP 201 with `request_uri` and `expires_in` in seconds. Immediately navigate the initiating browser to `/connect/authorize` with only the URL-encoded `client_id` and `request_uri` query parameters. Treat the reference as sensitive. The first browser claims it. The entire interaction has at most 300 seconds from the push and ends sooner if the credential expires. The usual sign-in, MFA and consent rules apply.
4. Verify state on return and exchange the code with HTTP Basic, the exact callback and the original PKCE verifier. Validate the ID token and nonce. A direct authorization request cannot substitute for the push. On lost responses, expiry, cancellation or registration changes, check the current registration and restart with new correlation and PKCE values. Never automatically replay a push or log credentials, form data, reference URLs or codes.

### Verify and recover managed sign-in

Use a test application and request only `openid` with S256 PKCE. Verify the password and authenticator challenge, then check the outcome in the security log.

| Request | Expected outcome |
| --- | --- |
| First-party or matching external approval | The issuer explains the organization's approval and offers a continuation. Expect `managed-first-party-sign-in` or `managed-external-sign-in`. |
| Eligible account with `prompt=consent` | The user can allow once or cancel. Check `managed-preapproval-review`. Neither choice creates a remembered grant. |
| Unmatched external account or suspended access | Sign-in ends locally after MFA, even with a forced prompt. Check `managed-preapproval-denied`. |
| Valid `prompt=none` | The registered callback receives `login_required` without an interactive page. |

A registration change, including disabling and re-enabling a client for grant revocation, invalidates the previous exception. Subject-wide revocation suspends that account across existing exceptions. Re-enrollment and re-enablement cannot clear that history. If access should return, review and replace each affected policy separately. If a confirmation conflicts with an intervening revocation, check the revocation reason before starting again.

Keep the application disabled if the stored decision, audit evidence or suspension history is uncertain. Check the database and roll forward with intact history. Downgrade refuses missing policies, changed decisions, audit records and subject suspensions. Never clear those records to force rollback. Treat failed exchanges and UserInfo denials after withdrawal as expected. Verify the five-second target on the intended deployment topology. The local test measures two issuer hosts sharing one test process.

#### Recovery drill

1. On an isolated test registration, save an exception and verify that a new sign-in works. Keep the test token only in the test client. Check that UserInfo returns the expected subject at both issuer instances.
2. Withdraw the exception with a current preview. Require the existing token to receive an empty `401` bearer challenge from both instances. A pending approval must produce no callback or code. An outstanding code must produce no tokens. If any instance still accepts the token, disable the client, keep it out of service and reconcile the replica versions, database and audit history.
3. For a failed account change, read the account state and audit first. A failed revocation must leave the prior account version, grants and sessions together. If the outcome is uncertain, verify it before submitting anything else. Preserve the database for investigation when the suspension history and security audit disagree.
4. For a legacy or stale decision, check the registration and affected population again. Obtain fresh MFA and confirm a new decision only after reviewing intervening revocations. Sign in again and verify that earlier approvals, codes and tokens still fail. Do not copy old decision data into a replacement.
5. Record the provider, application revision, UTC observation time, outcome and elapsed milliseconds. Exclude bearer tokens, codes, account identifiers, cookies and callback payloads from shared evidence.

The authenticated API exposes `/api/v1/applications/{id}/consent-policy` and the browser gateway adds the `/bff` prefix. GET returns the registration ETag and policy version. POST previews without committing. PUT confirms the reviewed replacement. Both submissions need the original strong `If-Match`, policy version and, on the gateway, the application antiforgery token. Both Swagger UI and Scalar use the same operation metadata. The security log records the actor, application, outcome and time. The linked witness records the reason, revision and decision digest. Treat live policy records containing account IDs as restricted data.

## Verification and remaining acceptance

The [quickstart](../../specs/008-administrator-foundation/quickstart.md#automated-validation) gives native xUnit v3/MTP provider/story/browser commands. Required CI executes PostgreSQL and SQL Server, all three browser engines, explicit mutation controls and module coverage. Consult the exact PR/head/run evidence rather than treating a build or one browser as whole-product acceptance.

Use the [administrator manual assessment](administrator-manual-assessment.md) and [result template](administrator-manual-results-template.md) for actual Windows/WSL2 observations. No human results are supplied by automation. T017/T018/T028/T029 whole-increment acceptance, current-permission/last-admin work, later API/BFF/UI features, external assurance and A-001 certification gates remain tracked separately. An exported metric, passing browser scan or reviewed runbook does not establish WCAG, ASVS, NIST or OIDF certification.
