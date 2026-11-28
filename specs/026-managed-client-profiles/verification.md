# Managed client profile delivery evidence

## Managed web integration settings

PR141 delivered T001 at squash commit `d69b874a70b0c6fcad49a12584acd37acee2eaea`. CI632 tested source `150bc4c51683e20245e46d045b0e9e923cf911ec` and merge `ab4bec7edf3ac08f818d22cac857fbc52016ac2c`. The squash has the tested tree `521e1d7c83e5bdeb9ac74c8dffe7720ba0b68402`. All 149 jobs passed. The evidence review reconciled 143 original archives against their hosted hashes. [Hosted run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/44888506086)

The four editor journeys covered PostgreSQL and SQL Server with Chromium and WebKit. They checked keyboard expansion, the application’s exact client ID and current callback, exclusion of the issued secret, and clearing on page hide. Qualified manual accessibility and expanded-content theme assessment remain open.

The original reports contained 6,599 passing native cases, 149 UI cases and 47 contract tooling cases. All 17 modules met the existing coverage floors. The mutation review confirmed 161 causal kills with their baseline and restoration controls. These counts describe the tested source. They do not constitute a benchmark or release approval.

Both documentation viewers remain disabled. The approved internal advisory record retains the two open DOMPurify findings for the embedded Swagger bundle. Viewer activation requires verified patched assets and the remaining documentation activation checks. [Advisory assessment](../../eng/contracts/vendor/advisory-review-2026-11-21.json)

## Client profile storage

PR142 adds provider migrations and readiness checks for the expanded profile and
credential combinations. Existing confidential web records,
credential metadata and retirement history survive the upgrade. A downgrade
with a newer profile present fails atomically on PostgreSQL and SQL Server.

CI633 tested the stacked source `3450dc015a26e9eaf7b29deb8a826afd854c93c1`
at tree `dbc543359653ee51c7052d46680ee05606564dfb`. All 149 jobs passed.
The original persistence reports contain 42 passing cases per provider,
including seven affected cases on each. The managed request-cache expiry case
also passed on each provider. The independent reviews reconciled 143 original
archives, all 17 coverage floors and the 161 mutation controls. [Hosted CI633](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/44888508741)

After PR141 landed, resolving the task-register conflict against main preserved
that tree. CI638 tested source `113eb4822e5f99c76f4ce2f4057e413197e521cc`
at merge `04e379ec226e480d1a0bd6cb991a77197da913c8`. All 149 jobs passed.
PR142 squash-merged as `7461cdd72307b68cb102cb5598d6e88c1571e224`, with the
same tree. [Hosted CI638](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/44894745010)

The final run supplied 143 original archives. Reviewers verified 6,599 passing
native cases, all 84 persistence cases, 149 UI cases, 47 contract tooling cases,
all 17 module coverage floors and 161 causal mutation kills with passing baseline
and restoration controls. The rollback evidence includes a populated public native
row. The retirement history in the migration fixture is synthetic. The storage
increment does not activate additional client types in the issuer.

## Public native registration

PR143 squash-merged as `3453e98d03168acf672be71f4e10907a4fdba77a`. CI656
tested source `175ab8cc5fd361e97c4fe83b37ff5086eb1d51c8` and merge
`0790457a3456ff6acc254e9991d0ff8015009acf`. Both have the squash tree
`25fda44e845086f9a395e462cf8e3cac886a1bf4`. All 149 jobs passed on the
first attempt. [PR143](https://github.com/mosesparadise/OpenIdentityAdmin/pull/143) · [CI656](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46079293810)

On PostgreSQL and SQL Server, the native journey registered the application
through the BFF, exercised consent and exact callback and verifier checks,
completed the secretless exchange and verified scoped tokens and UserInfo.
It also exercised disablement, re-enablement and permanent retirement with
retained audit history. Device-level callback association is the installed
app owner's responsibility. [Integration guide](quickstart.md)

Review matched all 143 original archives to their hosted sizes and
SHA-256 digests. The reports contained 6,613 passing .NET cases across
123 reports, 150 UI cases and 47 Node tooling cases. All 120 original
coverage inputs reconciled to the merged lines and all 17 module floors
passed. The 25 mutation receipts recorded 161 expected outcomes with
passing baseline and restoration controls.

All 32 Accounts browser cases passed, including all 16 keyboard-enrollment
cases across both databases, both browser engines, light and dark themes,
and compact and desktop widths. The password and MFA error checks observed
actual focus after the deferred page scripts ran. CI655 did not record its
script timing. Its package-feed HTTP 403 and CI648's unclassified navigation
error remain in the run history. [CI655](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46075190867) · [CI648](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/44905368642)


## Public browser registration

PR146 squash-merged as `f551d6bd3a7161b992d45271ab94bbe6cb8d150d`. Source `daac6401a4724689792fba625e53312fd42b1181`, the hosted merge `8694d071b52e1896d871ee4d706d336bde5252f7` and the squash have the same tree `568484d9776b57c0bdd990f310630773d9d8f4d0`. CI683 attempt 1 passed all 149 jobs. [PR146](https://github.com/mosesparadise/OpenIdentityAdmin/pull/146) · [CI683](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46154762284)

Independent review matched all 143 original archives to their hosted digests and sizes. The 123 ordinary .NET reports contained 6,617 passing executions. The UI suite passed 151 cases and the Node contract suite passed 47. The 25 mutation receipts recorded 161 expected outcomes with passing baseline and restoration controls. All 120 coverage inputs identified the same build and attempt. The original reports contained 19 modules. Independently merging the line and branch data reproduced the coverage results for all 17 modules with required floors. Evidence receipt SHA-256 `50ada04c238adbc8b7236dbbf0d0da5aaeb81d214a52a44cb57c176b1fc0bc08`. Coverage receipt SHA-256 `c1312209c605c550e0bdeb07461155013f63a4eefccd94ecadba51dcb9fce455`. [Coverage job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46154762284/job/141021860614)

The hosted HTTPS journeys verified public browser registration, origin checks and token exchange on PostgreSQL and SQL Server. Separately, Chromium 151.0.7922.173 exercised the shipped administrator editor on both databases. When the origin contained a path, the editor focused the validation error and sent no application POST request. A corrected entry produced a CSRF-protected registration. A fresh read returned the distinct callback and origin and a null credential. The integration example showed the callback, S256 and authentication method `none`. Original local TRX SHA-256 `14778b0488514d963bf2cce3abc1c2dbdda00eef99df1a73480412b13b43b0c3`. [PostgreSQL journey](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46154762284/artifacts/15268565166) · [SQL Server journey](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46154762284/artifacts/15268535476)

The hosted run on `e8630f6` reached the coverage merge. GitHub reset the connection while the job fetched a coverage artifact. On attempt 2 the download succeeded, but the coverage verifier rejected inputs produced on attempt 1. All coverage producers and the verifier must run in the same attempt for this evidence to be accepted. [Original coverage job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46092831013/job/140843557372) · [Retry](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46092831013/job/141007762632)

Two real provider upgrade and rollback cases passed. Original TRX SHA-256 was `490e11c67dfb3611c80e259d8ee983bcf6888daf933bc54a59d6db4e72c35105`.

Two provider HTTPS journeys passed. Each registered two public clients through the protected BFF, exercised preflight and discovery, completed human consent and a credential-free S256 exchange, verified user-bound UserInfo, refused a different registered origin, and disabled the client. Original TRX SHA-256 was `95f1f4c8aae712d6fa3cf8ee7dabeea339b7ad8d1d11a0cf420c6696e9585c44`.

All 44 non-browser API contract cases passed. Original TRX SHA-256 was `6d3755245f3b06869815285583983d67b721510c915d072b96e0c7881798cb0e`.

The HTTP journey sends browser Origin headers with cookies disabled. Both cases in the first run ended on the first HTTP 204 when the buffered transport attempted an empty body write. The passing run omits the write for an empty capture. Interactive browser, CI and independent acceptance evidence are recorded separately when available.

CI660 stopped in test selection, mutation source prechecks, static import ordering and the Node contract inventory. The revised matrix accounts for one new HTTPS journey and one new persistence case per provider. Locally, all 93 selection cases and 47 contract tooling cases passed. The revised browser and native journeys passed all four cases on PostgreSQL and SQL Server. Original TRX SHA-256 was `8f075f4a3beadfa46079b91da5846e8736e87b8dfb8fd4c11518015963848aaa`. The broader upgrade suite passed all 16 cases, including guarded downgrade from each immediate predecessor. [CI660](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46086256328)


CI662 identified a PostgreSQL/WebKit timeout during the sample application
clone journey. The ordinary sample journey passed in that job. The clone
journey also passed on SQL Server/WebKit and PostgreSQL/Chromium at the same
head. The original timeout identifies the clone phase, which includes several
browser actions, without an individual failing call. The safe failure report
now includes both clone source filenames and line numbers. The existing
timeouts and assertions still apply.
[Original job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46088920210/job/140805139307)

A separate local Chromium 151.0.7922.173 run used distinct trusted HTTPS origins
for the client and issuer with Playwright 1.63.0. On PostgreSQL and SQL Server,
the browser read discovery and JWKS, completed password, MFA and explicit consent,
exchanged its S256 code and verified the ID token with WebCrypto. The signed
subject and the bearer UserInfo subject matched the independently read account ID.
PostgreSQL passed the first run. SQL Server initially stopped while reading JWKS.
A fresh SQL Server run passed with HTTP 200 for discovery, JWKS, token and UserInfo
and 204 for the UserInfo preflight. The first JWKS failure remains unexplained.
Original TRX SHA-256 was `8c47b17f30ca2b26ac08b0bc55c739c6b46d7276fafca4f3cc6a1ad495b5cb69`.
The observed SQL Server TRX SHA-256 was `511226d7ce85ce2bd77f26a07acedbf39ad3745cf1f1b3d7331e580c69f5fc53`.

CI662's SQL Server confidential lifecycle case ended at 62.184 seconds. The final
fresh token failed strict lifetime validation. Native issuance in this test used a
frozen fixture clock, while the independent validator used real elapsed time with
zero skew. The issued tokens inherit the authorization code's original 60-second
deadline. The PostgreSQL run of the same case passed at 38.672 seconds.

The long lifecycle scenario now uses the existing system-backed fixture clock.
Both provider cases passed locally, including strict lifetime validation, after
this change. Their TRX SHA-256 was `6d2bc492b07461dbb48fc66dea4bf79413aabd5c947af6510d4f555772dd4a36`.
The four local navigation diagnostic controls also passed with system Chromium
151. Their TRX SHA-256 was `b9f021b80adff04ef0883858ace93e76da490b99f726e577557801b86e099b7a`.

## Confidential machine clients

PR149 delivered the shared-secret machine-client profile for T003, the M04-B and M07-A client-credentials subset, and the machine integration example in T006. CI712 tested source `3b83527326ecae994a81b2071a1f3dd0f76160a9` at merge `806047dd4832c67a78da3204b77a7eb56152035b`. The squash commit `ff315aa73a115d11cc22b7f6c8aed4ded1c5ad70` has the same tree, `731ae9ce9739d7e63a7fd3b042424d54eef2e7ea`. All 149 jobs passed on the first attempt. [Implementation](https://github.com/mosesparadise/OpenIdentityAdmin/pull/149) · [CI712](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46169958824) · [Service integration guide](quickstart.md#confidential-machine-client)

The original PostgreSQL and SQL Server reports show the complete service journey. The protected BFF registered the client with a one-time credential. Unassigned scopes and incorrect credentials failed. After assignment, the service obtained separate signed orders and invoices tokens, each carrying the registered machine subject, its requested scope and one audience. The shipped orders API accepted the orders token. A request spanning both audiences failed. Credential replacement cut off new exchanges using the old secret, and disablement stopped new issuance. Offline resource validation can accept a previously issued token until it expires. [PostgreSQL journey](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46169958824/artifacts/15274601635) · [SQL Server journey](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46169958824/artifacts/15274264559)

In a separate Chromium 151.0.7922.173 run, an administrator signed in with MFA and used the shipped machine-client editor on each database. An expired date focused the validation error and sent zero application POSTs. Correcting it submitted one registration with the antiforgery header and returned HTTP 201. The administrator copied the one-time secret using the keyboard and cleared its display. A fresh read retained the profile, expiry and empty callback list, and returned no secret. Integration settings showed the client-credentials grant, HTTP Basic authentication and a secret placeholder. Native TRX SHA-256 `8397ca9b451114261b20d63ac54901e7ff82ef3a0c093cbeeed42952c8556742`.

An initial SQL Server probe stopped during Playwright inspection after registration returned HTTP 201. That run did not reach the secret-display or reread checks. Its sanitized exception did not identify the individual inspection call. The completed run inspected the visible output and used an authenticated GET to reread the registration. The earlier PostgreSQL run also passed.

Independent review matched all 143 original archives to GitHub's hashes. All 6,669 ordinary native cases passed across 123 reports. These retain the 6,617 test identities from CI683 and add 50 Host cases and two provider journeys. All 152 UI cases and 47 Node contract cases passed. The 25 mutation receipts recorded all 161 designated outcomes, with passing baseline and restoration controls. [Verification run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46169958824)

CI668 measured 6,098 of 7,668 authorization-server branch outcomes. CI712 covered 6,147 of the same 7,668 outcomes, or 80.1643%, clearing the 80% floor by 12 outcomes. The 49 additional outcomes cover the machine token's identity, issuance bounds and backchannel form. Independent recalculation from all 120 original coverage inputs reproduced the floors for all 17 required modules, with 19 modules observed. Coverage receipt SHA-256 `34a9c7590d15588a90b1d71ca6d68532f4cb4ba43bfb3b2236f8613180711ff5`. [CI668](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46092831818) · [CI712 coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46169958824/job/141078271957)
