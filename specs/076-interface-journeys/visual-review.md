# T017 · Responsive layouts and visual review

**Product review pending.** FR-19 and NFR-12 require human review of the light and dark appearances. The measurements below cover part of the [interface inventory](../../docs/engineering/interface-inventory.md). The [design contract](../../docs/approved-v0.2/07-design-system.md) also calls for loading, empty, error, long content and sensitive states. Inspect those in disposable sessions without retaining authenticated screenshots or form values.

## What changed

The signed-out overview in [run 51473458226](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51473458226) placed the last line of the product name about 15 pixels into the right margin on a 320 CSS pixel screen. The document still fit the viewport. PostgreSQL and SQL Server produced identical anonymous captures within each engine at 320, 768 and 1280 in light and dark. The [ten issuer login and failure references](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser/Baselines/README.md) matched both Chromium provider captures byte for byte. Those images exercise the issuer independently of this workspace stylesheet.

The heading now scales within the mobile breakpoint and can wrap long words. The real browser test waits for the signed-out heading after changing appearance, measures each line against its container and checks control height, page overflow, navigation and accessibility. A separate [shell check](check-reflow.cjs) uses the generated UI with local anonymous responses, a wide fallback font and no external traffic. It covers all 12 routes at widths 320, 640, 641, 768 and 1280 by 900 in both themes. Testing both sides of the 640 breakpoint exercises the switch between the menu button and sidebar.

## Reproduce

Use the pinned tools and trusted disposable browser setup in the [workspace instructions](../073-interface-readiness/quickstart.md). Restore and build first. Run from the repository root for each installed Playwright engine, using the corresponding browser directory. Install DejaVu Sans on the layout runner to reproduce the wide font.

```bash
export PLAYWRIGHT_PACKAGE="$PWD/tests/aspire/IdentityPlatform.Administrator.Tests/bin/Debug/net10.0/.playwright/package"
export IDENTITY_TEST_BROWSER=chromium
(
  cd src/frontend/IdentityPlatform.Admin.Ui
  node ../../../specs/076-interface-journeys/check-reflow.cjs "$IDENTITY_TEST_BROWSER"
)
dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --parallel none \
  --filter 'FullyQualifiedName~WorkspaceBrowserTests.Given_AnonymousWorkspace'
```

Compare the six anonymous views in each provider’s `workspace-presentation` folder. Use the same engine and environment for pixel comparisons. Keep the issuer's existing pixel tolerance unchanged. Review every visual change individually, including font and runner changes.

## Human review

At each width check readable title wrapping, navigation, appearance controls, card boundaries, sign-in action and footer. Inspect the [issuer references](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser/Baselines/) and the [registration scenarios](../074-application-readiness/presentation.md) alongside the corresponding live states. Include actual zoom, focus visibility and recovery from errors. Record only the build or image reference, reviewer and date, browser and OS, theme and viewport, state, decision and any defect reference. Distinguish approval of a specific screenshot set from coverage of all product journeys. No review is implied by a passing test run.
