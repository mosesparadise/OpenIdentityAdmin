# Credential loss policy verification

Reviewed the [runbook](../../docs/operations/credential-loss.md) against the existing flows on 13 December 2026. These are desk walkthroughs using synthetic cases. The linked tests are regression references at the repository baseline `e7dadc7`. No application, browser or database suite was rerun for this documentation change.

| Scenario | Case and expected operator decision | Existing reference |
| --- | --- | --- |
| CL-01 | A holder forgets a password. Requesting a reset leaves current access intact. Only a successful reset ends sessions and revokes grants and revocable tokens. | [Given_PublicRecovery_When_TwoIssuersRedeem_Then_OnlyTheCommittedResetEndsAccess](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/SelfServiceResetHttpTests.cs) |
| CL-01 | A holder also lost the app but has a saved code and an established confirmed mailbox. Use eligible administrator-assisted reset, then password, saved code and new app proof. | [Given_ALostDevice_When_RecoveryCommits_Then_OnlyTheNewAppAndCodesSurvive](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinaryAuthenticatorHttpTests.cs) |
| CL-01 | A synced ordinary passkey remains after app loss. Sign-in is possible. Key management still requires fresh password and app proof. App recovery alone leaves the key active. | [Given_PendingAssertions_When_TheAppOrPasswordChanges_Then_OnlyNewChallengesCanSignIn](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinaryPasskeyHttpTests.cs) |
| CL-02 | An administrator loses a key. Remove or replace it explicitly. Regenerating codes keeps the key while replacing the app retires it. | [Given_AWaitingAssertion_When_RecoveryCodesOrTheAppChange_Then_StaleProofCannotRestoreAccess](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AdministratorPasskeyHttpTests.cs) |
| CL-02 | An administrator spends the last code and the bound interaction expires. Neither password alone nor a fresh bootstrap can finish setup. Escalate loss of administration if nobody else has access. | [Given_FinalRecoveryCode_When_ReplacementExpires_Then_PasswordCannotResumeOrReinitializeAdministrator](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Recovery/RecoveryBoundaryTests.cs) |
| CL-02/03 | A caller asks to disable the last usable administrator. Deny the voluntary change. Preserve mandatory lockout and escalate the incident. | [Given_LastUsableAdministrator_When_VoluntaryAuthorityIsDestroyed_Then_CommandDenies](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Governance/Commands/CommandTests.cs) |
| CL-03 | A caller supplies a new email, reports theft and requests ownership transfer. Give a neutral reply, record minimal evidence, refer risk for independent assessment and grant no access. No automatic disablement or transfer follows. | Manual policy check against [reset eligibility](../036-ordinary-account-recovery/spec.md#administrator-request) and [disablement](../034-ordinary-account-disablement/spec.md). |

## Review and limits

Architecture review distinguished sign-in from factor management and identified the unfinished second-administrator dependency. Test review identified the final-code and last-administrator regressions above. Security review clarified that [password freshness](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/Journeys/JourneyCompletion.cs) limits the entire replacement interaction, and recommended explicit removal of a lost administrator key. Incorporated all four points.

[ASVS 5.0.0](../../docs/assurance/asvs-5.0.0.csv) V6.4.2, V6.4.3, V6.4.4 and V6.4.6 inform the review of substitute proofs, reset boundaries, factor loss and administrator initiation. This walkthrough establishes no assurance level, independent assessment or control result.

## Local checks

Python 3.12.14 and Git 2.52.0. The following passed, along with a local check of relative links, heading targets and cited test method names in the added text.

```sh
python3 scripts/test_ci_scope.py
python3 scripts/check-ai-instructions.py
python3 scripts/check_assurance.py
python3 scripts/test_assurance.py
git diff --cached --check
```
