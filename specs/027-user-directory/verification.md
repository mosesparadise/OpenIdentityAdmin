# User directory verification

## Scope and scenarios

FR-05 covers finding Identity accounts. FR-06 requires the caller's current persisted grant. The directory includes accounts without administrator enrollment. Each row exposes its opaque ID, username and enabled flag. This increment uses the existing schema.

| Requirement | Scenario and permanent evidence |
| --- | --- |
| FR-05, T001 | `UserDirectoryHttpTests` searches composed and decomposed username prefixes, literal pattern characters and mixed case on each provider. It checks page boundaries, exact fields and enabled and disabled targets. A malformed lookahead row invalidates the entire page. |
| FR-06, T001/T002 | The same HTTP suite checks live role and grant changes, missing browser authority, validation errors and stored-token expiry at both endpoints. `UserDirectoryTransportTests` independently checks bounded request and response handling and observation expiry. |
| FR-05/06, T002 | `ApplicationDocumentTests` and `BrowserSessionDocumentTests` generate native management documents. `UserDirectoryContractAssertions` verifies both operations, query parameters, permission filtering and data minimization. The browser bindings come from the generated BFF contract. |
| FR-05/06, T003 | `UserDirectoryBrowserTests` uses fresh password/MFA login, searches as an auditor and checks the table after removal of the persisted grant. `LocalDemoRuntimeTests` searches for the provisioned account through the deployed Users link and observes the filtered response. |
| NFR-12, T003 | React component tests exercise focus, expiry, denial, session loss, paging and browser-history restoration. Chromium and WebKit layout checks exercise the production bundle with synthetic responses. |

## Local results

The native contract exporter, generated TypeScript verification and compatibility comparison passed. All 60 core contract tests and 47 Node contract tests passed. The 35 focused Host cases passed, including all five new BFF transport cases. The React verifier passed all 159 cases with zero skips and reproduced the committed assets. Chromium and WebKit passed the component checks at 320, 768 and 1,366 pixels in light and dark themes.

Native test discovery found 3,159 administrator identities, including ten new provider HTTP identities and two browser identities dispatched to each retained engine. All five new HTTPS cases passed on each database. The real Chromium and WebKit journeys passed on both databases, for 14 local passes and zero skips. All six cells used the same test assembly. The full static analysis, formatting and selector controls passed. The provider tests use disposable synthetic accounts.

## Hosted runner setup

The first hosted run reached the 120-second Ubuntu index-refresh deadline on multiple runners while Canonical’s dated snapshot was serving signed indexes. The focused WebKit job reached the English translation index and the SQL Server sample job reached security package metadata. Both exited during setup. The runner now allows seven minutes for that single signed-index refresh. CI781 completed the focused WebKit index refresh in 2 minutes 48 seconds. [WebKit setup log](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46863141066/job/143397576574) · [SQL Server setup log](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46863141066/job/143397578138)

On CI781 the SQL Server sample WebKit runner took 17 minutes 20 seconds to provision its browser, including 12 minutes 18 seconds downloading packages. The 20-minute job limit interrupted the native test 15 seconds after it started. Browser jobs now have 20 minutes of additional setup allowance. Their native test steps retain the prior 20-minute limit, or 15 minutes for contracts. Other verify matrix cells and core contract jobs keep their existing budgets. [SQL Server sample timing](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46864248237/job/143401827614)

CI781 also stopped at the mandatory npm audit for the build-time contract generator. Its nested parser resolved minimatch 11.0.4, which matched three published advisory ranges. The reviewed dependency update pins 11.0.9 and updates the required nonrecursive matcher. [Contract audit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46864248237/job/143401968349) · [Dependency review and advisory IDs](../../eng/contracts/generator-compatibility.md)

CI782’s source scan classified a recorded digest of the public npm registry signing key set as a generic API key. Removing the redundant digest retained the registry key identity and package archive hashes. The pinned scanner then passed on the complete source snapshot. [Source scan](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46869357908/job/143419436851)

CI783 passed the source scan, the 60 native contract cases and the npm audit. The Node command exited with a failure. Its JUnit file was empty because the runner copied output only on successful exit. Local diagnostics identified a change in header selection for a numeric range in the patched generator dependency. The parser adaptation preserves the previous bounded set of destinations. The native Node reporter now writes its result directly. A regression test verifies that an ordinary failed assertion leaves a readable report and a failed process exit. [Contract job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46869799351/job/143421204270)

CI784 passed all 60 native and 47 Node contract cases, including the header-destination regression. Its PostgreSQL sample Chromium job timed out waiting for consent after the independent browser submitted its MFA factor. Both Users demo searches passed. The sample failure identifies the stage only. Inspection of the sample fixture found that it could wait for an unused TOTP after the ceremony had begun or select a counter about to leave the acceptance window. The fixture now prepares before sign-in, selects a fresh code that remains valid through the next counter transition, and records the HTTP status of its single submission. The oracle checks passed locally. [Core contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46875294358) · [Sample Chromium report](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46875294358/job/143440085952)

On CI785 all four deployed sample jobs passed. Their ordinary and clone journeys recorded all 16 expected factor redirects. A separate PostgreSQL/WebKit lifecycle runner reached its 420-second deadline during Ubuntu index refresh, after fetching 52 entries including translations and command-search metadata. No browser test ran in that job. Disposable runner configuration now omits those two optional index types. On an isolated Ubuntu 24.04 installation, APT 2.8.3 planned 36 targets for each refresh after the change, down from 84. The four signed release requests and all 32 package indexes matched the original plan for both the initial update and the later browser installer. [Lifecycle runner setup](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46879810075/job/143456039150)

## Using the directory

In the Development administration workspace, sign in with a current `users.read` grant and select **Users**. Enter the beginning of a username under **Username starts with** and select **Search**. An empty search lists all matching accounts in username order. The page size selector and **Previous** and **Next** controls navigate larger results. **Disabled** describes the target account's enabled flag. Other account and credential details remain private.
