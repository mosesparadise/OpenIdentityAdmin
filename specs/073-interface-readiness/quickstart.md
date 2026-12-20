# Check the administrator workspace and issuer sign-in

Use a disposable development environment. From the repository root use the pinned .NET SDK, Node and npm versions in the build workflow. Keep the development certificate trusted only for the test hosts. The browser tests require Docker, the matching Playwright Chromium and the repository’s browser trust setup. Follow the [browser workflow](../../.github/workflows/verify.yml) for trust, provisioning and artifact handling.

## Reproduce automated evidence

```bash
dotnet restore IdentityPlatform.slnx --locked-mode
dotnet build IdentityPlatform.slnx --no-restore
npm ci --prefix src/frontend/IdentityPlatform.Admin.Ui --ignore-scripts --strict-peer-deps
python3 scripts/verify_admin_ui.py
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --filter 'FullyQualifiedName~Accounts.AccountTextTests|FullyQualifiedName~Accounts.CompositionTests|FullyQualifiedName~AdministratorUiTests'
export IDENTITY_TEST_BROWSER=chromium
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --parallel none --filter 'FullyQualifiedName~WorkspaceBrowserTests|FullyQualifiedName~SessionLoginPresentationBrowserTests'
dotnet test --project tests/aspire/IdentityPlatform.Issuer.Tests --no-build --parallel none --filter 'FullyQualifiedName~Browser.LoginBrowserTests|FullyQualifiedName~Browser.ContrastExperimentTests'
```

The UI check includes negative inventory controls, route and neutral resource parity, typed and rendered tests, the dependency audit and deterministic shipped files. For a quick route and resource check, run `python3 scripts/check_interface_inventory.py`. Review pixel differences against the [canonical environment](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser/Baselines/README.md). Preserve the existing tolerances. Keep captures limited to the established synthetic, credential-empty scenarios.

## Manual review still required

1. On both themes, use the keyboard to skip to content and navigate the collapsed menu. Check Escape returns focus to the trigger and the active route remains clear after resizing. Try actual browser zoom and reflow down to 320 CSS pixels.
2. Check anonymous and signed-in overview guidance, then simulate loss of connectivity and retry. Verify visible focus and screen reader announcements. After expiry check that previous identity details disappear.
3. Use disposable credentials to check password managers, reveal and remask, history navigation, denied and expired interactions, code entry, enrollment and the single display of recovery codes. Check focus, accessible names and error associations with assistive technology. Record outcomes only. Exclude form values, URLs carrying interaction data, codes, cookies and authenticated screenshots.
4. For NFR-09, time a trained administrator creating an application in a disposable workspace. Agree the task and required inputs in advance. Start at the signed-in workspace with the task available and stop at successful registration confirmation. Record elapsed time, retries, blockers and whether the result is within five minutes. A sign-in or automated test duration cannot establish this result.
5. Record the build, provider, browser, OS, assistive technology, viewport, theme, journey, state, reviewer, outcome and remediation reference. Obtain qualified WCAG 2.2 AA review and approval of remaining visual baselines. Retain outstanding gaps in the [inventory](../../docs/engineering/interface-inventory.md) and [roadmap](../../docs/roadmap.md).
