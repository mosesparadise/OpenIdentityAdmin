# Account editor verification

## Requirement and scenario coverage

| Requirements | Test evidence |
| --- | --- |
| FR-05/17, T001 | `AccountEditorHttpTests` sends native and BFF requests to create and edit an ordinary user, checks the persisted Identity fields on each provider and exercises a concurrent update using the same ETag. |
| FR-06/11, T001/T002 | `AccountEditorAuthorityTests` covers readers, removed grants, original MFA expiry and protected targets through both transports. `UserProfileProxyTests` covers finite response handling, request framing and strong preconditions. |
| FR-12/17, T001 | `AccountEditorHttpTests` checks audit contents for successful changes and injects an audit persistence failure to verify both native state and audit history roll back. |
| FR-16, T002 | The native contract tests and `UserProfileContractAssertions` cover fixed permissions, closed schemas, conditional version and antiforgery headers, protected documentation and generated browser bindings. |
| FR-05/11, NFR-12, T003 | Users workspace tests cover response validation, the form lifetime, stale and uncertain saves, and server-held credentials. The browser and Aspire journeys create an ordinary account and reread its edited fields after a reload. |

## Using the editor

In the Development administration workspace, sign in with a current user-management grant and recent MFA. Open **Users**, select **Create user**, enter the username and optionally an email, then submit. Search the directory by username to find the account again. Open **Edit user** to change the username or replace or clear the email. Changing the email clears confirmation. A stale edit prompts a reload so the administrator can review the current values before saving.

The created account has no sign-in credential. The editor does not send an invitation. Editing an existing ordinary account preserves its enabled or disabled state. An administrator account selected in this workspace reports that its profile is protected.

## Hosted verification in progress

The hosted UI job built the account-editor bundle with the repository’s pinned tools. Its SHA-256 was `d47f9862f3cbc6c8fc657f97d016ad25ee36c3c36b381981f9464adca07f1f6d` on two runs. The first runs found an analyzer failure in ETag validation, formatting issues in the store, and missing regenerated browser bindings. Compilation, contract, provider, browser and coverage acceptance require a passing run on the final revision. [Pull request](https://github.com/mosesparadise/OpenIdentityAdmin/pull/172) · [Initial UI build](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47308301211/job/144957001197)
