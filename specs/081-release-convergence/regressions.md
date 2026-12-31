# Verified defect regressions

[Requirements](requirements.md) · [Verification history](verification.md) · [Coverage inventory](coverage.md)

FR-16/21/22 and NFR-01/11/12. Preserve the failing input or event and first passing correction separately. These entries cover verified defects in this convergence work. They do not close unrelated product findings or independently establish release readiness.

| Trigger and scope | Failure and correction | Permanent check and expected result |
| --- | --- | --- |
| Dependency audit on [T001](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52812547758) · API documentation and generation | GHSA-2xrw-5p2q-h55j affected js-yaml 4.3.2. Pin 4.3.3 in the viewer rebuild and generator, and verify the actual emitted inputs. | [Supply chain](../../scripts/test_contract_supply_chain.py) · `test_swagger_yaml_requires_the_fixed_emitted_source_and_matching_bundle` and `test_swagger_receipt_must_identify_both_changed_inputs_even_after_rehashing` reject stale selections and incomplete receipts. Keep live advisory checks and independent rebuild evidence. |
| Demo container [MSB3030](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52862794218) · published viewer notices | The old explicit notice exception omitted the selected input. Update the tracked context and compare the resulting notice to the release copy. | [Release tests](../../scripts/test_release.py) · `test_Given_selected_viewer_notices_When_building_demo_Then_include_the_release_copy` guards the explicit entry. Require real demo publication to catch later overriding exclusions. |
| New proof boundary [partition failure](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52949263988) · both providers | The new HTTP test raised standard and combined totals. Corrected expectations passed on [the updated head](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52951334853). | [Lifecycle selection](../../scripts/test_lifecycle_selection.py) · `test_Given_ScheduledPartitions_When_Combined_Then_EveryReviewedProviderCaseAppearsExactlyOnce` and [HTTP selection](../../scripts/test_issuer_selection.py) · `test_Given_ReviewedGroups_When_Combined_Then_All294HttpCasesAppearExactlyOnce` require complete disjoint groups. |
| [Standalone coverage summary](../../scripts/check-coverage.py) · shared tooling | A later duplicate normalized package replaced a failing module. Non-finite, malformed, out-of-range and rounded rates could misstate the result. Reject ambiguous inputs and compare exact decimal fractions. | [Coverage CLI tests](../../scripts/test_coverage_gate.py) · `test_duplicate_module_cannot_replace_a_failing_result`, `test_rates_must_be_finite_fractions_without_rounding_up` and `test_invalid_document_fails_without_a_traceback`. Preserve exact-threshold success, independent line and branch failures and missing-module rejection. |

## Standalone coverage reproduction

Run `python3 scripts/test_coverage_gate.py` in a clean checkout. The test generates a report with every required module. The first module records half its lines hit, followed by a second entry at 100% under its original name or the equivalent DLL name. Both forms must fail. Other fixtures put a single rate above one, just below a threshold, or outside the permitted decimal syntax. Check the exit status and fixed diagnostics without logging the supplied document.

The [pre-fix run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52971587175/job/164009371338) on `25210904` reproduced successful exit codes for both duplicate inputs, 1.01, Infinity and the below-floor line fraction. Invalid documents and several malformed rates lacked the expected diagnostics. The corrected head requires a new full run.

The [CI coverage gate](../../scripts/check_coverage_bounds.py) uses original method evidence and verifies the merged line union. Continue to use it for candidate evidence. The standalone summary cannot recover lost branch information.

## Follow-up

Track the incremental DLL copy observation separately from the advisory. Keep rebuild, package and served-byte checks. The underlying equal timestamp and size behavior needs a fresh incremental build exercise when changing the pinned viewer. Reconcile intermittent browser and hosted transport failures separately, retaining all attempts.
