# Managed consent trust verification

## Existing explicit registration

| Scenario | Test | Independent observations |
| --- | --- | --- |
| CT01 | KeyRegistrationCommandTests | The keyed machine and web descriptors start explicit. Changing only the consent type to implicit or external invalidates the profile. |
| CT02 | ManagedCacheHttpTests | A disposable native application row is changed independently of the issuer. Both unsupported modes must produce an empty, non-cacheable HTTP 503 with no redirect or cookie. Compare native grants, tokens, policy, human state and audit before and after denial. Restore explicit mode and require a successful anonymous request with one bound token and no authorization. |
| CT03 | ManagedHumanHttpTests | Require fresh password and MFA and observe both one-time decisions. Neither commits a permanent consent link. |

The architecture review identified a distinction between configuring a client and granting it access for other people. The test review identified gaps around unsupported native consent values and the nullable authorization link. The proposal now distinguishes explicit mode from a missing policy and requires ordinary grant revocation to invalidate affected exceptions. These checks use the existing test matrix. They grant no new access.

## Local evidence · 14 December 2026

Both projects built with SDK 10.0.405 and zero warnings. The existing locked restore was reused. Run the following class filters with the repository's trusted local test certificate and Docker available.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore --filter-class IdentityPlatform.Host.Tests.Features.Applications.KeyRegistrationCommandTests --parallel none
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --filter-class IdentityPlatform.Administrator.Tests.Features.ManagedApplications.ManagedCacheHttpTests IdentityPlatform.Administrator.Tests.Features.ManagedApplications.ManagedHumanHttpTests --parallel none
```

All ten host cases and six HTTPS provider cases passed with zero skips. Each provider exercised both unsupported consent settings, restored explicit mode and completed the approval and cancellation cases. The managed application and administrator selection checks, mutation controls, CI scope and code quality passed. The test pull request requires the full workflow, including both browser engines and per-module coverage.

## CT04a · Permission boundary · 15 December 2026

The upgrade review identified the 128-claim capacity limit and the need to preserve specialist choices. Both migrations check the prior platform bundle and capacity before adding one permission. The test review called for independent version 1 and 2 receipt replay and proof that the version 3 receipt blocks downgrade. The API and revocation reviews also identified the need to distinguish registration editing, preapproval and withdrawal. Those checks remain in CT04c–CT06. The permission by itself cannot authorize a client.

Use the same certificate and SDK setup as above. Build the host, persistence and administrator test projects before running these selections sequentially.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore --filter-class '*RolePermissionReviewTests' --parallel none
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --no-build --no-restore --filter-class '*DeviceKeyUpgradeTests' '*BrowserAuditMigrationTests' --parallel none
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --filter-method \
  'IdentityPlatform.Administrator.Tests.Features.Bootstrap.BootstrapTests.Creates_exact_inert_identity_with_native_password_and_atomic_audit' \
  'IdentityPlatform.Administrator.Tests.Features.Bootstrap.BootstrapProcessTests.Given_BootstrapProcess*' \
  'IdentityPlatform.Administrator.Tests.Features.Factors.MigrationTests.Given_PreFactorSchema*' \
  'IdentityPlatform.Administrator.Tests.Features.Factors.MigrationTests.Given_PaddedReceiptOwner*' \
  'IdentityPlatform.Administrator.Tests.Features.Governance.Policy.GrantTests.Given_RecognizedBundle*' \
  'IdentityPlatform.Administrator.Tests.Features.Governance.Policy.PopulationTests.Given_CurrentPopulation*' --parallel none
```

All 11 role review, six persistence and 30 administrator cases passed without skips on .NET SDK 10.0.405. Both providers preserved historical receipts on replay and rejected downgrade after fresh initialization. The upgrade tests exercised PostgreSQL and SQL Server with a reduced specialist bundle, a missing platform permission, a preexisting specialist grant, a full role and a duplicate grant on rollback. The initial overlapping provider runs encountered SQL Server startup failures during disk pressure. Only the separate runs count as evidence.

The repository quality gate and all 112 checks across `test_administrator_selection.py`, `test_managed_application_selection.py`, `test_mutations.py` and `test_ci_scope.py` passed. [PR #222](https://github.com/mosesparadise/OpenIdentityAdmin/pull/222) passed [all 149 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49493840824) on the merged change. This step exercised no new browser behavior.

## CT04b · Explicit decisions · 15 December 2026

| Requirement | Tests and independent observations |
| --- | --- |
| FR-02/08/17, NFR-02 | `ConsentPolicyUpgradeTests` compares the exact policy set with the prior lifecycle rows on both providers. It checks web, keyed web, disabled, retired, browser and machine clients. Unsupported mode, padded mode and a premature version change must fail. Reapplying the migration cannot replace a deleted decision. Downgrade with a missing decision must fail. |
| FR-02/08/12 | `ApplicationCloneTests` checks independent source and disabled destination decisions. `ApplicationDetailsHttpTests` checks keyed registration. `ApplicationCloneAtomicityTests` deletes each decision separately after the audit save and requires rollback of both the clone and the injected change. |
| FR-04/08/21 | `ManagedCacheHttpTests`, `ManagedTokenDriftTests` and `ManagedUserInfoDenialTests` remove only the product decision, leaving native consent explicit. Require denial before caching, code, exchange or disclosure and compare persisted state. |
| FR-08/17/19 | `GrantHttpTests` and `ApplicationRetirementReferenceTests` exercise emergency disable, grant revocation admission and retirement without consent state. Removing the new dependent row also isolates the original retirement foreign key. |

The architecture review identified populated predecessor snapshots and historical machine-client creation. The test review identified independent secret, key and clone witnesses. The security review identified emergency operations sharing the write verifier. The implementation verifies consent on creation and clone reads, and at the shared confidential registration check for issuance. The authority of other profiles is unchanged.

The initial provider run exposed two test assumptions. EF can commit a successful downgrade step before an earlier migration rejects the next step. The receipt and duplicate-grant guards now begin on their own migration. Recreating a SQL Server table allocates a new internal identifier. The round-trip test compares all preexisting metadata and data, the exact new policy rows and the full post-recreation snapshot across rejected writes.

### Local results

Built the persistence and administrator projects with .NET SDK 10.0.405 and the local HTTPS trust setup above. An early administrator run used a stale assembly built during migration generation and was stopped. Rebuilt both projects and verified they loaded identical infrastructure assemblies containing the new creation and verification paths. The following serial runs passed on PostgreSQL 18 and SQL Server 2022 with eight persistence and 80 administrator cases and zero skips.

```sh
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --no-restore --no-build --filter-class '*ConsentPolicyUpgradeTests' '*DeviceKeyUpgradeTests' '*BrowserAuditMigrationTests' --parallel none
prefix=IdentityPlatform.Administrator.Tests.Features
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --filter-method \
 "$prefix.Applications.ApplicationCloneAtomicityTests.Given_PersistedClone*" \
 "$prefix.Applications.ApplicationCloneTests.Given_CurrentManagedSource*" \
 "$prefix.Applications.ApplicationDetailsHttpTests.Given_ManagedCredentialExpiry*" \
 "$prefix.Applications.ApplicationRetirementReferenceTests.Given_PersistedRetirement*" \
 "$prefix.ApplicationGrants.GrantHttpTests.Given_GenuineSession*" \
 "$prefix.ManagedApplications.ManagedCacheHttpTests.Given_RealManagedRegistration*" \
 "$prefix.ManagedApplications.ManagedTokenDriftTests.Given_ApprovedManagedProof*" \
 "$prefix.ManagedApplications.ManagedUserInfoDenialTests.Given_ConsentedNativeAccessToken*" \
 "$prefix.Bootstrap.BootstrapProcessTests.Given_BootstrapProcess*" --parallel none
```

The 146 local application, browser session, lifecycle, protocol admission, administrator, managed application and persistence selection, mutation and CI scope checks passed. The first hosted run exposed stale issuer and AppHost assertions for the persistence partition. Both now require all 45 cases per provider. The additional 58 issuer, AppHost, browser and report controls passed locally. The repository quality gate, whitespace and IDE0005 checks passed. Hosted checks on this revision remain required for both browser engines and coverage. No browser or API contract changed.

## CT04c · Privileged consent administration

| Scenario | Independent checks |
| --- | --- |
| FR-01/11/12/17 | `ApplicationScopeHttpTests` exercises designation, external account approval, withdrawal, replaced review data, replay, missing antiforgery proof, permission removal and the original session deadline through real HTTPS on both providers. The evidence checks native grants, tokens and persisted audit counts. An injected audit failure must restore the original policy and both native statuses. |
| FR-04/08 | Scope assignment and designation are mutually exclusive. `ApplicationCloneAtomicityTests` removes a decision after a save and requires rollback. `ConsentPolicyUpgradeTests` verifies predecessor data, exact initial state, downgrade refusal and replay. |
| FR-16/19 | Both generated contracts check permission, MFA, ETags, account limit and proof. `ProtectedDocumentHttpTests` checks grants independently. `ProtectedViewerBrowserTests` checks the documents delivered to Scalar and Swagger UI. `ApplicationScopeBrowserTests` cancels a preview and confirms once by keyboard before reading back the saved policy. |

The local core contract gate passed 65 cases, regeneration, compatibility and supply chain checks. The UI gate verified the shipped assets, test inventories and 104 locked entries. All eight database upgrade cases passed on PostgreSQL and SQL Server. The 146 selection, mutation and CI scope checks passed. The first administrator run exposed a clone storage error classification and a fixture that assumed only one access token after seeding a grant. The source verification uses the storage boundary's unavailable error. The test now captures the original administrator deadline before adding the application token.

After these changes all 20 HTTP and clone cases passed on PostgreSQL and SQL Server. All four Chromium and protected document cases passed on the same two providers after the isolated browser profile trusted the local development certificate. The first hosted attempt flagged two redundant imports and two import ordering errors. The complete browser matrix, protected documentation, static analysis and coverage checks remain part of the hosted PR gate. [PR #224](https://github.com/mosesparadise/OpenIdentityAdmin/pull/224) established administration. At that revision sign-in exceptions still blocked issuance.

## CT05 · Issuer enforcement

| Scenario | Independent checks |
| --- | --- |
| FR-02/04/08 | `ManagedRememberedTests` and `ManagedPreapprovalEvidence` submit real administrator decisions, complete password and MFA, inspect the stored interaction and audit, exchange the code, verify signed claims and call UserInfo. Check that the interaction has no remembered grant link. `KeyedWebJourneyTests` changes the key and callback, removes additional assignments and uses a fresh signed assertion for the designated registration. |
| FR-07/08/09 | Force consent for an unmatched external subject, verify terminal local denial, replace the approval and check automatic and forced one-time success for the exact subject. Cancel first-party consent. Verify that withdrawal brings back the ordinary choices. `ManagedFreshnessTests` checks validated silent denial before and after designation and retains the maximum-age controls. |
| FR-08/10/17 | Independently advance subject revocation without touching the native grant to isolate its effect at UserInfo, after MFA and between code issuance and exchange. Check privileged restoration. `RevocationTests` uses real governed account changes and checks the suspension after reactivation. `ConsentPolicyUpgradeTests` covers guarded migration on both stores. |
| FR-19 | `ApplicationScopeBrowserTests` follows a keyboard-confirmed designation through the relying party and counts callbacks and token exchanges. Forced review must have no Remember control, work in both themes and leave both counts at zero after cancellation. |

Architecture and security review identified the need for a separate decision fingerprint, continuing subject authority and revocation ordering across replicas. The issuer reuses the stored registration witness and the governance sequence. Historical exceptions require review. Test and UX review called for distinguishing remembered approval from organizational approval, forced cancellation and proof of the actual callback outcome. The browser and HTTPS checks cover these separately.

### Local results

The solution build, formatting, unused imports and analyzer controls passed with `python3 scripts/check-static-analysis.py --self-test`. Five architecture cases and 65 core contract cases passed. Browser contract generation, core compatibility and UI verification passed. All 146 selection, mutation and CI scope controls passed after rerunning the mutation suite. Its first run caught a stale lifecycle substitution and two process-cleanup probes missed their child process files under load. The updated substitution still removes all three enablement checks. The full 67-case mutation control suite passed unchanged apart from that manifest correction.

Native MTP runs passed on PostgreSQL and SQL Server with no skipped cases. Eight migration cases covered the policy upgrade, device key upgrade and browser audit history. The 30-case HTTPS run included managed freshness and remembrance, scope changes, revocation, recovery and disablement. A separate six-case run covered keyed web exchange and governed revocation with the persisted suspension check. Both Chromium journeys passed. Hosted CI covers the remaining browser engines and module gates.

### Hosted execution groups

[The first CT05 run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49638753132) exceeded the 660-second deadline for SQL Server issuance. PostgreSQL issuance also approached the limit. Keep the original deadline and select the six consent-related classes independently. For each provider, admission (58), issuance (44), disclosure (43) and consent (16) partition the same 161 managed cases. The coverage gate requires both new provider reports and all 122 inputs. The 102 local selection, browser matrix, coverage identity and CI scope controls passed.

### Independent browser provisioning

Two [hosted attempts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49646423829) stopped in different WebKit jobs when the runner's Microsoft package feed returned HTTP 403 before browser installation. All eight managed application groups passed on the first attempt. For the recognized Ubuntu 24.04 runner, use the signed Ubuntu source file for browser dependencies throughout the disposable job. Require base, updates and security suites, preserve vendor files and retain the full source selection on unrecognized layouts. Refresh errors still fail and roll back. No platform deployment configuration or test deadlines change.

Thirteen archive controls passed locally. The native APT index enumeration against a temporary configuration kept all four Ubuntu suites and excluded the synthetic vendor package feed. The check used no downloads.

## CT06 · Continuing authority and recovery

[PR #225](https://github.com/mosesparadise/OpenIdentityAdmin/pull/225) delivered the issuer checks. This acceptance work uses disposable accounts and applications. The [recovery drill](../../docs/operations/administrator-accounts.md#recovery-drill) covers the operator response.

| Item and requirements | Scenarios and independent observations |
| --- | --- |
| CT06a · FR-10/17, NFR-05 | `ManagedConsentContinuityTests.Given_WarmIssuerPeers…` warms a real access token on two independent HTTPS issuer hosts with the same canonical issuer and database. Each has its own service provider and clock. `ConsentCommitObservation` starts the monotonic clock in the provider callback for the selected withdrawal. Require both UserInfo calls to return the empty unauthorized challenge within five seconds of that commit. |
| CT06b · FR-08/10/17 | The same withdrawal invalidates a completed MFA interaction before code issuance and a separate issued code before exchange. `Given_DesignatedClient…` requires an independently explicit disabled clone, real client disablement, grant job reconciliation and re-enablement, credential replacement and permanent retirement. Reopening the client never recovers an earlier exception. `AccountRecoveryHttpTests` checks the subject suspension alongside session, authorization and token revocation. |
| CT06c · FR-08/17/18, NFR-01 | `Given_ReviewedPolicy…` changes only the subject suspension between preview and confirmation. The stale review receives 412. A fresh first-party and an external confirmation then compete at one version. Both requests must be visible as database waiters before release. Require one success, one precondition failure, one version advance, the winning population and one matching audit witness. |
| CT06d · FR-17/18, NFR-08 | `ConsentPolicyUpgradeTests` inserts the historical JSON shape and its linked audit in the actual predecessor schema. Compare every pre-existing table and row by fingerprint. Verify an empty suspension table, absence of a new approval sequence, idempotent replay and guarded downgrade. |
| CT06e · FR-08/17/19, NFR-01/08 | `Given_LegacyApproval…` uses a real HTTPS-created registration. Restoring the older representation with a matching witness blocks ordinary and forced requests without new native state. A new privileged decision restores the working exchange. `ApplicationScopeBrowserTests` exercises cancellation and keyboard confirmation of withdrawal, reads the updated policy and checks the same token before and after the UI operation. |

### Regression and review

The security review highlighted the interval between writing a subject suspension and saving the final audit. In the original build, `AccountDisablementHttpTests` removed the tracked marker during the audit save and received HTTP 200 on **both** providers. The committed disablement could then lack the suspension required for future sign-in decisions. The handler now verifies the exact persisted subject digest and governance sequence again before commit. Account-changing authentication, passkey and governance transactions also retain the subject independently of the tracked marker and recheck it after their final writes.

The acceptance case requires a failed write to return 503 and preserve the original account version, credentials, native statuses, session and audit state. A subsequent successful disablement must persist the marker. The test review requested an intact predecessor witness to distinguish missing history from malformed JSON. Architecture review called for real database waiters, warm independent issuer roots and commit-based timing. The scenarios above include each control.

### Test selection and limits

Native MTP discovery includes 3,281 administrator cases. Each provider has 165 managed application cases partitioned into admission (62), issuance (44), disclosure (43) and consent (16). The four consent drift cases run with admission. The consent group gains four continuity cases. These are separate, disjoint positive class filters. Existing deadlines, coverage floors and required reports remain in force.

Timing covers online UserInfo denial on two separately hosted issuer roots within one test process. The same-provider peers use independent clocks backed by the host OS. The elapsed interval includes the management response and the last of the two complete denial checks. Code and exchange assertions follow that measurement. The result does not establish a production percentile, an offline JWT expiry bound or full platform load acceptance. Deliberate data drift is restricted to disposable tests.

### Local verification · 16 December 2026

The .NET SDK was 10.0.405. The fixtures used PostgreSQL 18 and SQL Server 2022. Commands used native MTP with `dotnet test --project <project> --no-restore --no-build --parallel none --filter-class` after building each test project. All 38 selected cases passed with zero skips.

| Project and filter classes | Passed |
| --- | ---: |
| Persistence · `ConsentPolicyUpgradeTests` | 2 |
| Administrator · `AccountDisablementHttpTests`, `AccountRecoveryHttpTests`, `Commands.RevocationTests`, `AdministratorPasskeyHttpTests`, `RecoveryFlowTests` | 20 |
| Administrator · `ManagedConsentContinuityTests`, `ManagedRememberedTests`, `KeyedWebJourneyTests` | 14 |
| Administrator · `ApplicationScopeBrowserTests` on Chromium 153.0.8010.12 | 2 |

The first continuity run paired the new credential with a flow still using the old secret. Both providers correctly refused that exchange. The corrected fixture constructs the flow from the replacement registration. In the passing run, the interval to both complete UserInfo denials was **26.2 ms** for PostgreSQL and **25.3 ms** for SQL Server. The earlier measurements were 52.9 ms and 39.2 ms respectively. These are individual observations.

The eight selection and scope suites passed 79 controls after adjusting the provider totals to include the new cases. `python3 scripts/test_mutations.py` passed 67 controls. `python3 scripts/check-static-analysis.py --self-test` passed after the final import cleanup, including the seeded analyzer and formatting controls. The hosted PR gate independently requires the two providers, Chromium and WebKit on the affected browser story, mutation runs, module coverage and final acceptance in one attempt. No manual or production run is claimed.

### Hosted test adjustment

The [first hosted attempt](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49691703565) passed both consent groups. The SQL Server grant lifecycle test received HTTP 400 at its final authenticator submission after re-enablement. The response does not identify the exact rejection reason. Review found that selecting the oldest unused counter can leave a proof valid only until the next clock boundary. The final grant journey and repeated preapproval journeys now use the existing `PrepareStableCodeAsync` helper before the ceremony starts. It excludes previously accepted values and chooses a code that remains valid across one counter change. There is still exactly one MFA submission per challenge. Issuer clocks, acceptance windows, replay controls and CI deadlines are unchanged.
