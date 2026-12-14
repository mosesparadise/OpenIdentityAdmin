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

## Required evidence if A-011 is approved

| Scenario | Acceptance evidence |
| --- | --- |
| CT04 · FR-01/11/12/16/17/19 | Fresh install and upgrade preserve existing roles. Test API and BFF permission, recent MFA, antiforgery, accessible confirmation, cancellation, stale versions and audit rollback. Check both OpenAPI presentations against the versioned contract. |
| CT05 · FR-02/04/07/08/09 | Exercise approval and denial across account, client, scope, policy, prompt and maximum-age boundaries. Prove an unmatched external account cannot self-approve or use an old remembered grant. Prove unchanged explicit email and device decisions. |
| CT06 · FR-08/10/17/18, NFR-01/05/08 | Change or revoke the decision between MFA, code, exchange and UserInfo. Test concurrent writes, clone, retirement, credential changes, account recovery, grant revocation and cross-instance enforcement with independent clocks and redacted evidence. |

Run each applicable case on PostgreSQL and SQL Server. Exercise the protected management and sign-in journeys with Chromium and WebKit, keyboard navigation, theme changes and accessibility checks. Include negative mutation controls and per-module coverage in one hosted attempt. These are planned checks for a proposed capability.
