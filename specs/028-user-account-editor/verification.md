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

## Hosted functional verification

On `13a25a70` both PostgreSQL and SQL Server passed all 69 Accounts cases, including the six new editor scenarios on each provider. The first run identified a failure in the legacy fixture's password setup. The corrected fixture uses the repository's established native credential helper. The passing cases verify updates to a preexisting disabled, credentialed user, competing edits, protected targets, MFA expiry, permission withdrawal and audit rollback through the real HTTP transports. [PostgreSQL](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47328371741/job/145025705542) · [SQL Server](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47328371741/job/145025705602)

The same revision passed 60 native contract cases and all 47 Node contract cases. Both hosts reproduced their canonical exports under syscall tracing. TypeScript regeneration and compilation passed, and oasdiff found no breaking changes across the five documents. All 165 UI tests passed and the six committed client assets reproduced. [Contract verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47328936612/job/145027258477) · [UI verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47328371741/job/145025701032)

The hosted browser and deployed LocalDemo runs used the account-editor code at `13a25a70` and signed packages from Canonical's archives. Chromium and WebKit each passed nine Accounts cases on each provider. Both LocalDemo jobs passed three cases using the deployed runtime database principals. The six jobs reported 42 passes and zero skips. [Provider and engine results](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47329808231)

## Hosted browser setup

The previous UTC-day snapshot returned HTTP 502 or 503 for signed metadata and package downloads across multiple runners. Retrying that snapshot still failed on Chromium. Canonical's primary and security archives supplied signed Noble metadata, native dependencies and the pinned Chromium and WebKit builds. The hosted mirror selector now uses Canonical's current signed suite publications. Package indexes can change during the UTC day. APT still verifies the configured suites and signing keys, fails on index errors and restores the original configuration if setup fails. [Signed index probe](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47327907042/job/145023730799) · [Native package installations](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47328709647)

## Viewer dependency and integration

The original dependency gate identified two advisories in the selected Swagger UI bundle’s DOMPurify 3.4.17. npm returned IDs 1251466 and 1251537. Version 3.5.0 contains both fixes. On 4 December 2026 the latest stable Swashbuckle package and Swagger UI release still shipped an affected version. [Hosted registry query](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47324926996/job/145013765778) · [GHSA-qm7q-q8h9-jg8q](https://github.com/advisories/GHSA-qm7q-q8h9-jg8q) · [GHSA-hrxw-jjj6-2g2j](https://github.com/advisories/GHSA-hrxw-jjj6-2g2j)

PR #173 rebuilt the viewer with DOMPurify 3.5.1 and passed all 149 checks before merging to main. The account editor now uses that package. T004 covers the integrated editor and viewers on both databases and both retained browser engines, along with filtered contracts and aggregate coverage. [Merged dependency fix](https://github.com/mosesparadise/OpenIdentityAdmin/pull/173) · [Viewer verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47445647940)

## Hosted acceptance on main

PR #172 merged at `76d844a7` on 5 December 2026. The PR head `69c818ef`, tested merge `3f28c858` and squash commit share tree `5f61bf9ee15a71199053ea113df1978480664ef4`. All 149 jobs passed in attempt 2. [Merged PR](https://github.com/mosesparadise/OpenIdentityAdmin/pull/172) · [Final acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145501982254)

| Hosted checks | PostgreSQL | SQL Server |
| --- | --- | --- |
| Accounts HTTP | [69 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585439) | [69 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585452) |
| Registration and protected HTTP documents | [141 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585511) | [141 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585595) |
| Accounts Chromium | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488633229) | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488633296) |
| Accounts WebKit | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488633390) | [9 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488633376) |
| Deployed Aspire LocalDemo | [3 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585275) | [3 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585479) |

Both original registration reports include the successful live grant-change case. It checks directory GET, editor POST and private profile GET/PUT across the direct and proxied Admin API and the BFF document, including the browser-only proof operation. The coverage verifier accepted 120 distinct inputs and all 17 required modules at the existing 90% line and 80% branch floors. The aggregate archive has SHA-256 `f5c0dd5c8edc5c9a7f6776f734d86d48f882aac95f6fac0b029b4eb28eee7a0b`. [Coverage job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145499922871)

The generator update to minimatch 11.0.10 resolved GHSA-3924-r96c-gp9w. The npm audit, native contract export, deterministic TypeScript regeneration and all 47 Node compatibility cases passed. [Dependency review](../../eng/contracts/generator-compatibility.md) · [Contract checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488632134)

The first attempt timed out on reopening a clone form in the separate PostgreSQL/WebKit sample. Isolated jobs subsequently passed with one and eight reopenings, and the ordinary and clone samples both passed in attempt 2. The original timeout's cause remains unknown. [First attempt](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145471693155) · [Isolated comparison](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47458923821) · [Accepted sample job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47456570295/job/145488585402)
