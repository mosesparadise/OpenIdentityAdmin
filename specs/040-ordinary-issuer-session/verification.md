# Ordinary issuer session operation and verification

## Using the account page

On an issuer with administrator protocol configuration and `AccountRecovery:Enabled=true`, open `/account` over HTTPS. An eligible ordinary password holder can sign in, open recovery settings and sign out of the current browser. The 15-minute interval begins at sign-in. The issuer checks the database again when the account page is loaded. A completed password reset, account disablement or accepted deletion ends access for the old subject. A temporarily locked account can resume its original, unexpired session after unlock.

Use the same protected issuer Data Protection key ring across replicas and synchronize their clocks. The fixed session deadline and cookie audience are code-owned. Configure `OrdinarySession:AttemptsPerMinute` on every issuer replica and `OrdinarySession:RetentionDays` on the worker. The default admission budget covers 120 current-password checks per minute across the database. Sign-in and recovery settings share this limit, including attempts with unknown names. Configure the same value on all replicas. An exhausted window returns the ordinary credential failure on either form. Wait for the next window before trying again. Existing sessions remain usable and emailed codes retain their original expiry. The default worker retention is 30 days from expiry or earlier revocation. When the 65,536-row ordinary session limit is reached, sign-in returns the generic credential failure until cleanup frees capacity. Existing live sessions retain their original deadline.

## Verification scope

On PostgreSQL and SQL Server, the ordinary-session provider cases use existing native password accounts and two issuer instances. The Accounts browser journey covers sign-in, failure focus, recovery reauthentication, cancelling and confirming sign-out, and a second independent browser. Empty sign-in forms are captured for visual review in light and dark themes. The previous migration history and existing session rows are checked on both providers.

The full verification workflow collects the provider, browser, coverage and contract results. Independent screen-reader and visual approval are tracked separately from browser automation. [Approved policy](spec.md) · [Delivery register](tasks.md) · [Browser deferral](../../docs/amendments/A-009-roadmap-browser-deferral.md)

All 2,473 host tests passed locally on .NET SDK 10.0.405. The targeted page and composition selection passed all 16 cases, including cookie-purpose separation, rejection of a stale confirmation and route behavior when ordinary recovery is disabled.

All four two-issuer HTTP cases passed locally across PostgreSQL and SQL Server. They checked the real password forms, current-subject and lockout checks, fixed expiry at the deadline, independent browser sign-out, cookie replay, the shared attempt limit and continued recovery and administrator reauthentication. Native discovery matched the reviewed HTTP test identities on both providers. The migration witnesses passed on both providers, including earlier data and history, the inclusive cleanup boundary and refusal to downgrade while an ordinary session remains.

All four native admission cases passed on PostgreSQL and SQL Server. A failed audit rolled the session change back. Admission waited behind a concurrent reset, disablement or accepted deletion and then rejected the old credential. Reusing a released username created a distinct subject. Logout preserved existing grants and tokens. The production worker also removed an expired ordinary session and preserved an equally old unrelated session on each provider.

The independent Chromium journey passed on both databases with the pinned Chrome Headless Shell 153.0.8010.12. It checked the generic error and focused announcement, recovery password prompt, both browser sessions, cancellation, sign-out and mobile reflow. Visual inspection of the empty 320-pixel light form and 1280-pixel dark form found both credential fields and the submit action visible. The complete native inventory includes 3,203 administrator test identities and ten Accounts browser cases per provider.

The independent WebKit journey passed on both databases with pinned revision 2359. The local machine ran the headless WPE browser with its native libraries and the fixture’s trusted HTTPS certificate. The local run omitted the launch precheck for optional GTK desktop libraries. Hosted verification uses its standard browser provisioning. The existing administrator Users browser journey also passed independently on PostgreSQL with pinned Chromium.

Three historical bootstrap and governance scenarios passed independently on each provider. Each historical fixture used the six session fields present before the upgrade and read the current row after migration. With a current bootstrap receipt, reverting the empty ordinary-session schema succeeded. The next downgrade, which would remove controlled account deletion, was rejected and preserved its migration history and security state.

The existing no-script administrator enrollment test also runs in the Accounts browser suite. In [CI921](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48669080709/job/149590555201) the acknowledgement link received one HTTP 200 response and the expected document committed, reached DOM ready and loaded. A subsequent URL wait still timed out. The test now joins the load observation armed before its single click, checks the exact destination, and requires the visible account-security heading. It retains the original no-script, protected-cookie and browser-history assertions. The updated case passed locally in Chromium and WebKit on both PostgreSQL and SQL Server.

## Hosted acceptance

[PR #201](https://github.com/mosesparadise/OpenIdentityAdmin/pull/201) merged as `667b8012e514`. All 149 verification jobs passed on feature commit `6deb2593d0ee`, including contract compatibility. The coverage gate checked 120 inputs and all 17 modules met the existing floors of 90% line coverage and 80% branch coverage. [Full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490) · [Coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149634708705) · [Verification acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149636710683)

Each Accounts provider suite passed all 84 cases, including the two-issuer session checks and the concurrent account-change, audit and grant-isolation cases. [PostgreSQL accounts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614133539) · [SQL Server accounts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614133464)

Each of the four browser jobs passed all ten cases, including the independent ordinary-account journey and the existing administrator account journeys. [PostgreSQL Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614226831) · [PostgreSQL WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614226733) · [SQL Server Chromium](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614226723) · [SQL Server WebKit](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/48675991490/job/149614226897)

Firefox remains under the existing A-009 deferral. Independent human screen-reader and release visual approval remain separate from automated browser acceptance.

## OS-02 recovery password regression

The [two-issuer case](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/OrdinarySessionHttpTests.cs) exercises a three-attempt window over HTTPS. Before the fix, both PostgreSQL and SQL Server accepted a valid recovery password after sign-in had exhausted the window. The [shared check](../../src/backend/IdentityPlatform.AuthServer/Features/Accounts/Shared/OrdinaryPasswordBudget.cs) commits each attempt before either form looks up the account.

[Recovery assertions](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/RecoveryPasswordEvidence.cs) check that a denied request cannot queue mail or clear a native failure. At rollover the owner can request a confirmation code. Two replicas then race for the last attempt after an unknown name is submitted. Only one succeeds. The mailbox holder can still confirm the address using the original code. Review added a live-session check and restored the explicit check that successful sign-in clears a previous failure.

On .NET SDK 10.0.405 the administrator test executable ran with `--pre-enumerate-theories on --filter FullyQualifiedName~.OrdinarySessionHttpTests`. All four cases passed across the two databases after the fix. The issuer and administrator test projects built with analyzers enabled and the code-quality check passed.

[PR #206](https://github.com/mosesparadise/OpenIdentityAdmin/pull/206) merged on 12 December 2026 as `b9c3b0096e76` with the same tree as verified revision `92f21572ec4d`. [All 149 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497) passed, including the three contract checks and [final acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150744403053). The [coverage gate](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150743059563) verified 120 inputs and all 17 modules met the existing line and branch floors.

| Database | Accounts | Chromium | WebKit |
| --- | --- | --- | --- |
| PostgreSQL | [89 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730163126) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730224347) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730224432) |
| SQL Server | [89 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730163034) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730224428) | [11 passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/49004915497/job/150730224479) |
