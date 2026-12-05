# Custom role creation verification

| Requirement | Evidence |
| --- | --- |
| FR-06, FR-11, FR-12 | The two `RoleCreationHttpTests` scenarios run on PostgreSQL and SQL Server. They exercise bearer and cookie admission, read-only and write-only grants, MFA, role-specific antiforgery proof, native normalisation and the empty role. |
| FR-06, concurrency and recovery | Two names compete for the last available slot. The tests check one successful receipt, a conflict, exactly 128 roles and one audit. A forced audit failure must roll back the native role. An existing padded spelling occupies the same namespace. |
| FR-11, FR-16 | `UserDirectoryContractAssertions` checks status codes, payload fields, MFA and proof headers. `ProtectedDocumentHttpTests` exercises live grant filtering on API and browser documents consumed by Scalar and Swagger UI. |
| FR-06, NFR-12 | `RoleDirectoryBrowserJourney.CreateAsync` uses the shipped form, cancels, recovers from invalid input, and either finds the committed role by name or observes denied access. Provider browser journeys and the deployed LocalDemo share this path. |
| NFR-11 | The Node role-creation cases cover a delayed proof, an expiring session, receipt validation, post-dispatch uncertainty and single submission. The repository verification workflow exercises the supported providers, browsers and per-module coverage floors. |

Architecture review confirmed that creation holds the existing governance lock across the catalogue check, native write, authority recheck and commit. Review identified that a 401 can follow a committed write. The browser now asks the administrator to sign in and check the directory before another submission. Test review added a read-only actor who can still list roles and a stale-factor case with a live credential.

## Hosted acceptance

[PR #177](https://github.com/mosesparadise/OpenIdentityAdmin/pull/177) merged at `682e13cf` with the same tree as reviewed head `8c0216c8`. All 149 jobs passed together in attempt 1. [Verification gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145737153051) · [Per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145736232946)

| Role creation verification | PostgreSQL | SQL Server |
| --- | --- | --- |
| Native account and role transactions | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726384971) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726385164) |
| Protected documentary grants | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726385211) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726384950) |
| Shipped UI in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726463920) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726463973) |
| Shipped UI in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726464046) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726464089) |
| Deployed Aspire sample in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726384841) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47536872739/job/145726385015) |
