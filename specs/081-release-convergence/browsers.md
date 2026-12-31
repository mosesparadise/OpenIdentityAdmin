# Browser journeys and outstanding evidence

[Requirements](requirements.md) · [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md) · [Selection](../../scripts/browser_matrix.py) · [Reproduce](quickstart.md)

FR-01–17/19/21 and NFR-08/09/12/14 require browser review. Compare current selection with each provider's observed results, including the actual test names and any missing executions. This report inventories obligations. It cannot establish browser support or accessibility.

| Surface | Chromium required | WebKit required | Firefox deferred | Other deferred |
| --- | ---: | ---: | ---: | ---: |
| [Issuer](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser) | 60 | 58 | 60 | 2 WebKit |
| [Administration](../../eng/administrator-test-matrix.json) | 186 | 186 | 186 | 0 |
| [Viewer and generated consumer](../../eng/contract-test-matrix.json) | 7 | 7 | 7 | 0 |
| [Local demo and navigation](../../tests/aspire/IdentityPlatform.AppHost.Tests/Features/LocalDemo) | 6 | No group | No group | 0 |
| [Sample client and API](../../tests/aspire/IdentityPlatform.AppHost.Tests/Features/Samples) | 4 | 4 | No group | 0 |

Counts represent planned case executions. Both databases contribute equally. Contract cases use a shared host, so each engine contributes once. Each sample group includes registration and clone journeys on both providers. A Firefox sample group has no declared counterpart. The [sample scope](../024-aspire-sample-client-api/spec.md) keeps Firefox open. Require actual evidence or an approved scope decision before release. The demo exercises three Chromium cases per database. Document any further engine obligations for that profile separately.

The 773 declared executions exclude undeclared profiles. Restoring the 255 deferred executions alone cannot establish the full nightly, dependency-change and release evidence required by [verification policy](../../docs/approved-v0.2/05-verification-operations.md).

The [administrator groups](../../eng/test-matrix.json) contribute 93 identities per provider and engine. Compare accounts (16), security (5), sessions (13), login (9), editor (1), authority (1), lifecycle (2), managed consent (1) and protection (45). Protection divides into sessions (16), applications (27) and retirement (2). A [provider review](providers.md) link may point into this inventory. Count the same case only once per provider and browser.

## Release follow-up

- Preserve the [Firefox history observation](https://github.com/mosesparadise/OpenIdentityAdmin/issues/70) and original assertion. Restore all 25 deferred Firefox partitions covering 253 planned executions after resolving the evidence gap. Re-evaluate CI and coverage obligations from the current groups. Historical partition totals in A-009 predate subsequent splits.
- Re-establish the certificate-specific negative signal for [issuer login](../../tests/aspire/IdentityPlatform.Issuer.Tests/Features/Browser/LoginBrowserTests.cs) on both WebKit providers. Generic cancellation does not establish certificate rejection. Retain the exact [deferral receipt](../../scripts/browser_deferrals.py) on internal runs.
- Require actual reports for the restored cases, compare both themes and viewport behavior and reconcile [human review](../../docs/approved-v0.2/05-verification-operations.md) independently. A report with zero observations leaves these decisions open.
