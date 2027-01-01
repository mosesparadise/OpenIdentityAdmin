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
