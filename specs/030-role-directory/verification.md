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
| NFR-11. Preserve the existing verification gates | Hosted provider, browser and coverage evidence will be recorded against the reviewed commit. |

Local verification passed all 65 native core contract cases, 47 contract-tooling cases, the React tests and deterministic asset checks. The repository quality checker passed with its existing allowances. Architecture and test reviewers checked the grant boundary, canonical reserved names, preservation of custom names, keyboard focus and navigation, and coverage for grant withdrawal.
