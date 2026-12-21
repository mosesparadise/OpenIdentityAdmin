# Interruption evidence

The [editor regression suite](../../src/frontend/IdentityPlatform.Admin.Ui/tests/editor.test.mjs) includes a test named Given_each_registration_profile_When_interrupted_Then_recovery_matches_the_dispatch_boundary. Run `node tooling/test-editor.mjs` from the Admin.Ui project with its locked dependencies. The test uses deferred replies at the controller boundary. Its 32 combinations cover web, PAR web, machine, keyed machine, keyed web, native, browser and device.

| Boundary | Expected sends | Required result |
| --- | ---: | --- |
| Suspend while awaiting antiforgery proof, then resolve it | 0 | No creation was sent. A late proof cannot trigger dispatch. |
| Suspend after dispatch, then return a valid success | 1 | Outcome remains unknown. A late result cannot restore the editor. |
| Lose the reply after dispatch | 1 | Check the application list. Only secret-bearing profiles mention an undisplayed secret. |
| Clear a validated success | 1 | Keep the confirmed creation outcome specific to that profile and remove any secret. |

The failure contains a synthetic sensitive marker. The test checks the final state and rendered recovery text for that marker without printing it. The [test inventory](../../eng/admin-ui/editor-test-identities.json) includes the new case.

## Integrated coverage

The [verified browser run for the preceding UI revision](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50833516818/attempts/2) passed all eight ApplicationLifecycle and ApplicationEditor jobs across Chromium and WebKit with PostgreSQL and SQL Server.

- [Pending lifecycle](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/ApplicationPendingLifecycle.cs) pauses real TLS writes, joins the owned work, counts requests and checks the results of navigation, visibility loss and session expiry. The original deadline case exercises replacement.
- [Working states](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EditorRecoveryWorking.cs) hold a read or proof acquisition. Stopping must leave the store unchanged with no mutation sent.
- [Failure controls](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EditorRecoveryFailures.cs) include a committed replacement with a lost response and check the revision and audit count. The all-profile lost creation replies above are simulations. They do not establish whether an individual registration committed.

No production request or operator credential is needed. Keep response bodies, application identifiers, screenshots and credential values out of retained results.
