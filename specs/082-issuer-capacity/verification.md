# Verification history · Issuer capacity

[Tasks](tasks.md) · [Bounds](bounds.md)

## T001 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02–05/10

On Linux at `eff428ce`, `python3 scripts/capacity/preflight.py --managed-tokens 10000 --managed-authorizations 0` returned the expected blocked exit 1. It reported a 37,200 admission ceiling and 10,000 retained slots. `python3 scripts/test_capacity_preflight.py` passed five tests and `python3 scripts/test_capacity_topology.py` passed seven. The source review traced the revoked device seed, shared counts, managed issuance and retained catalogue markers. This documents the baseline and proposed bounds only. No new provider run, throughput result or release assertion.

Architecture review identified a 20 ms serialized-work budget at the target rate. Separate lock wait from hold time in T012–T013. Test and security review distinguished commit from server publication. T007 and T009 now require positive evidence of each for credit, preserve committed records on lost replies and include FR-02/12. The instruction check, assurance integrity check, eight scope cases and local link and task checks passed.

## T002 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02/03/05/10

In the PostgreSQL last-slot case the previous implementation made 80,182 issuer reader advances across final admission and overflow with 19,999 historical access tokens. The new regression failed at the 500-call ceiling. The request-history control passed. The counter includes end-of-reader probes and other issuer queries. It measures neither execution plan work nor latency.

The revised query aggregates access history under the governance lock. It reconciles the bounded remaining metadata with the aggregate and retains managed request type, terminal status and expiration checks. Architecture, performance and security review confirmed the shared total still includes every managed status. SQL Server can equate space-padded strings under binary collation. T003 must distinguish them before assigning a different pool. Test review required refreshing the source binding. The preflight rejected the changed source, then all five cases passed after review. The locked .NET 10.0.405 administrator build passed after fixing two formatting errors. The code quality check passed.

Run `dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore --filter 'FullyQualifiedName~ManagedCacheHistoryTests&Provider=PostgreSql' --parallel none` and repeat with `SqlServer` on Linux with the Aspire development trust configured. All three PostgreSQL cases passed. The first SQL Server attempt could not start the disposable database with no free disk. All three setup attempts failed. Retain this separately from the rerun after reclaiming unused Docker build cache.

All three SQL Server cases passed on the fresh rerun. Both engines met the 1–500 advance bound for access history, enforced the final slot and denied overflow. The independent retained request and authorization controls passed. These observations cover the issuer fixture only.

## T003 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02/03/05/10

The split uses policy-owned native rows on each read. The canonical machine access subset now has 110,000 slots and all other managed tokens retain 20,000. The provider comparison places a non-space marker after each type and profile. The native interactive test seeds one machine access row plus uppercase and space-padded types. Last-slot acceptance and the following denial together require counting both malformed rows in the other pool. Source review covered issuance, cache, consent, device and refresh deltas, authorization occupancy and the application grant worker. Architecture and security review found no new trust or deletion path. Test review confirmed preflight and the mixed history case. Machine saturation and lifecycle evidence follow separately.

With SDK 10.0.405 the locked build and code quality passed after naming the test padding constant. Run the T002 command with filter `(FullyQualifiedName~ManagedCacheHistoryTests|FullyQualifiedName~MachineClientJourneyTests|FullyQualifiedName~KeyedMachineJourneyTests)&Provider=PostgreSql` and repeat with SqlServer. Five cases passed on each engine, including both machine credential types. The first concurrent comparison host crashed and executed zero tests. It supplies no evidence.

Rebuilt `81235ef6` in isolation with only the new history test. On PostgreSQL it returned 503 instead of the expected final redirect and the separate request-history case passed. This reproduced the old combined quota independently of the host crash.

Five preflight tests passed after binding the profile rules, schema, limits and issuance. With `--managed-tokens 10000 --machine-tokens 0 --managed-authorizations 0` the revised [command](../078-capacity-evidence/quickstart.md#review-admission-and-storage-before-running) reported 110,000 available machine slots and exit 1 because admission still caps exchanges at 37,200. Omitting the machine subset returned exit 2. No database performance claim follows from the split.
