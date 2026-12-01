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

## Device polling and managed key storage

Four local migration cases passed, covering PostgreSQL and SQL Server. They
exercised conflicting writes to the same device window, early and on-time polls,
rollback of the clock, exact expiry, old key rejection after replacement,
same-key relabeling, and repeated assertion IDs across revisions. SQL Server
was tested with a 400-character application ID. Both guard a populated
downgrade and preserve predecessor data across an empty round trip.
These tests exercise storage directly, outside of public protocol endpoints.

Two additional provider cases created a real OpenIddict public device application,
an anonymous native authorization, and linked user and device code entries. The
polling store matched the managed and native application, the original scope set,
the two native token types and their common authorization. A poll through the
native reference ID committed a five-second interval increase. A fresh scope saw
that increase and refused the disabled registration. The fixture used a fixed
protocol clock for interval boundaries. Public verification and redemption are
still pending. PostgreSQL and SQL Server TRX SHA-256 was `8e9ecbf6ff10d90e6e91ed548b5c7166d096fa4bb527ef9865a58642094afd91`.

The original client ID, presenter and request scopes are also checked against the
user-code principal. The persisted code entries must be anonymous, and assigned
catalogue scopes are read under the same lock. Both provider cases passed these
checks. TRX SHA-256 was `eac5b93437ef66308eb3dcfd567aae4a39048fd19d3573cdcc56234c4ec98afb`.

### Device authorization code generation

OpenIddict 7.7.2 generated the anonymous device and user codes, their shared authorization, the opaque client references and the verification URI using its installed sign-in dispatcher. PostgreSQL and SQL Server both persisted the original pair under the same transaction as the polling window. The first early poll used the actual returned device code and the committed slow-down was observed through a fresh database scope. Disabling the registration then refused another poll. The fixture captures the native response before HTTP formatting. Human approval and single redemption remain open. Both provider cases passed. Original local TRX SHA-256 `75da3741e1629c664e7bef0af012507bcfb5123e22b2f4521a803c261211e939`.

A further two-provider run used the actual emitted device code in a paced native token request and received `authorization_pending`. A separate native verification request resolved the emitted human code. OpenIddict then committed the refusal, and the next paced token request returned `access_denied`. The cadence transaction and native authentication each had their own database scope under the original poll request. This component check exercises no browser approval or token delivery. Both cases passed with zero skips. Original local TRX SHA-256 `bfe6725a6ee1d32343e8ed8a774e630307cb8b748b993b69ff3d5570202487f6`.

### Native device approval and redemption

Two further tests approved actual emitted user codes after a synthetic account decision. The managed verification handler acquires the governance lock before native user-code redemption and rechecks the stored registration revision, assigned scopes, native code pair and retained window before OpenIddict protects the approved device payload. Approval at 30 seconds retained the original ten-minute expiry. An unrelated advance to the registration observation time left the pending device request usable.

A fresh database scope read each committed device entry and independently checked the original native identity, authorization, authenticated subject, approved status and exact expiry. The linked user entry was redeemed. A paced first exchange produced an access token for that subject. Reuse produced the native token error response `invalid_grant` with no access token. A second approved code was held until its original expiry and obtained the expired polling decision. Once expiry is observed, rolling the clock backwards cannot reopen that window.

The PostgreSQL and SQL Server component cases passed with zero skips. The test boundary begins with a synthetic authenticated subject and ends at the native response. At this component checkpoint, public device enrollment and the HTTPS human verification journey were still outstanding. Original local TRX SHA-256 `b9de9cdb9e9435ffe79f916ea0671bbe8337f2408a7f4c425fb662222363d68b`.

Both cases passed again with the native end-user-verification filter on each approval handler. Other endpoint types do not instantiate the device handlers. Original local TRX SHA-256 `436ce34c5fe3ba9414c5e02cadf127ea37451e992fda48408f1b826e88dc4b3c`.

### Device storage acceptance on CI693

Both hosted persistence jobs and static analysis passed. The PostgreSQL email-consent mutation stopped at an equality assertion after enrollment. The report identified the selected method and omitted the failing source line. The required marker was absent. Its ordinary PostgreSQL case passed in 5.872 seconds, and all eight unmodified consent cases passed locally on PostgreSQL and SQL Server (TRX SHA-256 `2a103862cc2986a42cf653535d1a0a13c703ef11e9e674c0bf62775bbba69901`). The same mutation passed on SQL Server and on PostgreSQL in CI683 and CI696. The diagnostic receipt now retains a bounded line number when the stack identifies the selected test in its own source file. [PostgreSQL mutation job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46156024584/job/141012944030)

The PostgreSQL/WebKit clone case reached the sample’s profile endpoint. The sample logged entry and completion about 82 milliseconds apart. The browser then timed out waiting for “Current profile received.” The original report does not establish the response status or what the browser rendered. The ordinary sample passed. The clone also passed on the same database and browser in CI683 and CI696. The resource check now observes the response to the keyboard-submitted profile form, records its HTTP status, and verifies the visible result. [Clone job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46156024584/job/141012945008)

Seven local Chromium controls with synthetic form responses verified that the check accepts a successful main-frame submission, including after an earlier denial. It rejected HTTP 401, denial results, an unrelated origin and an iframe submission. The controls used the sample’s form and result markup. Original TRX SHA-256 `a0f3bbca3c5dcf0873a51295a49fe0f3bc9a2c0db5ea58723710cebf84651b7a`.

The SQL Server managed-issuance partition reached its 660-second deadline. Its partial stream contained 70 of 73 expected case identities and no final report. The same partition had taken 632 seconds in CI683. The disclosure partition took 196 seconds. The token-claim and token-publication classes and the native and browser UserInfo journeys now run in the disclosure partition. Per database, issuance runs 59 cases and disclosure runs 30. Together they retain the same 89 case identities, once each. Both partitions retain their original deadline. [SQL Server issuance job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46156024584/job/141012945113)

## Public device verification

Feature 026 T004 covers the device verification portion of FR-02 and roadmap item M07-B. The public entry is `/connect/verify`. The user types the displayed code on the issuer, completes password and MFA, and sees the application name, client ID and scope disclosure before approval or cancellation. The issuer never sends the decision to an application callback. The device uses an independent HTTPS client and retains its original ten-minute code deadline.

`PublicDeviceJourneyTests` starts from a device registration created through the real OpenIddict manager and managed policy. It exercises the shipped Razor forms, rejection, pacing, real token issuance, replay and UserInfo. This earlier run prepared the device registration directly. The administrator enrollment journey below supersedes that setup. The independent browser run used Chromium 151.0.7922.173 and synthetic accounts. Hosted checks, broader browser coverage and release acceptance remain separate milestones.

The Release selection combining `PublicDeviceJourneyTests`, `ManagedJourneyTests` and `BrowserClientJourneyTests` passed 10/10 with PostgreSQL 18 and SQL Server 2022. The device tests exercised identity-only and assigned `email orders.read` requests, verified both token signatures against public discovery keys, checked the resource audience and email destinations, and read the expected subject and consented email from UserInfo. Approved devices redeemed after the five-minute human deadline. The separate device received `access_denied` after cancellation and `invalid_grant` on a second redemption. Original TRX SHA-256 `c1eca96a77b4a5f83fb1577610e5fe185081dbdcaf4cbb042e207c9e5513b77c`.

Four provider upgrade and retention cases passed. They verified the exact predecessor schema, populated downgrade protection, the fourteen-day retention floor and eventual cleanup past a full page of held windows. Both provider models matched their migrations. Original TRX SHA-256 `1f5209a72413fa724622611f15a84ff4ea0d7063e9a493c9875c143c171b91e0`. All 2,135 host tests and 93 selection controls passed. Native test discovery matched all 3,125 reviewed administrator identities. The scenario, documentation, size and literal checks passed. Host TRX SHA-256 `cdee5b8da6da4c1620a44f97622918848bf78bd5cc125f3e25778d451e72898d`.

Independent browser review reproduced an HTTP 400 on both databases when the initial page suppressed the browser’s Origin header. The entry form now uses `strict-origin` and verifies a genuine issuer-origin POST. The corrected Chromium run covered the visible password, MFA and consent pages and one-use redemption from a separate device client. The WebKit binary was unavailable locally after its download returned HTTP 403.

The final scoped public-device HTTPS run passed on both databases, including re-entering the same code in the original browser at consent. Original TRX SHA-256 `c5411d949062c46185d7a3dd0e0a482b17d583e6c3a16e88135124ca586ee586`. The independent browser receipt records the two provider cases, tested source, Chromium version and original TRX digest. The later missing-native-ID guard precedes the lookup and leaves the successful browser path unchanged. [Chromium receipt](evidence/public-device-chromium.json)

## Administrator device enrollment

Feature 026 T004 and T006 cover FR-02, FR-03 and FR-09 through the application editor, the protected v1 endpoints and the issuer. The Release `PublicDeviceJourneyTests` passed on PostgreSQL 18 and SQL Server 2022. Each case created the device through the authenticated BFF, assigned the email and API scopes through the administrator API, renamed it, and used its registered identity for password, fresh MFA, approval, cancellation and one-use redemption. The approved requests verified discovery signatures, audience and UserInfo. The tests also observed rejection of a missing CSRF header, a duplicate client ID, a device callback edit and a stale version.

Disabling the device stopped issuance and enabling it allowed a new sign-in. A second device obtained a pending code pair before permanent retirement. The API retained its application details and job and reserved its ID. The issuer denied further issuance and redemption. The production worker revoked the original user-code entry, device-code entry and authorization on each provider. Original provider TRX SHA-256 `adc815c0ff4af1054f17242a296c181130fde6b23e97b1b63d69a719ac6c446c`.

The 44 .NET contract checks verified the closed two-field registration schema, response details, ETag, access policy, browser CSRF and cache headers. Both production hosts regenerated their default inventories with zero network effects. The generated browser contract and TypeScript passed regeneration, and the contract comparison with the parent reported zero breaking changes. All 47 frontend contract tests, 152 UI tests, 94 core tests and 2,135 host tests passed. Both providers passed the four migration-history checks after the previous draft’s device-verification migration was added to the expected history. This increment requires no schema change.


Four existing callback-profile edit scenarios passed through the bearer API and browser BFF on both providers. The 93 test-selection controls passed, and the native administrator inventory matched all 3,127 reviewed cases, including both device editor browser cases. The repository code-quality checks passed.


The tracked Chromium editor cases passed 2/2 on PostgreSQL and SQL Server. They switched from a callback profile to a device, checked keyboard validation and focus, inspected the actual CSRF-protected create request, and opened the saved client’s device integration settings. They used Debian Chromium 151.0.7922.173 with the local fixture certificate trusted. The tests bind the administrator sign-in to one fixture instant and synchronize the observation clock with the browser before opening the editor. Earlier attempts encountered local certificate trust and timing failures during administrator sign-in. Browser TRX SHA-256 `854d869f6e0613623e40d817fc66181f49c025edf903c004a7f7160f97e86b0a`.

## Integrated device authorization

PR152 combines T004 storage, human verification, polling and administrator enrollment with the machine profile delivered by PR149. The device requests a fresh pair and polls after exactly 600 seconds on the issuer fixture clock. The test requires the OAuth `expired_token` response. A separate, approved device calls the shipped orders API using its signed `orders.read` token. The machine and device journeys use the same resource validation. [Two-provider device journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/PublicDeviceJourneyTests.cs) · [Resource verification](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/OrdersResourceTest.cs)

On the integrated implementation, both provider device journeys passed with the original expiry, one-use redemption and orders resource checks. The covered four-case run also passed the SQL Server machine journey. The PostgreSQL machine case lost its connection at administrator sign-in. Its original report records three passes and one failure, SHA-256 `cc8fbbad569cf46b3e674f82b9a7e9b56330708abc1a354a04d6201b7765b4fc`. The preceding four-case run passed all four before the device validation helpers were extracted.

All 130 native device tests passed, including the original authentication receipt, frozen form, prepared claims, and exact response returned to the device. TRX SHA-256 `f69c1547c8cafdc6834f2186e8f6d0dd2055cd2ddea3a9c78f0961070f6466ef`. The 44 core contract tests, 47 frontend contract tests, 153 UI tests and 93 matrix-selection controls passed. The browser contract regenerated cleanly and the compatibility check compared five contracts with main at `37ec8497`.

### T004 acceptance on main

PR152 delivered T004 for FR-02 and the device portion of FR-09, M04-B and M07-B. CI719 tested source `85cc24f6ec393a6ad54c848cea574b3147bd3bb6` at merge `ec1b0cff98759e3b64865a9990b34928b98e8a8b`. The squash commit `41fff253be0919c252ac5e7a8208109183f22bd7` has the same tree, `a07921d0ecaa4ff731c2bb83991c33c71b2f4382`. All 149 jobs passed on the first attempt. [PR #152](https://github.com/mosesparadise/OpenIdentityAdmin/pull/152) · [CI719 acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46188609526/job/141125671818)

Both provider issuance reports contain the complete device journey and the existing machine journey. The device used its administrator-issued registration for password, fresh MFA, consent, refusal, polling, expiry, one-time redemption, UserInfo, the orders API and retirement. All four hosted device editor cases passed across Chromium and WebKit. The PostgreSQL/WebKit sample clone that timed out on CI711 passed on CI719 with its existing navigation deadline. CI711's timeout cause remains undetermined. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46188609526/artifacts/15280813616) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46188609526/artifacts/15281835541) · [WebKit sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46188609526/artifacts/15280218666)

Independent review verified 143 original archive digests, all 6,807 ordinary cases in 123 native reports, and all 161 expected mutation outcomes in 25 receipts. Each mutation also passed its baseline and restored controls. The native and mutation review receipt has SHA-256 `355a288c7197a89d5f77a81da91ed260956d67f740d3f5ed7cb9431a98510807`. All 6,669 prior ordinary executions were retained. The 138 additions comprise 130 host cases, two provider upgrades, two device journeys and four device editor cases. All 17 required modules met their coverage floors. The authorization server covered 8,181 of 8,753 lines and 6,640 of 8,240 conservative branch outcomes (80.58%). Recalculation from 120 original coverage inputs reproduced the hosted bounds, SHA-256 `7e421907bebe8ec6197744978baac92669f3ca58fdda68095a553068f09d28e6`. [Hosted coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46188609526/job/141123570977)

Two isolated local runs on the integrated binaries passed all four device and machine journeys, including the earlier PostgreSQL administrator sign-in. The ordinary TRX SHA-256 was `e8a7c3caeb8dd8253974b330a0acf329957290a71e0fe8320eef0ab2b268f075`, and the instrumented TRX SHA-256 was `27dab90353473e91c017d9f66755bfa685b74fb91ca9feec82b1d3ebaba19937`. Independent Chromium 151 verification exercised both the administrator editor and human code-entry, MFA and consent on each database. The initial SQL Server editor case timed out at administrator sign-in. Its isolated repeat passed with the same binaries. Both providers served the checked-in browser script. The sanitized browser receipt SHA-256 is `ac3b8ce556d5a39e74c4cc177b2c64bcfd64d15f170d19df21ce3b8c3dc9bce6`.

## Native managed client assertion consumption

PostgreSQL and SQL Server each accepted exactly one of two concurrent native
authentication requests carrying the same signed client assertion. Each test
created a local RSA public-key registration with the real application manager,
used its private key only in the test client, and dispatched native token-endpoint
authentication. The losing request received `invalid_client`. Independent
operations also verified the signed bytes against the registered public key and
checked the persisted receipt, fingerprint, time bounds and sequential duplicate.
Both provider cases passed. Original TRX SHA-256 was `504cdfd8237941a9a256486a04cc55c237639fdb74e1b968dfce6703499e72d4`.
The composed provider test covers authentication. The key-management HTTP surface
and authorization of the resulting access-token response remain separate work.

The internal management operations now register confidential web and machine
clients directly with a public key. They generate no shared secret. The API
operation requires current write and credential permissions and recent MFA on
registration. Replacement requires credential permission, recent MFA, confirmation
and the current application version. The provider authority cases passed. They
checked stale versions, loss of credential permission and the MFA expiry boundary.
The operations have no versioned HTTP, BFF or editor entry point yet.

Both databases retained an audit detail for each registration and replacement.
The committed detail links its audit ID to the previous and resulting credential
revisions and the public-key fingerprint. The old signing key and a spent
assertion ID under the replacement key were refused. A fresh signed assertion
succeeded. The replay store reclaimed expired entries for the same client and
accepted fresh proof after the retention cutoff. Downgrade protects populated
key audit history. Eight provider migration and compatibility cases passed.

| Local evidence | Original TRX SHA-256 |
| --- | --- |
| PostgreSQL and SQL Server API mutation authority | `824ea13fce2f81dd4720c8ec981c02c4ad9ae5f5085e366a56621dea5052fe0e` |
| Committed rotation history and credential use | `070fc3f19fa4201d418426de6496e1a3ec1116b008f5c80c7c0f2a2cf8f66891` |
| Provider migration and compatibility cases | `be431df7c76926178979db1937dff94952215ef162f771151a5b4943134e9430` |

### Keyed machine registration and token issuance

Separate real HTTPS runs registered a synthetic service through the versioned bearer API and through the cookie-authenticated BFF. Both PostgreSQL and SQL Server accepted a signed client assertion, issued only the assigned machine token, and served the Orders sample with that token. Both routes recovered the current ETag via GET. Rotation refused the previous key and refused a previously consumed identifier under the replacement. The replacement could sign a fresh request. Permanent retirement accepted the keyed application, retained its native configuration and linked revocation job, and prevented fresh issuance.

A scoped test advanced the clock by 61 seconds while the original HTTP parent disposed, after the native token was committed. Both providers withheld the response at the assertion deadline. The independent token and registration lifetimes still exceeded that deadline. The test used the real dispatcher, credential storage, response transfer and sample API.

All 44 non-browser contract cases, 47 Node contract tooling cases, 152 UI cases and 93 test selection cases passed. The generated browser contract documents cookie authentication, antiforgery and a strong ETag for rotation. Key registration requires both grants and recent persisted MFA. The editor handles only public RSA parameters and uses key-specific integration settings.

Original local reports

- `keyed-machine-retirement.trx` — SHA-256 `5ed6b3e346a213ffb7ef2500c65640fb9e509585e897d47fd812216373c3cb0d`.
- `keyed-machine-browser-lifecycle.trx` — SHA-256 `010129ee70b83853994f02371982b15b89a451c85305a3584c373b8850f60c62`.
- `key-browser-contracts.trx` — SHA-256 `88c8c1ad5bf67762d5e67481da6cadba0d13faef74354ce2886cb67babe2d602`.

### Public key registration in the browser editor

An independent real-browser run covered PostgreSQL and SQL Server with system Chromium 151.0.7922.173 and Playwright .NET 1.63.0. On each provider the administrator completed password and MFA sign-in, focused the validation summary for a missing key expiry, registered a public RSA-3072 key, confirmed replacement, and reopened the saved application. Both mutations included the session antiforgery value and only public key material. Replacement supplied the original strong ETag and returned revision two. Details showed the new expiry and the service's RS256 authentication settings.

An initial observation failed after both registrations returned 201 when the probe tried to inspect a no-store response. The second run observed the rendered editor, submitted request headers and persisted details. Both provider cases passed without skips. The tested application and administrator fixture sources matched commit `19fbe1bf`. Original passing TRX SHA-256 `16a5dfd6e6822f4bd7b5d5af6b9d3fc7c503c0722d06bb89c9c259a74d4120d9`. Independent receipt SHA-256 `d84661e3015ee8fdd53f7d4505ef17eb660b8baf0d674dc38686964bc57ca623`.

### Integrated machine and confidential web key verification

PR150 covers FR-02, FR-03 and the machine and web portions of FR-09. The administrator registers a public RSA key through the application editor or versioned API. The confidential web registration also requires its HTTPS callbacks. The test client retains the private key. Changing the key requires both management permissions, fresh MFA and the current application version.

Four HTTPS journeys passed on PostgreSQL and SQL Server. The machine clients used signed assertions to obtain a service token for the sample orders API. The web clients used password, MFA, consent, S256 and their registered callbacks. The tests verified the signed ID token, UserInfo and access to the orders API before and after rotation. They also checked that an old key, a previously consumed assertion identity and a redeemed authorization code could not complete a new exchange. The original TRX SHA-256 is `74eb9927ea86d5a4cc70554169653195330ae6f671476f778b9c24ce26986be4`.

Six local persistence cases passed across both providers, covering the populated device migration predecessor, audit history and native assertion consumption. The upgrade TRX SHA-256 is `7f46d3a03f47a22b3def026a5f930213e7885cef7c7b4d57b1c9b827ddf24dc6`. The history TRX SHA-256 is `220cfb354e051716c175d172bd4e65f16e4ce2f15dabfd55713cf9b2f5e5a204`. The four editor failures on CI718 shared a changed heading during secret replacement. The editor now preserves “Replacing secret…” and identifies public-key rotation separately.

The 155 UI tests, 44 native core contract cases, 47 contract tooling cases and 93 test-selection controls passed. All five generated contract documents passed compatibility comparison with main at `b10bff89`. An independent comparison of the compiled Administrator discovery output matched all 3,133 checked-in test identities and traits. Its PostgreSQL and SQL Server nonbrowser partitions contain 1,435 and 1,540 cases respectively. [Integration guide](quickstart.md#confidential-web-application-with-a-public-key) · [PR #150](https://github.com/mosesparadise/OpenIdentityAdmin/pull/150)

The first integrated Chromium run on both databases completed machine registration, rotation and readback. It completed the same steps for web registrations, then returned HTTP 409 when saving a changed callback. The writer admitted key registration and rotation but omitted ordinary callback edits for the keyed web profile. The correction uses the existing versioned edit path and verifies the approved public key and credential revision after saving. The permanent provider journey now exchanges its second authorization code through the newly saved callback. The original browser TRX SHA-256 is `aa503fb1d580893360a1be6e95435c410a576b16bae1aa78ddfa9086311319fa`.

The corrected editor passed on Chromium 151.0.7922.173 with Playwright .NET 1.63 on PostgreSQL and SQL Server. Each browser completed two registrations and two rotations through the authenticated BFF, saved the web client's new callbacks and display name, then reopened the saved registrations. The version was 2 for the machine client and 3 for the web client. Both browsers served the checked-in script with SHA-256 `a097094eccd085b2cbc3a8d1b0603640572a5e09153f0556450cd348a707f2fa`. The corrected Chromium TRX SHA-256 is `5ed19807df0a46638990bec9e84bf4798551e4324b800a21473afef1b282cddc`. The sanitized receipt SHA-256 is `a24dd29124f13c89bde801ac2f637a9584104b9c5c6a23d4bda8f25c6fa7b58a`.

Ordinary and instrumented native runs each passed all four integrated web and machine journeys on both providers. Ordinary TRX SHA-256 `cb8f24c6675c926d750a278da0404e6472113f012df43a3f22a08ecfa2ec88b8`. The web journey used the newly edited callback for a successful second code exchange with the replacement key, verified its signed tokens, called UserInfo and accessed the orders API. TRX SHA-256 `3a48dce319240d6b71ae9b3aaa873840bf13e4d7e5dcfeae6405d94f9199c090`. The full unit partition passed 2,608 cases, including all 2,391 Host cases. The 33 added keyed web transport cases cover the signed form, original native proof and registration recheck. The Host TRX SHA-256 is `1a3a5aba65f6995c3cb399d932df44bb60cfb5cff15defb1fdd5744b77a91aad`.

CI723 reported six import-order diagnostics and one unused import in static analysis. The revised source corrects all seven. [CI723 static analysis](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46194808924/job/141133540038)

The revised solution built with zero warnings and errors, passed the formatting and code-quality gates, and rejected all three seeded static-analysis controls. Four existing versioned Admin API cases passed on PostgreSQL and SQL Server with additional checks for missing or mismatched registration fields, key replacement preconditions, exact credential metadata and disagreement with the stored key approval. TRX SHA-256 `7f0f5674b8c14ddb0171ba3c9f9ae2b6c2de3e6898029d99b352cbf9dcc0e35d`.

### T005 acceptance on main

PR150 delivered the public-key portions of FR-02, FR-03 and FR-09 for confidential web and machine clients. CI724 tested source `638a2131dbf8f698ac1f711155670c6ee83f6d3f` at merge `ddab0376ea86ab135e8ea6af191f9393b278ed3e`. The squash commit `1f79cb7d5ea12b39fa10bd362f4d58cb70a23ed8` has the same tree, `f46af4c20826ef9435650412c8f4e310494c3526`. All 149 hosted jobs passed on the first attempt. [PR #150](https://github.com/mosesparadise/OpenIdentityAdmin/pull/150) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46196544766/job/141149733980)

The PostgreSQL and SQL Server reports each contain one keyed machine journey and one keyed confidential web journey. Both clients obtained tokens accepted by the orders API. The web journey used user MFA, consent and S256, validated the signed ID token and UserInfo, then completed another exchange through its edited callback after key rotation. The issuer refused retired keys and previously consumed assertion identifiers. All six earlier CI718 regressions passed under their original test identities, including both browser engines for the editor, the SQL Server device/key upgrade and the PostgreSQL AppHost restart. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46196544766/job/141140331365) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46196544766/job/141140331443)

Independent review verified 143 original archives against their hosted hashes. The 123 native reports contain 6,887 passing executions, retaining all 6,807 from CI719 and adding 76 Host cases and four provider journeys. The UI passed 155 tests. The contract reports passed 44 native core cases, seven cases on each of Chromium and WebKit and 47 Node cases. All five exported OpenAPI documents matched the hosted originals. The public-key request envelopes and JWK schemas specify closed objects. The two reused nested application input schemas omit that constraint in OpenAPI, although the runtime rejects unknown fields. Across 25 mutation receipts, all 161 mutations had the expected failing control and passing original and restored controls. The hosted producer retains sanitized mutation receipts. The native and mutation review receipt SHA-256 is `fac621bffbc6717ecc739b799c66456fa7e3700271515ddd35dc6da5abfb2903`. [Hosted evidence](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46196544766)

All 17 required modules met their existing line and branch thresholds. Independent recalculation from 120 source-bound original reports reproduced the hosted results, including 6,808 of 8,446 conservative branch outcomes in AuthServer and 1,366 of 1,673 in Admin.Api. The coverage reconciliation receipt SHA-256 is `dcca54f195a9f434072792a75e3c2a25394df572d04a10ea6d143d9e71f6df02`. The direct keyed editor journeys on both databases used Chromium as recorded above. The next task is the remaining permission-aware documentation and integration work in T006. [Hosted coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46196544766/job/141148880279) · [Task register](tasks.md)

## Permission-filtered contract generation

The projection uses the current source session, credential deadline and persisted
permissions under the management reader transaction. It extracts operations carrying
the caller's required grants and follows the local schemas and security schemes that
the result references. The browser session and antiforgery helper operations have
no permission declaration and are omitted. The full source document is preserved
for subsequent readers. The protected documentation routes remain dormant.

The vendor review matched the Swagger UI 11.0.1 embedded bundle to swagger-ui-dist
5.34.1, including its DOMPurify 3.4.17 runtime. The published source map still
mismatches the running bundle. Scalar.AspNetCore 3.3.0 matched the standalone
asset in @scalar/api-reference 1.85.0. Complete bundled component provenance
and license decisions remain outstanding for viewer activation.

Local Release verification passed all 44 non-browser contract cases. Two
provider cases used actual PostgreSQL and SQL Server source sessions, current
grants and native token records. They checked loss of a grant, shortening the
persisted token expiry, and refusal after the reader transaction had disposed.

CI663's PostgreSQL confidential lifecycle test reached its final fresh exchange
at 63.373 seconds. The issuer used the test's frozen clock and the independent
validator reported that the ID token had expired. SQL Server passed the same test
in 50.287 seconds. The scenario now uses an advancing clock for its real-time
journeys and retains the original 60-second code deadline and strict validation.

The targeted scenario passed on both providers using the elapsed issuer clock. Original local MTP report SHA-256 `ed6b1a98853ad90d6fa1a8c1ad0f94d4c5ec36efd347486bd2764334cd563ba2`.

CI663 ended cancelled with 138 successful jobs, nine cancelled jobs, the PostgreSQL lifecycle failure and the resulting aggregate acceptance failure. [Hosted run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46089739250)

### Contract visibility across the five profile drafts

A local integration checkout combined this projection from `ce49ebde` with the profile implementations at `7097a8c`. Both the real versioned Admin API and the cookie-authenticated BFF generated their contracts in the test. A reader could see none of the four protected registration/rotation operations. An application writer could see the browser and shared-secret machine registrations. A credential operator could see rotation. Key enrollment and its request schema were visible only with both write and credential permissions. Both API and BFF cases passed. The additional cross-branch assertions were local to the verification checkout. Original local TRX SHA-256 `816a46b80b88632a0223f221ef34c55de136fad4510dffd42466f113d945ea87`.

## T006 contract and HTTP verification

The integration guide and editor cover seven registrations. Web clients support a shared secret or a signing key. Browser, native and device clients are public. Machine clients support a shared secret or a signing key. The editor build, type check and generated asset check passed, and all 155 editor tests passed.

The native Admin API and browser BFF generators now describe the same field restrictions that the registration handlers enforce. Regression tests failed on both generators before the nested web and machine schemas rejected additional properties. Regeneration added the restrictions to the enabled browser contract and preserved its TypeScript types. On both PostgreSQL and SQL Server, sending a nested unrecognized field returned HTTP 400 and preserved the stored registrations and audit count. SQL Server passed in the first run. PostgreSQL completed on the same source after its first database initialization exhausted temporary disk space. Original TRX SHA-256 values are `b63ffd781211d8abadc9d6e7564ac9c2be1bf28a243222a933481bd120d0a5d8` for the first run and `a57976386c46ad0ad016a453108b4134f9b4079e609aceb88a3658ed79d1c8f6` for the PostgreSQL rerun.

A native generator probe reproduced missing versioned services on fixed document routes. Applying the versioned document convention to the exact route in each host made the API and BFF outputs match their respective native generators. The 56 core contract cases then passed on the integrated source, alongside 47 Node cases, the type-generation comparison and all five compatibility comparisons against main at `2b5251d0`. The core TRX SHA-256 was `c022956c74a7f22d7e9cd132004c80595c1eebf5047d7e21a18799f61fd2bfdd`. This checkpoint preceded the renderer package upgrades.

### Independent expiry limits in the documentation proxy

A genuine PostgreSQL administrator login exposed an intermittent HTTP 503 on a protected Scalar page and on the proxied Admin document. In the failing browser read, the API returned HTTP 200 with a valid document in 557 ms. Its signed source deadline was one second later than the BFF’s independently calculated OAuth credential deadline. The proxy treated that ordering as invalid. The request was inside its five-second budget. The original diagnostic TRX SHA-256 is `a7bda12b0f11080fddd5fb932f5911cbe910a47e71781f9564ea3ce452dd7248`.

The proxy now verifies the upstream timestamp and uses the earlier of the two deadlines. It still rechecks the retained cookie generation, credential and session before returning content. Two deterministic transport cases cover each possible ordering at a one-second difference. All 13 focused transport cases passed on the corrected implementation.

The corrected API and BFF then passed the joined HTTPS test on PostgreSQL in 42.410 seconds and on SQL Server in 75.752 seconds. Each provider used a real password and MFA login, the retained browser cookie and a native bearer credential. The reader saw the expected registration operations and schemas as permissions changed from read to write, credential management, combined permissions, no permissions and restored read access. Revoking the source session denied both documents. The proxied Admin server resolved to the actual API origin, and the browser document resolved to the BFF origin. Both responses omitted the internal expiry header. Original uninstrumented TRX SHA-256 `afb68b724936ef212310c7be95cbe53ebc4eb32ae63d25e5026ce7f1ef7ea11e`.

### Embedded viewer qualification

The independently rebuilt Swagger UI JavaScript (1,685,697 bytes) has SHA-256 `36eeb4d5640b9c036b1d0f854499af1cceebbdb260b790a03a18be5e8488fbf5`. It includes DOMPurify 3.4.17. An independent Scalar build reproduced all 4,930,805 bytes of the shipped JavaScript, SHA-256 `4f387c930903fe6b63b3497ebf02ca65005d52016c72dcc8bfc44ac662986cb3`, and its full source map. The emitted graph identified the Vue plugin helper in the shipped bundle. The final npm query covered 301 component identities and returned an empty advisory response. Notices cover those identities and the two NuGet wrappers. [Selected review and original evidence](../../eng/contracts/vendor/activation-review-2026-11-28.json)

With the upgraded packages, seven pre-existing documentation browser cases passed locally under Chromium 151.0.7922.173. These covered light and dark themes, accessibility, surface selection and disabled interactive requests. The original browser TRX SHA-256 is `29da8e808dc59275e73608929c947db60556a3cc7927b36da724f742ad6312ca`.

The final local core contract partition passed 60 native cases and 47 Node cases, with exact test identities, five compatibility comparisons and reproducible TypeScript generation. All 93 test-selection checks passed after adding the four administrator identities for PostgreSQL and SQL Server. The real generic-host tests passed all four cases, including anonymous HTTP 401 when the Development demo is enabled and HTTP 404 with default configuration. The published BFF notice file and the notice copied using the repository’s Docker build context each matched the reviewed SHA-256 `14c644a89d3a879de1936e9d2e67dc8a8cdd06e442e0cbf3bfff3c59f7385292`. Original core TRX SHA-256 `7d606e6424998f496e700e0b505f57ebff918df86dc2603a8a40d2a80cd1a3e5`.

### Reading large contracts in the protected viewers

On 29 November, a signed-in SQL Server browser traced eight successful viewer document requests across two permission states. Scalar showed the selected method and path in its tag overview. Swagger initially expanded every operation in the full Admin API document. The browser received the JSON at 33.3 seconds and its main thread answered the next DOM probe at 72.0 seconds. The original Chromium TRX SHA-256 is `53d16711fe9270de838b37ca86bd14bad50437394b0a34476c018de827ba43f1`. The timing trace SHA-256 is `5e2bdd1e9dd5789043e4c18095322933d6ac8dee2d1df03453e9c3398c42400b`.

Swagger now lists operations on initial load. A reader selects an operation to open its parameters and documented responses. The browser checks observe each viewer’s own document request and selected source. They exercise Scalar’s method and path links and Swagger’s native operation controls. The permission change and session expiry run through the same signed-in session, using the existing time limits. Independent source review confirmed all 16 active configuration hashes and 21 vendor evidence references. The review receipt SHA-256 is `e01594e5128bd18bad0f9d2fe2a8ec5051b7b6870c785dad8b095ada445abebd`. [Configuration review](../../eng/contracts/vendor/protected-composition-review-2026-11-28.json)

The final protected browser journey passed on PostgreSQL in 62.331 seconds and SQL Server in 76.828 seconds under Chromium 151.0.7922.173. Each reader signed in with password and MFA, selected both real documents in each viewer, and opened an operation. Removing the write grant removed the registration operation. Ticket expiry denied the viewer pages, local scripts and styles, and both JSON documents. The browsers made zero external HTTP requests. Original TRX SHA-256 values are `ccdf74d84c8496393802bf7b27ea2a4b8dce1c9f15cae0b2ef1be81bb0fbeacd` and `a693de0c54864fc47d24d1e177aaa0fc852035d6e7037497f39558d0e422122b`, respectively.

All seven stock Chromium cases passed with the updated Swagger presentation, including light and dark themes, keyboard navigation, accessibility and expanded response details. Original TRX SHA-256 `da14d3c3fdf58e5d186d0858a8955cd5cd84b06eef18e1bdb8e688028a518ce5`. The final contract core rerun passed 60 native cases, 47 Node cases, five compatibility comparisons and the generated TypeScript check. Original core TRX SHA-256 `c281efa7ae482958e77d5a53d55a55147ada7ef3505dc6b6414d74910b8a39a2`. T007 records independent hosted acceptance, including WebKit.

CI728’s source scan flagged the SHA-256 for the public file `src/tokenize.js` in the inventory for an unselected Scalar release. The inventory now records each filename and its digest in separate fields. All seven original path/digest pairs were reconciled. [Original source check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46206902301/job/141171567855)

In CI729 the disposable Aspire demos reached the documentation step on both providers. A separate genuine browser reproduction confirmed the anonymous API returned 401 and both cookie-authenticated documents returned 200. Swagger rendered a chooser labelled **Contract** and a region labelled **Contract information**. The test’s partial-label lookup matched both, and Playwright rejected the ambiguous assertion. Requiring the exact label selected one chooser. The same signed-in sequence then passed, including switching to the downstream document and checking its application operation. Original PostgreSQL Chromium comparison TRX SHA-256 `b687ce711bde1d27a498bf89a9d30f8b853dc953b219da0bbdf97b4bf68c780c`. [CI729 PostgreSQL](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46207198703/job/141172674484) · [CI729 SQL Server](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46207198703/job/141172674475)

The new browser session and permission journey runs in the Sessions group on both providers and engines. In CI724 the SQL Server WebKit Applications group used 577 seconds of its 660-second allowance. Its Sessions group used 169 seconds. The grouping preserves all 40 browser-protection cases per provider and the existing execution deadline.

## T006 and T007 acceptance on main

PR147 completes the Feature 026 documentation scope of FR-02, FR-03, FR-09 and FR-16. The application editor and integration guide cover seven registration modes across web, native, browser, machine and device clients. In the opt-in Development demo, a signed-in administrator can choose Scalar or Swagger to read either the browser BFF or downstream Admin API contract. Each document shows the operations and schemas allowed by the reader’s current grants. CI730 tested source `7a14804bf7dc742f2c737400fb25ec37a4927a31` at merge `ba1686f3cc00236005010584f2f1b1dcc31064a4`. The squash on main is `c137a9eaf3283c1987d701b8a81b532f168d3843`. All three share tree `4e5b91855c1686206318f7fb4debcd469c2820d0`. [PR #147](https://github.com/mosesparadise/OpenIdentityAdmin/pull/147) · [CI730 acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141187321129) · [Integration guide](quickstart.md#read-the-versioned-management-contracts)

### What the hosted readers verified

- PostgreSQL and SQL Server each exercised genuine password and MFA sign-in, the browser’s retained cookie and the API bearer credential. Both documents tracked changes to read, write and credential-management grants, including operations that require two grants. Revoking the source session denied subsequent reads. The documents identified the correct API and BFF server origins. [PostgreSQL HTTP](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560705) · [SQL Server HTTP](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560777)
- Chromium and WebKit exercised both real viewers on each database. They selected both documents, opened an operation, observed the removal of the write operation and verified denial of pages, local assets and JSON after session expiry. The browsers made zero external HTTP requests. [PostgreSQL Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630533) · [PostgreSQL WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630444) · [SQL Server Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630376) · [SQL Server WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630428)
- Both ordinary Aspire container demos completed enrollment, sign-in, the protected documents and viewers, application management, logout and restart under their original deadline. PostgreSQL completed the case in 204.796 seconds and SQL Server in 270.361 seconds. The default-host tests also confirmed that protected documentation requires explicit activation. [PostgreSQL demo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560736) · [SQL Server demo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560669)

### Independent review of the original results

All 149 CI730 jobs passed on attempt 1. Review verified the hosted SHA-256 of all 143 archives. The 123 native reports contained 6,909 passing executions, including all 6,887 previous executions in their original reports and 22 additions. The contracts passed 60 core cases, seven on each browser engine, 47 Node cases and five export comparisons. The administrator UI passed all 155 cases. The selected viewer inventory accounts for 301 npm component identities and both NuGet wrappers with their notices. [Core contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630014) · [Chromium contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630023) · [WebKit contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176630029) · [Vendor qualification](../../eng/contracts/README.md)

All 120 coverage inputs matched their before-and-after build identities. Independent reconstruction matched the hosted line map across 32,863 lines and the conservative branch counts across 4,636 method branch points. All 17 module floors passed. The 19 mutation archives contain 25 suite receipts covering 161 baseline passes, 161 detected mutations and 161 restored passes. The workflow retains the suite receipts. Individual mutation TRXs and per-process module-load traces are outside the archived evidence. The independent acceptance receipt SHA-256 is `4d28a00bf3209a79a9f563658e717dffca095f8d5853aeea430fdd5dc9945af9` and the coverage receipt SHA-256 is `9bc119c615a9202d0e1dd53c3eca405944efdc28a9711cff4bc2c884f8138027`. [Coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141184473662) · [Hosted acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141187321129)

T001 through T007 are complete for the selected managed profiles and the internal Development demo. The broader management resource roadmap, qualified manual and assistive-technology assessment, Firefox under A-009, production deployment and external certification retain their existing approval and evidence requirements.

## M04-E application lifecycle evidence

The approved milestone asks for a browser-to-token journey, credential replacement, disabled-client enforcement and concurrent changes. On 29 November 2026 the M04-E review matched the seven registration modes to CI730’s original PostgreSQL and SQL Server TRXs. The comparison verified the ZIP hashes against the hosted artifact digests, read the case outcomes and checked what each case actually asserted. The product tree was `4e5b91855c1686206318f7fb4debcd469c2820d0`. [Milestone exit criteria](../../docs/approved-v0.2/06-spec-kit-plan.md) · [CI730 acceptance](#t006-and-t007-acceptance-on-main)

| Registration | What passed on both databases | Native test |
| --- | --- | --- |
| Confidential web, shared secret | An administrator used the editor and the same registration completed password, MFA, consent and a code exchange. Disabling the registration invalidated pending requests and issued codes. Re-enabling allowed a fresh journey. | `LocalDemoRuntimeTests`, `ManagedLifecycleJourneyTests` |
| Confidential web, signing key | After rotation and a callback edit, the former key and a reused assertion identifier were rejected. A fresh assertion with the current key completed the exchange through the edited callback. | `KeyedWebJourneyTests` |
| Public native | The registered HTTPS callback and S256 verifier supported secretless exchange. Disablement denied a new authorization, and a fresh consented journey succeeded after re-enabling. | `NativeClientJourneyTests` |
| Public browser | Two registrations with distinct allowed origins distinguished successful preflight from access to another client’s response. Disablement removed preflight access for the origin and prevented it from reading UserInfo. | `BrowserClientJourneyTests` |
| Confidential machine, shared secret | The service obtained a token for its assigned API. Replacement invalidated the old secret, and disabling the registration prevented a further exchange. | `MachineClientJourneyTests` |
| Confidential machine, signing key | The orders API accepted tokens obtained with fresh assertions before and after rotation. The issuer rejected the former key, reused assertions and a fresh assertion after retirement. | `KeyedMachineJourneyTests` |
| Public device | The issuer exercised approval, refusal and single redemption. The management journey rejected a stale edit and exercised disablement and re-enablement. A separately retired device retained its identifier and revocation job. | `PublicDeviceJourneyTests` |

Each of the seven profile-specific protocol cases passed once per provider. Each issuance report also contains four passing cases from `ManagedLifecycleRaceTests` and five from `ManagedRetirementRaceTests`, including retirement ordered on either side of issuance. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560981) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560984) · [PostgreSQL public clients](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560944) · [SQL Server public clients](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560875)

In CI730, the shared-secret web case joined the actual editor to token issuance in the ordinary Aspire demo. The other six protocol cases registered clients through protected management HTTP endpoints. Their results establish issuer and resource behavior. Editor and viewer browser coverage is recorded separately. Qualified manual accessibility and Windows acceptance remain open. [PostgreSQL demo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560736) · [SQL Server demo](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46208441920/job/141176560669) · [Browser and release scope](#t006-and-t007-acceptance-on-main)

### Public device registration from the editor through redemption

The administrator registers a public device using the React editor. The test checks the two fields sent to the BFF, reads the saved client ID from the creation response and uses that ID on the issuer’s device and token endpoints. A cookie-free device client sees pending authorization. In a separate browser session, the user enters the verification code, signs in with a password and fresh MFA, checks the displayed registration and code, and approves the request.

The device client validates the signed ID and access tokens with the issuer’s discovery keys. It checks the ID token audience against the saved client ID, verifies the subject against the authenticated account, calls UserInfo and confirms that a second redemption fails. The original management-HTTP lifecycle suite continues to cover refusal, expiry, disablement and retirement. The remaining editor-to-token gaps are the native and browser public clients, both machine credentials, and confidential web with a signing key.

On 29 November 2026 the expanded browser case passed under local Chromium 151.0.7922.173 on PostgreSQL (39.037 seconds) and SQL Server (75.531 seconds). The original TRX SHA-256 values are `39f9436d8036fa678f224b5899b8a4a2202f2b2ebaf5594f8153961355bc252a` and `54ddbbd8f3c14ff2090565edc2ec8b47d25307ac4188ef6af93755dfda74849f`. Both management-HTTP device cases also passed with the shared token assertions. The solution build, static analysis and 93 test-selection checks passed locally.

The same browser case passed locally in WebKit 26.6, revision 2359, on PostgreSQL (33.713 seconds) and SQL Server (50.416 seconds). The fixture ran in an isolated Ubuntu 24.04.4 environment using the official Playwright 1.63.0 Noble linux/amd64 image manifest `sha256:bc6ab0d6d44ff4826e4cb8c1e6d801e185bfc42bb0753f8e2a30efc70db054c7`. The original TRX SHA-256 values are `6a2e5cbf051bad00cb00341ebd2a7970d257ba9c370ea9b32abce2463e69a5bc` and `78e923cbd4621ee7407a72bf59ac17ba52b2dae8f8f12d01f0714e94152e94c6`. All four local engine/provider cases passed with zero skips. [Delivery PR and hosted status](https://github.com/mosesparadise/OpenIdentityAdmin/pull/158)

During verification on 29 November, GitHub-hosted SQL Server and PostgreSQL jobs timed out refreshing Ubuntu package indexes before browser execution. Two temporary mirror configurations also failed to supply the signed indexes in hosted runs. CI739 used the original runner configuration and again timed out during package provisioning. [SQL Server log](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46240324676/job/141275497964) · [PostgreSQL log](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46241348209/job/141278803435) · [First fallback experiment](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46242092421/job/141281138683) · [Second fallback experiment](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46242604152/job/141282738873)

The hosted Ubuntu 24.04 setup now refreshes signed indexes from Canonical’s snapshot for the start of the UTC day. The snapshot can lag a publication by up to one day. Two independent GitHub runners fetched and verified its signed Noble updates index in 0.88 and 1.04 seconds. Both timed out at 18 seconds on the primary and security archives. A separate hosted runner downloaded the signed package indexes, installed NSS, the native desktop and tracing tools, and installed the pinned WebKit revision 2359 with its dependencies. The eight provisioning controls include UTC year rollover, consistent sources within each invocation and restoration of source configuration on a failed refresh. [Index probes](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247264902) · [Native installation](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247347615/job/141297360722) · [Canonical snapshot service](https://snapshot.ubuntu.com/)

### Hosted acceptance of the public device browser journey

PR158 merged on 29 November 2026 at `d90b2e2f`. CI740 attempt 1 passed all 149 jobs. The PR head, tested merge and squash commit share tree `c0e942b5052f55ba2eba81f9b75c6523814415c3`. Independent review matched each original application browser ZIP to GitHub’s digest and its embedded build identity to that tree. All four reports contained 22 passing cases with zero skips. [PR #158](https://github.com/mosesparadise/OpenIdentityAdmin/pull/158) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141309606772)

| Database | Browser job | Device journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141298483210) | 8.334 s | `9701471acd2735bf672cbb024561128f3a5497415f80b79210197edefade7340` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141298483329) | 6.474 s | `b6578d95e05abb237429cc9ec94e18673d28987697b4fe5e63baf1c3a55c2704` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141298483272) | 7.419 s | `ce381a2aa2ddb9070cbdcbc9c03a5f7e83e16754cc0c942cff4ad325c4827bfc` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141298483346) | 7.585 s | `86fd09d26e3c5422f968eb3440b6fe4900d3ac6cce1a76c8287c6d2a04712c2a` |

The managed-application issuance suites each passed 63 cases, including device approval, refusal and replay denial. The aggregate report covered 120 distinct input cells and passed all 17 required module floors. The shared-secret web and public device profiles now have hosted evidence from editor registration through token issuance. The public native and browser clients, both machine credentials and the signing-key web client still need that end-to-end evidence. [Coverage bounds](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46247653081/job/141307502464)

### Shared-secret machine registration from the editor through the orders API

The M04-E scenario `Given_EditorRegisteredMachine_When_OrdersScopeIsAssigned_Then_ItsServiceTokenReadsOrders` covers the machine grant for FR-02 and FR-03. An administrator signs in with password and MFA, creates the orders audience and scope through the catalogue forms, and registers a machine client in React. The test takes the credential from the visible one-time field, hides it, and checks browser storage. It reopens the saved registration and binds its resource ID and integration client ID to the creation response’s ETag.

A cookie-free service client sends the displayed credential to the HTTPS issuer using HTTP Basic. The existing but unassigned `orders.read` scope yields HTTP 400 and `invalid_request`, without an access token. The administrator confirms the scope assignment in React. The same service then obtains a signed access token for `orders-api`. The test verifies the signature with discovery keys, lifetime, scope, single audience and machine subject derived from the saved registration ID. The same bearer token returns the sample order from the shipped orders API using ASP.NET Core TestServer. The endpoint returns 401 for an anonymous call.

In CI744 the separate PostgreSQL/WebKit sample clone case timed out waiting for the sample home page after the user allowed sign-in. The failure points to `LocalDemoNavigation.SubmitAsync` at line 42. That helper and the clone flow are unchanged in PR160. CI617 recorded a timeout at the same wait. The retained diagnostic does not establish the cause. A fresh full run will verify the machine journey and the existing clone case together with the original deadlines. [CI744 failed job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46254117213/job/141318824066) · [CI617 evidence](../025-application-clone-retirement/verification.md#ci617-retained-sample-navigation-failure)

CI745 passed the PostgreSQL/WebKit clone case in 3m25.488s. The SQL Server/WebKit clone case timed out at the same wait in 4m05.353s. The sample consent test now observes the document requests, HTTP statuses for the four known routes, and home page readiness under the existing navigation deadline. The timeout report records route names, numbers and flags. The consent click, exact destination, signed-in session checks and timeout budgets are unchanged. [PostgreSQL job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46255205485/job/141322334972) · [SQL Server job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46255205485/job/141322334938)

In CI746 the WebKit sample suites passed on both databases with the same consent wait. The SQL Server disposable demo instead failed during the new-run invalidation check while Chromium opened the BFF session-status endpoint. The browser error category was unknown. Its original report shows two passes and one failure. The corresponding PostgreSQL demo passed. The SQL Server failure happened before the assertion on the prior session could run. [SQL Server restart job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964/job/141327527091) · [PostgreSQL restart job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964/job/141327527001) · [PostgreSQL WebKit sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964/job/141327527052) · [SQL Server WebKit sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964/job/141327527101)

All four CI746 Applications browser jobs and both managed-application issuance jobs passed. The failed SQL Server restart check prevented aggregate coverage and final acceptance. [CI746](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964)

CI747 localized the PostgreSQL/WebKit timeout to the issuer consent POST. It returned HTTP 503 and the browser stayed on the consent page. No request reached authorization, the sample callback or the home page. SQL Server passed both WebKit sample cases and all three disposable demo cases, including restart. A separate SQL Server pilot-replay mutation job recorded an HTTP transport exception during the fifth mutant and correctly withheld acceptance evidence. [Consent job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46259975036/job/141337258209) · [SQL Server restart](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46259975036/job/141337258271) · [Mutation job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46259975036/job/141337257466)

Two isolated hosted diagnostics ran the unchanged sample journeys twice per database in pinned WebKit. All eight jobs passed both the clone and ordinary sample cases. The second diagnostic attached an observer to the Aspire auth container to record only bounded source locations if the issuer rejected consent. It produced no failing comparison. The source of the CI747 consent 503 remains open. [First diagnostic run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46261497304) · [Issuer diagnostic run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46261528893)

CI750 passed both WebKit sample suites, the SQL Server restart and the SQL Server pilot-replay mutation checks. Its SQL Server issuance job reached the 660-second execution deadline without a completed native report. The last complete 63-case SQL Server issuance report in CI746 took 607.255 seconds. The 18 cases that recheck authority before token publication took 121.2 seconds together. The CI750 SQL Server disclosure suite took 241.179 seconds. The matrix moves that single class into disclosure on both providers. The three jobs now run 63 admission, 45 issuance and 48 disclosure cases on each database, preserving every native test identity, the deadlines and coverage inputs. [CI750 issuance deadline](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46262832385/job/141346289577) · [CI746 completed issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46256865964/job/141327527030) · [CI750 disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46262832385/job/141346289446)

### Hosted acceptance of the shared-secret machine browser journey

PR160 merged on 29 November 2026 at `c63d66de`. CI751 attempt 1 passed all 149 jobs. The PR head, tested merge and squash commit share tree `f276e10125bb8524e56b9038ff100a8752493a83`. Each Applications browser suite passed all 23 expected cases. Independent review matched the original ZIP digests, embedded build identities and native test names to the reviewed source for 11 jobs. All 285 cases in those reports passed with zero skips. [PR #160](https://github.com/mosesparadise/OpenIdentityAdmin/pull/160) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141365330546)

| Database | Browser job | Machine journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141355027547) | 15.049 s | `c51245a78959be6b990ae443ea9e793af54929ec69e7ea518cf67d8b721e5a67` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141355027607) | 12.031 s | `00111d312b25268cd60c83cbaa162fd77f683d83f2af4f28706acf1ea46ae5f3` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141355027659) | 11.586 s | `09e8ca030b0438d2ab73531c429c88db8545607f4b9409b7328f9f1cae9412b9` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141355027635) | 12.713 s | `8a50ffaee0f2bae9329e1db1237e9e963c57f805e63c969b2a8991cdb89a3325` |

Both managed-application issuance suites passed all 45 cases, including shared-secret issuance and signing-key rotation. Both disclosure suites passed all 48 cases, including the 18 cases moved from issuance. The aggregate report covered 120 distinct input cells and passed all 17 required module floors. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951719) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951744) · [PostgreSQL disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951804) · [SQL Server disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951766) · [Coverage bounds](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141364661589)

Both WebKit sample suites passed both cases, including the clone consent journey that timed out on PostgreSQL in CI744 and SQL Server in CI745. Its browser and navigation settings were unchanged. A local comparison stopped during the demo container image build when disk space ran out, before browser startup. CI747 identified an HTTP 503 at the issuer consent form. The cause of that response remains open. The SQL Server disposable demo passed the prior-session check after restart in CI751, and the SQL Server pilot-replay mutation job passed. [PostgreSQL sample job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951573) · [SQL Server sample job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951621) · [SQL Server restart job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46265605967/job/141354951585)

In CI750 the SQL Server/Chromium public-device case also failed while reading the successful registration response body. The same job passed all 23 cases in CI751. Its diagnostic did not identify the browser error. [CI750 SQL Server/Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46262832385/job/141346340505)

### Signing-key machine registration from the editor through the orders API

The M04-E test `Given_EditorRegisteredKeyedMachine_When_OrdersScopeIsAssigned_Then_ItsSignedRequestObtainsOrdersAccess` covers FR-02 and FR-03. The service generates its own disposable RSA key. After password and MFA, the administrator creates the orders catalogue entries and submits the public parameters through the React machine-key registration form. The test compares the entire creation request with the public-only contract, waits for saved key metadata, and checks that the editor displays no shared secret.

A fresh details request binds the saved application ID and integration client ID to the creation ETag. A read-only projection of the saved native key set verifies that this registration holds exactly the service’s public key. The editor must identify `client_credentials`, `private_key_jwt` and `RS256`. A separate cookie-free HTTPS client signs each token request for the configured issuer. It asks for `orders.read` before and after the administrator confirms assignment in React. The first request must receive a scope-permission denial. The second must issue a signed access token with the saved application’s machine subject and sole `orders-api` audience. The same token must read an order from the shipped sample API using ASP.NET Core TestServer.

The first local fixture attempted to resolve the native application manager from an observer scope that had no protocol storage owner. Reading only the saved `JsonWebKeySet` by application ID through a no-tracking projection corrected the test. All four signing-key and all four shared-secret browser cases then passed locally, alongside the existing signing-key rotation case on both databases.

In CI756 the separate PostgreSQL/Chromium AppHost sample completed its application journey and failed when Chromium first navigated to the sample after restarting the disposable environment. The retained browser diagnostic identifies the navigation call at `SampleRuntimeScenario.cs` line 38 and classifies the browser error as unknown. It recorded no result for the subsequent session assertion. The signing-key machine test uses an independent fixture. [Sample restart job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46297897934/job/141456112208)

### Hosted acceptance of the signing-key machine browser journey

PR162 merged on 29 November 2026 at `ed231f32`. CI757 verified all 149 required jobs on the same commit across two attempts. On the first attempt, 147 jobs passed, including all coverage producers and the coverage check. An HTTP transport error interrupted the SQL Server pilot replay mutation job before its first expected assertion. On attempt 2, the complete mutation job passed its baseline and restored controls and detected all five mutations. Its dependent acceptance gate also passed. [First attempt](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141462998969) · [Successful mutation rerun](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141475803020)

The PR head, tested merge and squash commit share tree `f71be7cbb165752cb8310451c282caab25233854`. Independent review matched the original GitHub archive digests, build identities and native case lists for the four browser suites and both issuance suites. All 186 cases passed with zero skips. [PR #162](https://github.com/mosesparadise/OpenIdentityAdmin/pull/162) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141478698433)

| Database | Browser job | Signing-key machine journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463077225) | 11.080 s | `2366f554ecc270016563ad44a9535ade3418ef8c512699db94c97eed4bec7c3b` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463077217) | 17.842 s | `0c9dce95bc58bd57d566c2bc7078300d0c5d02ce4264797b732543ec2edb552f` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463077097) | 15.896 s | `6559b52f49de85c3f951a72cf3a4fc50ae341135a3ff52eac91e53f7fbdf915e` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463077238) | 15.779 s | `c90d675548c6de870f8796a04d421de72e65ad3c6972ae27aa1861291fa7a7de` |

Local verification passed all eight browser cases across Chromium and pinned WebKit on the two databases, plus both native signing-key issuance and rotation cases. Each hosted browser suite passed all 24 cases, including both machine registration journeys. The two 45-case issuance suites also verified shared-secret issuance and signing-key rotation. The aggregate coverage report passed all 17 module floors across 120 distinct inputs. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463000190) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141463000185) · [Coverage bounds](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141473480855)

The PostgreSQL/Chromium sample suite passed both cases, including the restart navigation that failed in CI756. The cause of that earlier browser error remains open. [Sample restart verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46300097828/job/141462999874)


### Signing-key web registration from the editor through user sign-in

For FR-02 and FR-03, `Given_EditorRegisteredKeyedWebClient_When_UserApprovesSignIn_Then_ItsSignedExchangeObtainsUserTokens` follows one registration from the React editor to the issuer. The administrator signs in and creates the confidential web client with the relying party’s exact HTTPS callback and disposable RSA public key. The test checks the CSRF-protected POST, the complete public-only request, the rendered key metadata and the absence of a one-time secret. A separate details read binds the displayed client ID and callback to the creation ETag. The test checks the persisted public key and the displayed authorization code, S256, OpenID, `private_key_jwt` and RS256 settings.

The relying party starts a fresh sign-in with state, nonce and S256. The user enters a password, completes MFA and consents in the issuer’s browser pages. The HTTPS callback checks the browser correlation cookie, state and issuer. The relying party sends the saved callback, original verifier and a newly signed assertion to the token endpoint. The test validates the user tokens against issuer keys, checks redeemed request/code records and issuance audit for the saved application, and verifies that the resulting access token cannot call the administrator API. The assertion, verifier and tokens are checked against the browser’s captured navigations, console, completion page and administrator storage. The existing two-provider protocol test separately covers key rotation and scoped orders access.

In CI761, the signing-key web case passed in the PostgreSQL Chromium Applications job. The existing public-device case passed its create-status, CSRF and request-field checks, then failed while reading the creation body from Playwright’s browser response. The diagnostic did not retain the underlying Chromium error. The corrected test reopens the saved registration through the list. The authenticated details GET and the version calculated for its opaque ID must match the original creation ETag. The reopened view must display the device profile and saved name. The test checks the complete keyboard-opened integration example and carries its client ID and the displayed name into device authorization, consent and polling. [Original browser job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46317240608/job/141516955350)

### Hosted acceptance of the signing-key web browser journey

CI762 passed all 149 jobs on the first attempt. The earlier CI761 run had passed the signing-key web case in all four cells and failed the PostgreSQL Chromium public-device readback. The corrected readback also passed in all four cells on this commit. The PR head, tested merge and squash commit `50b9a5c4` share tree `bd6ba0a7c9ff782e1995dbbc95e4b883974eebf0`. Independent review matched GitHub’s original archive digests to the build identity and native test reports. The four Applications browser suites passed all 100 cases, including the new signing-key journey and the existing shared-secret journey in each cell. [PR #164](https://github.com/mosesparadise/OpenIdentityAdmin/pull/164) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141540475494)

| Database | Browser job | Signing-key web journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527829262) | 11.443 s | `757134ef08a28dee3079f1d1aa5459383e98069e86997671be004111483d3115` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527829300) | 14.162 s | `6c89348d4cfc318ff7ce3e4e492bd54c0e48984a8c0412f8e56e242d0fbbc34e` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527829269) | 13.276 s | `24020430f5074cac80ecdb931ceb5d60e7e1635c1de24b14976e28aca74a2d0f` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527829332) | 20.903 s | `b8775f09453e6e4c1d0e8f58a32daa9f13f02d4fa0046d1d4e3f44067218c8a5` |

Both 45-case issuance suites passed, including signing-key web rotation. Both Chromium AppHost sample suites passed ordinary sign-in, restart and cloning. Across these eight reviewed jobs, 194 cases passed with zero skips. Coverage met all 17 module floors across 120 distinct inputs. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527750783) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527750851) · [PostgreSQL samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527750647) · [SQL Server samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141527750669) · [Coverage report](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46320636958/job/141538183041)

The local matrix passed the new signing-key journey in all four cells and native rotation on both databases. The existing shared-secret journey passed both WebKit cells. On system Chromium 151 it failed on both databases during navigation after disabling the application. The pre-change assembly reproduced the same failure on PostgreSQL. Its cause remains undetermined. The local result on the final source was twelve passes, two failures and zero skips. The corrected device control passed in all four browser cells. CI’s pinned Chromium passed the shared-secret journey on both databases.

### Public native registration from the editor through UserInfo

For FR-02, `Given_EditorRegisteredPublicNativeClient_When_UserApprovesSignIn_Then_SecretlessExchangeObtainsUserTokens` starts with an authenticated administrator creating an installed app in React. The test checks the CSRF-protected native creation request, the exact public fields, the rendered profile and the absence of a shared secret. A fresh details GET binds the saved integration example and opaque application ID to the creation ETag. The native client uses the displayed client ID and registered claimed HTTPS callback.

The client generates fresh state, nonce and an S256 verifier. The browser visits the issuer and completes password, MFA and explicit consent. At the test issuer’s response boundary, a one-shot adapter delivers the actual external authorization redirect to the test native client and suppresses browser navigation to the synthetic host. The client checks the exact callback, issuer and state, then sends the code, callback, public client ID and original verifier over cookie-free HTTPS. It validates the signed tokens, reads subject-only UserInfo, and verifies that the access token is refused by the administrator API. Persisted request, code, user and issuance audit records are checked for the same application. Platform association files and operating-system delivery on an installed device remain manual acceptance.

### Hosted acceptance of the public native browser journey

CI766 passed all 149 jobs on its first attempt. PR166 merged at `95ea9598`. The PR head, tested merge and squash commit share tree `55f73699580d028e612d7f00652ccb6329b59821`. Independent review checked the original GitHub archive digests, build identities and test reports. The four Applications browser suites passed all 104 cases with zero skips. Each included public native registration, user consent, secretless S256 exchange and subject-only UserInfo. [PR #166](https://github.com/mosesparadise/OpenIdentityAdmin/pull/166) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141557918139)

| Database | Browser job | Public native journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545268671) | 7.826 s | `4bf47bc85f3319c3e11ed77c11434472e23b7bfa23c64e0c4309575719475ffd` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545268614) | 8.857 s | `dc053f4e0a8a552894cee1c91c64f56860cd666e71f02a7a12d2f48c093a0d1f` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545268635) | 9.263 s | `61ae0cc5aee61adcaa7c12c0188d7dcb2c344ed669ded5cfc243ab000eef7b04` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545268757) | 7.270 s | `7caa2105ca0bd55d90c84fa538b5bdce52e5d28ea1ed33987876c1c11125357b` |

Both 45-case issuance suites and both two-case Chromium AppHost sample suites passed. Across the eight reviewed jobs, 198 tests passed with zero skips. All 17 module coverage floors passed across 120 distinct inputs. [PostgreSQL issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201570) · [SQL Server issuance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201717) · [PostgreSQL samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201379) · [SQL Server samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201638) · [Coverage report](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141557038883)

The separate managed Disclosure suites each passed all 48 tests, including the existing native protocol case on both databases. [PostgreSQL disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201682) · [SQL Server disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46326108041/job/141545201713)

The local build passed with zero warnings or errors, and discovery matched all 3,145 reviewed records. All ten local tests passed with zero skips, covering the native and signing-key web journeys in all four browser cells and the native protocol on both databases. The fixture delivered the issuer’s original app link to the test native client. Verification of association files and delivery on an installed device remains open.

### Public browser registration through token exchange and UserInfo

For FR-02, `Given_EditorRegisteredPublicBrowserClient_When_UserApprovesSignIn_Then_ItsOriginRedeemsTheCodeAndReadsUserInfo` follows one registration through React, the BFF, the issuer and the registered browser origin. An authenticated administrator submits the identity, exact callback and explicit allowed origin in a CSRF-protected create request. A fresh details GET binds the public profile, displayed origin and integration settings to the creation ETag. The editor displays no shared secret.

In a separate browser session, the client uses Web Crypto to generate state, nonce and an S256 verifier. The issuer presents password, MFA and consent, then redirects to the actual registered HTTPS callback. The browser checks the callback, state and issuer, clears its pending state and removes the query from the address bar. Its cross-origin token POST includes the saved client ID, callback, code and verifier. The browser omits cookies on this POST and on its bearer-authenticated UserInfo GET. The test checks the signed tokens, subject-only UserInfo, persisted issuance records, audit and denial at the administrator API. The independent protocol case covers distinct callback and caller origins, a second client’s origin, and disabled registrations.

CI772 stopped during the solution build. The AppHost tests explicitly include the relying-party fixture and needed a matching project link to its extracted HTTPS host helper. The correction adds that source file to the AppHost test project. [Build failure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46661228484/job/142691195586)

The first local Chromium probe reached successful token and UserInfo responses but failed the independent token-field comparison after Playwright transferred the response object. The corrected browser fixture returns a private JSON string for exact parsing. The token oracle checks that public browser and native registrations both have zero credential revisions and no credential dates, alongside the signed and persisted token lifetimes.

CI773 reached the Host unit suite after 94 Core cases passed. At the 180-second deadline the partial Host stream contained 2,381 of 2,391 expected results. Ten existing cases lacked results, and the run produced no final Host report. A local covered run of the same source passed all 2,391 with zero skips in 66.636 seconds between the report timestamps. The runner identifies the selected project before execution and reports the configured duration on timeout. [Hosted unit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46662923389/job/142697487436)

The PostgreSQL LocalDemo restart in CI773 failed during browser navigation to the fresh graph’s session endpoint, before its response could establish whether the copied cookies were accepted. The protected diagnostic could identify the call site only. The revised fixture first demonstrates that the exact saved cookies authenticate in an isolated browser context on the original graph. After restart it checks the same cookies against the fresh graph. Each status check reads the original, unredirected HTTPS 200 response and its boolean `authenticated` field within one navigation budget. A supplemental local attempt stopped at Docker image construction when storage ran out. [PostgreSQL restart job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46662923389/job/142697487165)

CI774 stopped in the selection controls before provider tests began. Its source check requires the explicit 180-second unit and 660-second provider bounds at the process invocation. The correction restores that expression alongside the project diagnostic. [Unit selection controls](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46670520014/job/142724355335)

### Hosted acceptance of the public browser client journey

PR168 merged at `5cbf7bb8`. CI775 passed all 149 jobs on its first attempt after the build, restart-fixture and deadline-diagnostic corrections above. CI773 had also passed all 208 cases in the eight reviewed jobs. Its Host and demo restart failures prevented aggregate coverage. [CI773 gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46662923389/job/142723333378)

The source commit `8250314a`, tested merge `ced0bc04` and squash commit share tree `86f27600c62b797d01a603bffed205c29b925e9e`. Review matched the original GitHub artifact digests, build identities and native test reports. [PR #168](https://github.com/mosesparadise/OpenIdentityAdmin/pull/168) · [Acceptance gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142758399274)

All four Applications suites passed, with 27 cases per suite. In each browser, the administrator registered the client in React. A separate user session completed MFA and consent. The registered origin received the HTTPS callback, redeemed the code using its original S256 verifier, and read the signed-in subject from UserInfo. Both cross-origin requests omitted cookies. The test harness independently checked the signed tokens against the issuer’s keys.

| Database | Browser job | Public browser journey | Original TRX SHA-256 |
| --- | --- | ---: | --- |
| PostgreSQL | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727924760) | 9.300 s | `13eb4036980a47ecc730c9e46f2ce72ae73d18dd339fbdb6fe7c1d49fdb7156c` |
| PostgreSQL | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727925066) | 6.945 s | `545b2132baa972e7e2154d9ce14235ee82883c56fd44a3f05de8d1386a857e93` |
| SQL Server | [Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727924725) | 11.408 s | `d0d5f9a9702abbc817d0b2425cd83f8697d5f2f71e23ef5023014ff11aaa9da9` |
| SQL Server | [WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727925019) | 10.335 s | `08c7da0ce8e03790629f09ef71caebeeb5186c6b9e629474259e19d4c336d7c2` |

The two 48-case disclosure suites included the existing protocol controls for separate callback and caller origins, another client’s origin and disablement. The two Chromium AppHost suites each passed both sample journeys. Across the eight reviewed jobs, 208 cases passed with zero skips. All 17 module coverage floors passed across 120 distinct inputs. [PostgreSQL disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727765253) · [SQL Server disclosure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764685) · [PostgreSQL samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764056) · [SQL Server samples](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764091) · [Coverage report](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142756012440)

The hosted `IdentityPlatform.Host.Tests` suite passed all 2,391 cases in 119.577 seconds within its 180-second bound. The Aspire restart tests showed that the same copied cookies authenticated on the original graph and lost authority on the fresh graph. The journey took 206.793 seconds on PostgreSQL and 231.944 seconds on SQL Server. [Unit job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764162) · [PostgreSQL restart](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764208) · [SQL Server restart](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/46671400514/job/142727764145)

At commit `c4e1da1d`, the local solution build completed with zero warnings and errors. Discovery matched all 3,147 administrator test records. The first PostgreSQL attempt stopped during database initialization when local storage ran out. After space became available, all ten local cases passed with zero skips, covering the public browser and native editor journeys on both databases and browser engines, and the browser protocol controls on both databases. The final commit restored the Python runner’s explicit deadline expression and updated the verification notes. All 18 local verification scripts passed with that expression in place.
