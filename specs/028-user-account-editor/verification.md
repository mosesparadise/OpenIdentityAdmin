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

## Hosted results and open checks

The native contract suite passed all 60 cases on `2f207c84`. The generated BFF document adds four operations and three schemas. The generator produced the browser JSON and TypeScript bindings committed to this branch. The UI job on `c8136af4` type-checked those bindings, reproduced six assets and passed all 165 tests. The hosted formatter, compiler and static analysis also passed. [Native contract run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47311261989/job/144992434007) · [UI run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013607023)

The initial PostgreSQL and SQL Server account partitions each passed 68 of 69 cases. The legacy account fixture used the bootstrap password directly. The fixture now gets an Identity-valid password from the same helper used to seed existing governance accounts. The successful cases exercised competing updates, audit rollback, protected targets, permission changes and MFA expiry. Both providers must pass the complete corrected partition. [PostgreSQL run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013609185) · [SQL Server run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013609167)

Several hosted browser jobs stopped before launching a browser. Ubuntu’s dated snapshot returned HTTP 502 or 503 while APT fetched signed package indexes. Those attempts provide no browser result. [PostgreSQL LocalDemo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013609165) · [SQL Server LocalDemo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013609039)

The existing dependency gate also requires review of two advisories in the selected Swagger UI bundle’s DOMPurify 3.4.17. npm returned IDs 1251466 and 1251537. Version 3.5.0 contains both fixes. On 4 December 2026 the latest stable Swashbuckle package and Swagger UI release still shipped an affected version. The findings remain open. [Hosted registry query](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013765778) · [GHSA-qm7q-q8h9-jg8q](https://github.com/advisories/GHSA-qm7q-q8h9-jg8q) · [GHSA-hrxw-jjj6-2g2j](https://github.com/advisories/GHSA-hrxw-jjj6-2g2j)
