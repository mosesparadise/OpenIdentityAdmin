# Application creation review

## Open evidence

The twenty [delivery tasks](tasks.md) cover the registration journey. M09-A remains open. The [verification notes](verification.md) and [state inventory](research.md) distinguish automated results from human acceptance.

- **FR-19** · Review remaining application list, details, maintenance and recovery text and the other [workspace and issuer surfaces](../../docs/engineering/interface-inventory.md). The current source checks cover the registration form, pending view, heading and validation messages. They do not establish that every rendered string is externalized.
- **NFR-09** · Run the [trained administrator exercise](timing.md). Have a qualified reviewer assess keyboard order, screen reader announcements, real zoom, reflow and WCAG 2.2 AA. Check that a summary link lands visibly, correction preserves focus, stopping describes the uncertainty, confirmation is distinct from a read and the one-time value is never announced automatically. Use disposable inputs. Record no secret or private material.
- **NFR-12** · Review and approve safe light and dark baselines. Check required Chromium, Firefox and WebKit nightly and release evidence on both providers. Investigate intermittent browser and infrastructure failures before claiming stable regression coverage.

Record build, date, browser, OS, provider, theme, viewport and zoom, assistive technology, reviewer, observed outcome and any remediation reference. Keep unresolved failures visible and follow the [manual review procedure](../073-interface-readiness/quickstart.md). No qualified sign-off or trained participant result is recorded here.

## Pull request checks

The baseline [#252](https://github.com/mosesparadise/OpenIdentityAdmin/pull/252) landed as `4f28a1e0`. Each row below has a single squash commit with the tested file tree and the preceding merge as its parent. Each pull request opened after the preceding merge. The T020 pull request carries this review itself and its own checks.

The documentation workflow selects four checks and skips 19 jobs by design. Full verification requires 155 successes. The linked attempts include final verification acceptance.

| Task | Pull request | Main commit | Verification | Checks passed |
| --- | --- | --- | --- | ---: |
| T001 | [#253](https://github.com/mosesparadise/OpenIdentityAdmin/pull/253) | [`fb439d8a`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/fb439d8a5500bc271ffda292bcf68400a6c63f66) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50664613135/attempts/1) | 4 |
| T002 | [#254](https://github.com/mosesparadise/OpenIdentityAdmin/pull/254) | [`6c7efc81`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/6c7efc817a52d99a29ebe39e5480d36607121852) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50665248244/attempts/1) | 4 |
| T003 | [#255](https://github.com/mosesparadise/OpenIdentityAdmin/pull/255) | [`245575a9`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/245575a930209f99b6f6a19a67d3900878b72ca3) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50665471540/attempts/1) | 155 |
| T004 | [#256](https://github.com/mosesparadise/OpenIdentityAdmin/pull/256) | [`c725b8bd`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/c725b8bd21c451467939625ec16ce17fda6e35b5) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50672108465/attempts/2) | 155 |
| T005 | [#257](https://github.com/mosesparadise/OpenIdentityAdmin/pull/257) | [`e5667802`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/e56678025bb7a4d765646263a72b2d85a8ba3b69) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50686111721/attempts/1) | 155 |
| T006 | [#258](https://github.com/mosesparadise/OpenIdentityAdmin/pull/258) | [`536e4810`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/536e4810ff158fe8beee995df3af56216ad9ca57) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50694562920/attempts/1) | 155 |
| T007 | [#259](https://github.com/mosesparadise/OpenIdentityAdmin/pull/259) | [`868b87e6`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/868b87e6fa85f1e7171ea5a58f200acaa7c4afbe) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50703502205/attempts/1) | 155 |
| T008 | [#260](https://github.com/mosesparadise/OpenIdentityAdmin/pull/260) | [`1522eb42`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/1522eb428501791b396401acd7ec27c8907c6a3b) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50713100540/attempts/2) | 155 |
| T009 | [#261](https://github.com/mosesparadise/OpenIdentityAdmin/pull/261) | [`445740de`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/445740deaa1f64b3d0200277ef5c3b1aef3f0076) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50729286387/attempts/1) | 155 |
| T010 | [#262](https://github.com/mosesparadise/OpenIdentityAdmin/pull/262) | [`9671186a`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/9671186a7dd70d11e8534cf6f83380fc27266f05) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50739484022/attempts/1) | 155 |
| T011 | [#263](https://github.com/mosesparadise/OpenIdentityAdmin/pull/263) | [`ce78a33b`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/ce78a33b72d7803bcd0ce69abc71798c41cb258b) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50750888408/attempts/2) | 155 |
| T012 | [#264](https://github.com/mosesparadise/OpenIdentityAdmin/pull/264) | [`97ea73c5`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/97ea73c50f21dfdf387354e44be5369ecc6126b2) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50772408695/attempts/1) | 155 |
| T013 | [#265](https://github.com/mosesparadise/OpenIdentityAdmin/pull/265) | [`db6e00ad`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/db6e00ad40e3237da942f6ad55715c4af67d8edb) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50786649746/attempts/1) | 155 |
| T014 | [#266](https://github.com/mosesparadise/OpenIdentityAdmin/pull/266) | [`b81f8bfe`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/b81f8bfe5abbc86d3d26d63ac3f565fb118c1961) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50803631911/attempts/1) | 155 |
| T015 | [#267](https://github.com/mosesparadise/OpenIdentityAdmin/pull/267) | [`d5c8e644`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/d5c8e6440be9c77c5b46fcda5a90089725b243bb) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50816688376/attempts/1) | 155 |
| T016 | [#268](https://github.com/mosesparadise/OpenIdentityAdmin/pull/268) | [`8792f1ad`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/8792f1ad006b8f36daac399b0d7638009785aadc) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50833516818/attempts/2) | 155 |
| T017 | [#269](https://github.com/mosesparadise/OpenIdentityAdmin/pull/269) | [`193d33ca`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/193d33ca530ecabf3aff395ad0d6292cd242a821) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50860384948/attempts/1) | 155 |
| T018 | [#270](https://github.com/mosesparadise/OpenIdentityAdmin/pull/270) | [`4d64b288`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/4d64b288b3983c78a7c73641a86754b4883a8559) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50878454730/attempts/2) | 155 |
| T019 | [#271](https://github.com/mosesparadise/OpenIdentityAdmin/pull/271) | [`0bf3c35c`](https://github.com/mosesparadise/OpenIdentityAdmin/commit/0bf3c35cb7aa1681ec25949d26d3fb9ca9b4a4df) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50903490560/attempts/1) | 4 |

### Earlier attempts

The following first attempts required a full rerun on the same commit. Each second attempt passed all 155 checks. The reruns establish a passing revision while the underlying intermittent causes remain unresolved.

- [T004](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50672108465/attempts/1), [T011](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50750888408/attempts/1) and [T018](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50878454730/attempts/1) saw the WebKit federation journey receive HTTP 200 while expecting a 302 redirect. T011 also exceeded time limits during static analysis and SQL Server application grant verification.
- [T008](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50713100540/attempts/1) exceeded the 30-minute PostgreSQL administrator protocol mutation job limit.
- [T016](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50833516818/attempts/1) timed out waiting for WebKit navigation in the SQL Server security journey.

### Viewer dependency finding during T020

The [first contract check](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50905745870/job/157137648581) stopped on a newly published high-severity parse5 advisory. The [assessment](../../eng/contracts/vendor/activation-review-2026-12-21.json) records the exact inventory and the [deployment constraints](../../eng/contracts/README.md#selected-documentation-viewers) for FR-16, NFR-01 and NFR-14. The parser is part of Scalar’s browser bundle. Permission filtering and restricted contract sources reduce exposure. Neither proves safe handling of all input.

Security and test reviewers flagged this distinction. The review keeps the finding open for remediation and release assessment. The selected assets and deployment are unchanged. The evidence now binds the exact request check and shared document generator as well as the existing protected viewer files.

The prior review rejected the new response locally. The updated live check and nine supply-chain tests passed. An altered advisory still failed. With the installed browser paths selected, 38 documentation and configured viewer cases passed in each of Chromium and WebKit. The authenticated viewer test passed on both databases in both engines. These checks exercise the deployment controls. They do not qualify a patched parser.
