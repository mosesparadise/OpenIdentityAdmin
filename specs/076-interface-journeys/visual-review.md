# T017 · Responsive layouts and visual review

**Product review pending.** FR-19 and NFR-12 require human review of the light and dark appearances. The measurements below cover part of the [interface inventory](../../docs/engineering/interface-inventory.md). The [design contract](../../docs/approved-v0.2/07-design-system.md) also calls for loading, empty, error, long content and sensitive states. Inspect those in disposable sessions without retaining authenticated screenshots or form values.

## What changed

The signed-out overview in [run 51473458226](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51473458226) placed the last line of the product name about 15 pixels into the right margin on a 320 CSS pixel screen. The document still fit the viewport. PostgreSQL and SQL Server produced identical anonymous captures within each engine at 320, 768 and 1280 in light and dark. The [ten issuer login and failure references](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser/Baselines/README.md) matched both Chromium provider captures byte for byte. Those images exercise the issuer independently of this workspace stylesheet.

The heading now scales within the mobile breakpoint and can wrap long words. The real browser test waits for the signed-out heading after changing appearance, measures each line against its container and checks control height, page overflow, navigation and accessibility. A separate [shell check](check-reflow.cjs) uses the generated UI with local anonymous responses, a wide fallback font and no external traffic. It covers all 12 routes at widths 320, 640, 641, 768 and 1280 by 900 in both themes. Testing both sides of the 640 breakpoint exercises the switch between the menu button and sidebar.

## Overview candidates for review

[Run 51487648660](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51487648660) passed all 155 checks for [the implementation](https://github.com/mosesparadise/OpenIdentityAdmin/commit/4a7954889c5ac4441cb6d679a708ec82ee1af67d). The screenshots below are the unmodified, anonymous Chromium captures from PostgreSQL at a 900 CSS pixel viewport height. Open each image to inspect the full page. The narrow view scrolls vertically. These are candidates for a human decision. No images are automatically accepted.

| Width | Light | Dark |
| --- | --- | --- |
| 320 | ![Signed-out overview in light at 320 pixels](candidates/light-320.png) | ![Signed-out overview in dark at 320 pixels](candidates/dark-320.png) |
| 768 | ![Signed-out overview in light at 768 pixels](candidates/light-768.png) | ![Signed-out overview in dark at 768 pixels](candidates/dark-768.png) |
| 1280 | ![Signed-out overview in light at 1280 pixels](candidates/light-1280.png) | ![Signed-out overview in dark at 1280 pixels](candidates/dark-1280.png) |

The review covered 24 captures. PostgreSQL and SQL Server produced identical bytes for each corresponding image in both Chromium and WebKit. Only the 320-pixel views changed from the prior run. The product name now fits inside the margin in both engines. Navigation, sign-in, cards and footer remain visible. Native appearance selectors vary between engines.

The artifact archives matched GitHub's SHA-256 digests. The Chromium archive IDs were 17728564501 and 17729084875, and the WebKit IDs were 17729792085 and 17731097463. Check the six retained candidates from this directory with the following command.

```bash
sha256sum --check <<'EOF'
fa3fcfb92009a2ba1ac1a5169e0d52cd31fc00509dee94bc88cfc1dd4f5cf02d  candidates/light-320.png
cea0169a63b71012161d96bf50d77a290b81b3806cb123b753a5c0f8fc22bc7f  candidates/dark-320.png
8173610a589401aa1e0ccb198758c605df4ced91bbc87014605bf7effba005eb  candidates/light-768.png
a51d9543c23a9bb9e9c4f64f0877cd3af436b695e083c9a23b057bb307ac7852  candidates/dark-768.png
4063d6cd8170b2b360cddb223711e9fda366add98561983b1f047fa9664e583b  candidates/light-1280.png
82ef4454e57174eeede003b3c0de4812104a4185e6c5b3d11cd4d007fea1cc90  candidates/dark-1280.png
EOF
```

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

## Recovery cancellation regression

[Run 51498653759](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51498653759/attempts/1) failed the WebKit SQL Server recovery cancellation focus check. Opening a row immediately after search could leave the search effect pending. That effect consumed the new return target, so cancelling recovery focused the directory heading. The directory now completes search focus during layout, before interaction with the new row.

The shell check also exercises a synthetic directory with local read-only responses. A mutation observer activates recovery as soon as the replacement row appears, then the test cancels with Enter and checks the original button regains focus. The previous bundle returned to the heading in eight Chromium reproductions. The corrected one returned to the button in all eight repetitions in each engine. The real user directory test still requires the filtered GET, a visible returned row and keyboard focus without moving it programmatically. All four directory cases and all four anonymous workspace cases passed locally on both engines and both databases.
