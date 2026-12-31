# Management contract review

[Requirement matrix](requirements.md) · [Reproduce](quickstart.md) · [Management document test](../../tests/contracts/IdentityPlatform.Api.Contracts.Tests/Features/Generation/ApplicationDocumentTests.cs) · [Browser document test](../../tests/contracts/IdentityPlatform.Api.Contracts.Tests/Features/Generation/BrowserSessionDocumentTests.cs)

FR-01–06/10–13/15/16 and NFR-01/08/11/14. Review the full test-host documents independently of the permission-filtered documents a user sees. The default [API](../../src/frontend/IdentityPlatform.Admin.Contracts/generated/v1.json) and [BFF](../../src/frontend/IdentityPlatform.Admin.Contracts/generated/bff-v1.json) exports remain empty. The [browser contract](../../src/frontend/IdentityPlatform.Admin.Contracts/generated/bff-v1.browser.json) describes the enabled test surface. No route or viewer is enabled by this review.

The 74 paired operations use the browser route shown here. Remove the leading `/bff` for the bearer route. The 12 anti-forgery reads and the session-status read are browser-only. The journal permission probe is API-only. A dash denotes an absent extension or counterpart. The permissions column preserves the entire additional list when supplied. The age column gives the exclusive limit in seconds for persisted MFA. An omitted extension does not establish anonymous access. The [operation checker](../../scripts/convergence/operations.mjs) independently compares the scheme, primary permission, complete permission list, age and downstream version.

For each permission group, compare a current reader with a denied reader after a grant or ticket change. Verify both [protected viewers](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/ProtectedViewerBrowserTests.cs), the [filtered HTTP document](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Applications/ProtectedDocumentHttpTests.cs) and [read-only viewer controls](../../tests/contracts/IdentityPlatform.Api.Contracts.Tests/Features/Documentation/ViewerTests.cs). Treat generated types, route metadata, actual enforcement, displayed operations and accessibility as separate evidence. Carry forward any operation missing a runtime denial or workflow test.

| Method and route | BFF operation | API operation | Permission | Permissions | Age |
| --- | --- | --- | --- | --- | --- |
| GET /bff/api/v1/applications | ListBrowserApplications | ListApplications | applications.read | - | - |
| POST /bff/api/v1/applications | CreateBrowserApplication | CreateApplication | applications.write | - | - |
| GET /bff/api/v1/applications/antiforgery | GetApplicationAntiforgeryToken | - | - | - | - |
| POST /bff/api/v1/applications/browser-registrations | RegisterPublicBrowserApplication | RegisterBrowserApplication | applications.write | - | - |
| POST /bff/api/v1/applications/device-registrations | CreateBrowserDeviceApplication | RegisterDeviceApplication | applications.write | - | - |
| POST /bff/api/v1/applications/machine-key-registrations | RegisterBrowserKeyedMachineApplication | RegisterKeyedMachineApplication | applications.write | applications.write, applications.credentials | 300 |
| POST /bff/api/v1/applications/machine-registrations | RegisterBrowserMachineApplication | RegisterMachineApplication | applications.write | - | - |
| POST /bff/api/v1/applications/native-registrations | CreateBrowserNativeApplication | CreateNativeApplication | applications.write | - | - |
| POST /bff/api/v1/applications/web-key-registrations | RegisterBrowserKeyedWebApplication | RegisterKeyedWebApplication | applications.write | applications.write, applications.credentials | 300 |
| GET /bff/api/v1/applications/{id} | GetBrowserApplication | GetApplication | applications.read | - | - |
| PUT /bff/api/v1/applications/{id} | EditBrowserApplication | EditApplication | applications.write | - | - |
| GET /bff/api/v1/applications/{id}/access-policy | GetBrowserApplicationAccessPolicy | GetApplicationAccessPolicy | applications.preapprove | applications.preapprove, applications.offline | 300 |
| POST /bff/api/v1/applications/{id}/access-policy | ReviewBrowserApplicationAccessPolicy | ReviewApplicationAccessPolicy | applications.preapprove | applications.preapprove, applications.offline | 300 |
| PUT /bff/api/v1/applications/{id}/access-policy | ChangeBrowserApplicationAccessPolicy | ChangeApplicationAccessPolicy | applications.preapprove | applications.preapprove, applications.offline | 300 |
| POST /bff/api/v1/applications/{id}/clone | CloneBrowserApplication | CloneApplication | applications.write | - | 300 |
| GET /bff/api/v1/applications/{id}/consent-policy | GetBrowserApplicationConsent | GetApplicationConsent | applications.preapprove | - | 300 |
| POST /bff/api/v1/applications/{id}/consent-policy | ReviewBrowserApplicationConsent | ReviewApplicationConsent | applications.preapprove | - | 300 |
| PUT /bff/api/v1/applications/{id}/consent-policy | ChangeBrowserApplicationConsent | ChangeApplicationConsent | applications.preapprove | - | 300 |
| POST /bff/api/v1/applications/{id}/disable | DisableBrowserApplication | DisableApplication | applications.disable | - | 300 |
| POST /bff/api/v1/applications/{id}/enable | EnableBrowserApplication | EnableApplication | applications.disable | - | 300 |
| GET /bff/api/v1/applications/{id}/grant-revocations | ListBrowserApplicationGrantRevocations | ListApplicationGrantRevocations | grants.revoke | applications.read, grants.revoke | - |
| POST /bff/api/v1/applications/{id}/grant-revocations | CreateBrowserApplicationGrantRevocation | CreateApplicationGrantRevocation | grants.revoke | - | 300 |
| GET /bff/api/v1/applications/{id}/grant-revocations/{jobId} | GetBrowserApplicationGrantRevocation | GetApplicationGrantRevocation | grants.revoke | applications.read, grants.revoke | - |
| POST /bff/api/v1/applications/{id}/grant-revocations/{jobId}/continue | ContinueBrowserApplicationGrantRevocation | ContinueApplicationGrantRevocation | grants.revoke | - | 300 |
| POST /bff/api/v1/applications/{id}/key-replacements | ReplaceBrowserApplicationPublicKey | ReplaceApplicationPublicKey | applications.credentials | - | 300 |
| POST /bff/api/v1/applications/{id}/retirement | RetireBrowserApplication | RetireApplication | applications.disable | applications.disable, grants.revoke | 300 |
| GET /bff/api/v1/applications/{id}/scopes | GetBrowserApplicationScopes | GetApplicationScopes | applications.read | - | - |
| PUT /bff/api/v1/applications/{id}/scopes | AssignBrowserApplicationScopes | AssignApplicationScopes | applications.write | - | 300 |
| POST /bff/api/v1/applications/{id}/secret-replacements | ReplaceBrowserApplicationSecret | ReplaceApplicationSecret | applications.credentials | - | 300 |
| GET /bff/api/v1/audiences | ListBrowserAudiences | ListAudiences | audiences.read | - | - |
| POST /bff/api/v1/audiences | CreateBrowserAudience | CreateAudience | audiences.write | - | 300 |
| GET /bff/api/v1/audiences/antiforgery | GetCatalogueAntiforgeryAudience | - | - | - | - |
| GET /bff/api/v1/audiences/deletions/{jobId} | GetBrowserAudienceDeletion | GetAudienceDeletion | audiences.read | - | - |
| DELETE /bff/api/v1/audiences/{id} | DeleteBrowserAudience | DeleteAudience | audiences.write | - | 300 |
| GET /bff/api/v1/audiences/{id} | GetBrowserAudience | GetAudience | audiences.read | - | - |
| PUT /bff/api/v1/audiences/{id} | EditBrowserAudience | EditAudience | audiences.write | - | 300 |
| GET /bff/api/v1/audit-events | ListBrowserAuditEvents | ListAuditEvents | audit.read | - | - |
| GET /bff/api/v1/authorizations | ListBrowserAuthorizations | ListAuthorizations | grants.read | - | - |
| GET /bff/api/v1/authorizations/antiforgery/token | GetBrowserAccessAntiforgery | - | grants.revoke | - | - |
| POST /bff/api/v1/authorizations/{id}/revoke | RevokeBrowserAuthorization | RevokeAuthorization | grants.revoke | - | 300 |
| GET /bff/api/v1/configuration-health | ListBrowserConfigurationHealth | ListConfigurationHealth | configuration.read | - | - |
| POST /bff/api/v1/configuration-health/{id}/evaluations | EvaluateBrowserConfiguration | EvaluateConfiguration | configuration.evaluate | configuration.evaluate, configuration.read | 300 |
| GET /bff/api/v1/key-inventory | GetBrowserKeyInventory | GetKeyInventory | keys.read | - | - |
| GET /bff/api/v1/retired-applications | ListRetiredBrowserApplications | ListRetiredApplications | applications.read | - | - |
| GET /bff/api/v1/roles | ListBrowserRoles | ListRoles | roles.read | - | - |
| POST /bff/api/v1/roles | CreateBrowserRole | CreateRole | roles.write | - | 300 |
| GET /bff/api/v1/roles/antiforgery/token | GetBrowserRoleAntiforgery | - | roles.write | - | - |
| GET /bff/api/v1/roles/permissions/antiforgery/token | GetBrowserRolePermissionAntiforgery | - | roles.permissions | roles.permissions, administrators.assign | - |
| GET /bff/api/v1/roles/{id}/permissions | GetBrowserRolePermissions | GetRolePermissions | roles.permissions | roles.permissions, administrators.assign | - |
| PUT /bff/api/v1/roles/{id}/permissions | PrepareBrowserRolePermissionChange | PrepareRolePermissionChange | roles.permissions | roles.permissions, administrators.assign | - |
| GET /bff/api/v1/scopes | ListBrowserScopes | ListScopes | scopes.read | - | - |
| POST /bff/api/v1/scopes | CreateBrowserScope | CreateScope | scopes.write | - | 300 |
| GET /bff/api/v1/scopes/antiforgery | GetCatalogueAntiforgeryScope | - | - | - | - |
| GET /bff/api/v1/scopes/deletions/{jobId} | GetBrowserScopeDeletion | GetScopeDeletion | scopes.read | - | - |
| DELETE /bff/api/v1/scopes/{id} | DeleteBrowserScope | DeleteScope | scopes.write | - | 300 |
| GET /bff/api/v1/scopes/{id} | GetBrowserScope | GetScope | scopes.read | - | - |
| PUT /bff/api/v1/scopes/{id} | EditBrowserScope | EditScope | scopes.write | - | 300 |
| GET /bff/api/v1/sessions | ListBrowserSessions | ListSessions | sessions.read | - | - |
| GET /bff/api/v1/subject-revocations | ReviewBrowserSubjectGrants | ReviewSubjectGrants | grants.read | - | - |
| POST /bff/api/v1/subject-revocations | RevokeBrowserSubjectGrants | RevokeSubjectGrants | grants.revoke | grants.revoke, grants.read | 300 |
| GET /bff/api/v1/tokens | ListBrowserTokens | ListTokens | grants.read | - | - |
| GET /bff/api/v1/users | ListBrowserUsers | ListUsers | users.read | - | - |
| POST /bff/api/v1/users | CreateBrowserUser | CreateUser | users.write | - | 300 |
| GET /bff/api/v1/users/antiforgery/token | GetBrowserUserAntiforgery | - | users.write | - | - |
| GET /bff/api/v1/users/claims/antiforgery/token | GetBrowserUserClaimAntiforgery | - | users.write | - | - |
| GET /bff/api/v1/users/deletion/antiforgery/token | GetBrowserAccountDeletionAntiforgery | - | users.delete | - | - |
| GET /bff/api/v1/users/disable/antiforgery/token | GetBrowserDisableUserAntiforgery | - | users.disable | - | - |
| GET /bff/api/v1/users/recovery-requests/antiforgery/token | GetBrowserUserRecoveryAntiforgery | - | users.recovery | - | - |
| GET /bff/api/v1/users/unlock/antiforgery/token | GetBrowserUnlockUserAntiforgery | - | users.unlock | - | - |
| DELETE /bff/api/v1/users/{id} | DeleteBrowserAccount | DeleteAccount | users.delete | - | 300 |
| GET /bff/api/v1/users/{id} | GetBrowserUserProfile | GetUserProfile | users.write | - | - |
| PUT /bff/api/v1/users/{id} | UpdateBrowserUserProfile | UpdateUserProfile | users.write | - | 300 |
| GET /bff/api/v1/users/{id}/claims | GetBrowserUserClaims | GetUserClaims | users.write | - | - |
| POST /bff/api/v1/users/{id}/claims | AssignBrowserUserClaim | AssignUserClaim | users.write | - | 300 |
| GET /bff/api/v1/users/{id}/deletion | GetBrowserAccountDeletionReview | GetAccountDeletionReview | users.delete | - | - |
| GET /bff/api/v1/users/{id}/deletion-job | GetBrowserAccountDeletionStatus | GetAccountDeletionStatus | users.delete | - | - |
| POST /bff/api/v1/users/{id}/deletion-job/resume | ResumeBrowserAccountDeletion | ResumeAccountDeletion | users.delete | - | 300 |
| GET /bff/api/v1/users/{id}/disable | GetBrowserUserDisablement | GetUserDisablement | users.disable | - | - |
| POST /bff/api/v1/users/{id}/disable | DisableBrowserUser | DisableUser | users.disable | - | 300 |
| GET /bff/api/v1/users/{id}/recovery-requests | GetBrowserUserRecovery | GetUserRecovery | users.recovery | - | - |
| POST /bff/api/v1/users/{id}/recovery-requests | RequestBrowserUserRecovery | RequestUserRecovery | users.recovery | - | 300 |
| GET /bff/api/v1/users/{id}/roles | GetBrowserUserRoles | GetUserRoles | users.write | - | - |
| POST /bff/api/v1/users/{id}/roles | AssignBrowserUserRole | AssignUserRole | users.write | - | 300 |
| POST /bff/api/v1/users/{id}/roles/removals | RemoveBrowserUserRole | RemoveUserRole | users.write | - | 300 |
| GET /bff/api/v1/users/{id}/unlock | GetBrowserUserLockout | GetUserLockout | users.unlock | - | - |
| POST /bff/api/v1/users/{id}/unlock | UnlockBrowserUser | UnlockUser | users.unlock | - | 300 |
| GET /bff/session | ReadBrowserSession | - | - | - | - |
| GET /api/v1/audit-events/session-access | - | ReadSessionAuditAccess | audit.read | - | - |
