# Role directory verification

## Using the directory

Sign in to the Development administrator workspace and open **Roles**. Enter a role name prefix and choose **Search**. The table shows each matching role’s stored name, opaque ID and classification. **Reserved** identifies a built-in administrator role. **Custom** identifies another persisted Identity role. Use **Next** and **Previous** to page through matches.

The Admin API exposes `GET /api/v1/roles` and the browser uses `GET /bff/api/v1/roles`. Both support `search`, `page` and `pageSize`. A reader needs the current `roles.read` grant. In Scalar or Swagger UI, select the Admin API or Browser BFF document to see the corresponding operation.

## Acceptance evidence

| Requirement | Executable verification |
| --- | --- |
| FR-06, FR-11. Read persisted custom and reserved roles with current grants and literal, normalized search | `ProtectedDocumentHttpTests` changes the grants on one authenticated account, compares the two contracts with the operations that actually succeed, and pages through native roles on PostgreSQL and SQL Server. |
| FR-16. Document a closed, read-only projection on both versioned surfaces | `ApplicationDocumentTests` and `BrowserSessionDocumentTests` check the native schemas, permission, authentication, pagination, cache policy and filtering. `RoleDirectoryTransportTests` covers invalid downstream classification and projection. |
| FR-06, NFR-12. Navigate and page using the shipped workspace | `UserDirectoryBrowserTests` exercises role search, paging, restored keyboard focus and denial after grant withdrawal, then confirms that the same reader can still open Users. The deployed LocalDemo journey searches for Auditor under real runtime principals. |
| NFR-11. Preserve the existing verification gates | The full verification workflow and coverage results are recorded below. |

Local verification passed all 65 native core contract cases, 47 contract-tooling cases, the React tests and deterministic asset checks. The repository quality checker passed with its existing allowances. Architecture and test reviewers checked the grant boundary, canonical reserved names, preservation of custom names, keyboard focus and navigation, and coverage for grant withdrawal.

## Hosted acceptance on main

PR #175 merged at `7f882b71`. The merge tree matches the reviewed head `4dfae6ab`. All 149 hosted jobs passed together in attempt 3, including the final verification gate. [Pull request](https://github.com/mosesparadise/OpenIdentityAdmin/pull/175) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145701315317)

The original test reports contain 324 passes across the eight jobs below, with zero skips. Both registration jobs exercised the live role grant through the direct API and same-origin BFF. Each browser job searched and paged through persisted roles, checked focus, and confirmed that withdrawing `roles.read` cleared the table while Users remained available.

| Suite | PostgreSQL | SQL Server |
| --- | --- | --- |
| Applications registration | [141 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690823471) | [141 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690823578) |
| Accounts in Chromium | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690868008) | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690867987) |
| Accounts in WebKit | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690868040) | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690867970) |
| Deployed Aspire demo | [3 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690823425) | [3 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690823246) |

The aggregate verified 120 inputs and all 17 module coverage floors at 90% line and 80% branch coverage. [Aggregate coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145700453524)

In the first attempt, the separate SQL Server/WebKit application-clone sample timed out while reopening the clone form. Two isolated SQL Server/WebKit jobs passed with one and eight reopenings respectively. A partial rerun was cancelled because the coverage gate requires inputs from one attempt. The original sample then passed both cases in the full third attempt on the same feature commit. The first timeout’s cause remains undetermined. [First sample run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145679379450) · [Isolated comparison](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47523465611) · [Passing sample run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47521672545/job/145690823203)
