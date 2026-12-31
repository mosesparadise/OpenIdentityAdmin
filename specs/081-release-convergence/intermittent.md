# Intermittent verification results

FR-21/22 and NFR-08/09/11/12. Lead roles are test engineering for browser behavior and operations for transport and runner issues. All four observations remain open. The evidence leaves all existing deadlines and acceptance rules in force.

| First observation | Narrowest verified stage | Recovery and next observation |
| --- | --- | --- |
| [Coverage on #375](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52878336223/job/163738682578) | The request for an artifact download URL ended in ECONNRESET before local coverage evaluation. | [Attempt two](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52878336223/attempts/2) passed on the same head. Preserve transfer outcome, original artifact IDs, digests and attempt numbers. Never substitute an older input. |
| [Enrollment on #376](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52901045653/job/163776803656) | PostgreSql, WebKit, dark theme, width 1280. At [the observed revision](https://github.com/mosesparadise/OpenIdentityAdmin/blob/74270e0c12e6b373a028f42fea0ee744a5fe79f6/tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EnrollmentBrowserTests.cs#L165) the wait for the security page expired after the redirect and proof window checks. | The original log cannot establish whether the URL changed. The [new observation](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EnrollmentNavigation.cs) samples the exact URL match once on timeout. Current, different and unavailable are distinct fixed messages. None establishes page readiness. |
| [Demo on #376](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52901045653/job/163806571909) | SqlServer, Chromium. ERR_NETWORK_CHANGED occurred during the [first cookie-free HTTPS request](../../tests/aspire/IdentityPlatform.AppHost.Tests/Features/LocalDemoNavigation.cs#L28). | Keep the no-cookie, no-redirect, response and health checks. Capture runner image, restart stage and transport category. No evidence identifies why the network changed. |
| Local T001 [contract viewer](../../tests/contracts/IdentityPlatform.Api.Contracts.Tests/Features/Documentation/ViewerTests.cs) | WebKit Scalar dark mode exceeded the five-second wait during concurrent builds. | All seven cases passed in isolation. Compare runtime, engine build and runner load at the same revision and deadline. The cause remains unconfirmed. |

The [third attempt on #376](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52901045653/attempts/3) passed on the same head. These recoveries do not resolve the original failures. Compare complete independent runs at a fixed revision with unchanged selection. Require an owner, reproducible regression and reviewed correction for a confirmed defect. Keep unexplained failures in the candidate assessment.

## Focused reproduction

Use disposable Linux verification environments with the pinned SDK, restored and built solution, supported browser installations and both database images. Execute the affected selections using the same environment and prerequisites as the [workflow](../../.github/workflows/verify.yml). Run the full matrix separately.

```sh
python3 scripts/verify.py PostgreSql --partition administrator --browser webkit --browser-story Accounts
python3 scripts/verify.py SqlServer --partition apphost --apphost-group LocalDemo
python3 scripts/verify_contracts.py webkit
python3 scripts/verify.py unit
```

The [AppHost harness case](../../tests/aspire/IdentityPlatform.AppHost.Tests/Features/LocalDemo/EnrollmentNavigationTests.cs) runs in the unit profile. It checks successful navigation, cancellation, one probe and one wait, private timeout inputs and unavailable location. Preserve only bounded categories, timing, synthetic case identity and restricted run references. Exclude browser locations, raw exceptions, session material, screenshots, HTML and download credentials from reports.
