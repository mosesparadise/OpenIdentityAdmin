# Per-module observation review

[Scope and exclusions](coverage.md) · [Policy](../../eng/coverage-policy.json) · [Raw bounds gate](../../scripts/check_coverage_bounds.py) · [Candidate identity](workflow.md)

FR-21/22 and NFR-11. This review covers the reported counts for [main run 52998229549](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52998229549) on commit `e9bfb23822115f17ddacaada7ca4ece87f2e6af0`, tree `743585655c0fc7bda34e2ee7d13c6e27feb5735a`. This was a direct push to main with 155 successful jobs on attempt 1. The [coverage job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52998229549/job/164129540057) reported all 17 required modules. Its reported foundation-coverage artifact ID `18346528658` and SHA-256 `7721f8ef95919d04d2b9ee5fbfa84a8fe9d4a288cd5b1a148534c6c497a876b1` matched the GitHub artifact metadata. No archive bytes were independently rehashed for this review.

## Results for this revision

All modules meet the 90% line floor and all 15 with a measured branch population meet the 80% conservative branch floor. The table omits the common `IdentityPlatform.` prefix. Extra hits are the covered count above the smallest passing integer at that fixed denominator. Percentages are rounded for display only. Two provider hosting assemblies recorded 0/0 branches. The [statistics function](../../scripts/coverage_bounds.py) flags these empty populations. They supply no observed branch outcomes.

| Module | Lines | Rate | Extra line hits | Branch lower bound | Rate | Extra branch hits |
| --- | --- | --- | --- | --- | --- | --- |
| Core | 1224/1286 | 95.18% | 66 | 1363/1622 | 84.03% | 65 |
| Infrastructure | 15824/17147 | 92.28% | 391 | 8049/9839 | 81.81% | 177 |
| ServiceDefaults | 133/133 | 100.00% | 13 | 130/132 | 98.48% | 24 |
| Migrator | 923/965 | 95.65% | 54 | 546/625 | 87.36% | 46 |
| AuthServer | 12489/13378 | 93.35% | 448 | 9695/12037 | 80.54% | 65 |
| Admin.Api | 4324/4649 | 93.01% | 139 | 2385/2938 | 81.18% | 34 |
| Admin.Bff | 7208/7612 | 94.69% | 357 | 5718/6909 | 82.76% | 190 |
| Worker | 370/395 | 93.67% | 14 | 116/122 | 95.08% | 18 |
| AppHost | 670/695 | 96.40% | 44 | 313/368 | 85.05% | 18 |
| Database.Abstractions | 111/112 | 99.11% | 10 | 71/78 | 91.03% | 8 |
| Database.PostgreSql | 97/97 | 100.00% | 9 | 14/14 | 100.00% | 2 |
| Database.SqlServer | 94/94 | 100.00% | 9 | 18/18 | 100.00% | 3 |
| Database.Hosting | 42/44 | 95.45% | 2 | 14/16 | 87.50% | 1 |
| Database.PostgreSql.Hosting | 13/13 | 100.00% | 1 | 0/0 | No branches | — |
| Database.SqlServer.Hosting | 13/13 | 100.00% | 1 | 0/0 | No branches | — |
| Sample.Client | 997/1079 | 92.40% | 25 | 616/726 | 84.85% | 35 |
| Sample.Api | 119/124 | 95.97% | 7 | 58/68 | 85.29% | 3 |

Infrastructure has the lowest line rate. AuthServer has the lowest nonempty branch rate, with 65 outcomes above the minimum. Database.Hosting has just one extra covered branch outcome at its current denominator. Prioritize review when code changes those decisions or denominators. Do not transfer these results to another revision or infer numeric frontend coverage.

## Independent check

1. Confirm the run, commit, tree, attempt and job identity. For a new candidate require the original identity-bound reports, trusted build inputs, merged line union and conservative method condition calculation. Keep report digests and artifact provenance with the private review.
2. Require exactly one entry per policy module. Require nonnegative integer counts with hits no greater than totals, positive line totals and a zero-branch flag exactly when the branch total is zero. Investigate new empty branch populations and changes to exclusions.
3. Compare ten times the covered lines to nine times total lines and five times the branch lower bound to four times total branches. Derive margins from the integer minimum. Reject a shortfall on either axis in any required module.
4. Recheck allocation and unresolved mutations separately. A measured hit cannot establish an assertion's quality, runtime module attestation or release approval.

The [original bounds tests](../../scripts/test_coverage_bounds.py) exercise lossy merged observations and partial branches. The [identity tests](../../scripts/test_coverage_identity.py) cover build substitution and missing inputs. Keep the [summary CLI regression](regressions.md#standalone-coverage-reproduction) separate from candidate measurements.
