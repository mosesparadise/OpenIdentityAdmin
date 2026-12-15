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

The repository quality gate and all 112 checks across `test_administrator_selection.py`, `test_managed_application_selection.py`, `test_mutations.py` and `test_ci_scope.py` passed. Hosted verification remains required before merge. This step exercises no new browser behavior.

## Remaining evidence for A-011

| Scenario | Acceptance evidence |
| --- | --- |
| CT04 · FR-01/11/12/16/17/19 | Fresh install and upgrade preserve existing roles. Test API and BFF permission, recent MFA, antiforgery, accessible confirmation, cancellation, stale versions and audit rollback. Check both OpenAPI presentations against the versioned contract. |
| CT05 · FR-02/04/07/08/09 | Exercise approval and denial across account, client, scope, policy, prompt and maximum-age boundaries. Prove an unmatched external account cannot self-approve or use an old remembered grant. Prove unchanged explicit email and device decisions. |
| CT06 · FR-08/10/17/18, NFR-01/05/08 | Change or revoke the decision between MFA, code, exchange and UserInfo. Test concurrent writes, clone, retirement, credential changes, account recovery, grant revocation and cross-instance enforcement with independent clocks and redacted evidence. |

Run each applicable case on PostgreSQL and SQL Server. Exercise the protected management and sign-in journeys with Chromium and WebKit, keyboard navigation, theme changes and accessibility checks. Include negative mutation controls and per-module coverage in one hosted attempt. These are planned checks for the approved capability.
