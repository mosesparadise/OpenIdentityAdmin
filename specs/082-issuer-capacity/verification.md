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

### T003 hosted history

[PR #396](https://github.com/mosesparadise/OpenIdentityAdmin/pull/396) merged as `5070a138` with [155 successful jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53079873800/attempts/5) on the final reported attempt. Preserve the original attempts on unchanged `eac89a1b`. A pinned action download timed out before a browser job ran. Rerunning failed jobs produced mismatched coverage attempts, which the gate rejected. A complete rerun hit Chromium ERR_NETWORK_CHANGED on the SQL Server sample home after cookie restoration. The next complete run passed coverage but one restored SQL Server browser-session control failed after all eight mutations were detected. All eight controls passed locally on the same PR commit. The hosted mutation job and final acceptance passed on rerun. The intermittent outcomes remain open for release review.

## T004 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02/03/05/10

The paired `ManagedCacheHistoryTests.Given_LastRetainedNativeSlot_When_CacheThenOverflowRun_Then_ExactHistoricalTokenAndRequestLimitsHold` cases with requests disabled now exercise both pools on the same disposable lease. Require genuine client authentication, one signed machine token accepted by its API, a bounded unavailable response on overflow, retained history and a single committed issuance event. The next interactive request still has its own slot. Check both the final redirect and the subsequent denial.

An independent arithmetic check gave four 25,000-row batches and one 9,999-row batch. Limits one below and one above 110,000 would deny both requests or accept both, respectively. The Cloud executor became unavailable after T003. Require the hosted PostgreSQL and SQL Server jobs and the complete workflow before merging. No local provider result is claimed for T004.

Architecture and test review confirmed the bounded inserts and control cases. Strengthened the denial check to compare the committed token and audit identities in memory as well as checking counts.

### Follow-up runs for T003 and T004

The separate [T003 push run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53101137791) had a host cancellation callback timeout and a failed PostgreSQL image pull. Keep that run as failed. After Cloud recovery the T004 tree `4992416b` built with SDK 10.0.405 and passed the quality gate. Two `Given_LastRetainedNativeSlot` cases passed per provider in the T002 harness. [PR #397](https://github.com/mosesparadise/OpenIdentityAdmin/pull/397) passed [155 jobs on attempt one](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53101554108), including the two previously affected jobs. The squash `823d9ad1` matched the tested tree.

## T005 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02/03/05/10

The shared-secret and signed-assertion journeys reconcile each native entry, its original properties and expiry, the identities of the issuance events and the actual machine budget. Each lease contains one machine. The secret journey retains six tokens after credential replacement, scope withdrawal, reassignment and disablement. The keyed journey retains three after retirement and a completed grant worker job. This includes a committed third issuance for which publication was withheld. The worker must revoke all three while preserving history and occupancy.

Architecture review caught an extra positive exchange in the replacement helper and a governance write in the observer. Account for that exchange and roll back the observation transaction on disposal. Test review covered both credential paths and retained audit identity. The initial quality check rejected method size and unnamed expectations. Extracted the retirement check and named each milestone. The quality check and administrator build then passed.

With the T002 test command and filter `(FullyQualifiedName~MachineClientJourneyTests|FullyQualifiedName~KeyedMachineJourneyTests)&Provider=PostgreSql`, then SqlServer, two cases passed on each engine with no skips. These cases exercise the real local grant worker with a small history. Large revocation backlog drain time remains unmeasured.

## T006 · Scenario 2 · FR-01/02/03/09/12, NFR-04/05/08

The issuer window tracks 600 outstanding or uncredited attempts and 1,800 total admissions in the same fixed minute. A reservation can settle only once and only inside its own minute. Each peer owns its own counters. This step exercises the component in isolation. The HTTP pipeline still uses the original limiter.

Architecture and test review identified a time regression after an expired credit. The first observation of expiry must advance the time floor even before the next reservation. Added `Given_ExpiryObservedThroughCredit_When_TimeRegresses_Then_OtherCreditsCannotReopenTheMinute`. With the earlier implementation it failed and the five other cases passed. After the correction, architecture, security and test review confirmed the one-use rule, elapsed-time checks and independent ceilings.

On SDK 10.0.405 build the host tests and run `dotnet test --project tests/backend/IdentityPlatform.Host.Tests --no-build --no-restore --filter 'FullyQualifiedName~IssuerAdmissionWindowTests' --parallel none`. All six cases passed without skips. These include 2,400 competing reservations and 2,400 concurrent callbacks on one credit. The initial build and quality check caught test formatting and unnamed pending credits. After correction the build and `python3 scripts/check_code_quality.py` passed.

[Initial hosted unit verification](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53119856556/job/164493229407) rejected 2,784 passing tests against a stale expectation of 2,778. Ran the entire host suite locally with the same test command omitting the filter and adding `--report-trx`. All 2,784 passed serially without skips. Checked that each of the six new results appeared exactly once in the full report, updated the required host count by six and validated the full report with `require_complete_trx`. All eight evidence tests passed.

### T006 hosted history

After the inventory correction [PR #399](https://github.com/mosesparadise/OpenIdentityAdmin/pull/399) had a five-minute solution build timeout in static analysis. The other 153 jobs passed, including coverage, before final acceptance failed. Retrying the two failed jobs on unchanged `a1c7166e` produced [155 successful checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53122937794/attempts/2). The squash `aa70245d` matched the tested tree.

## T007 · Scenario 2 · FR-01/02/03/09/12, NFR-04/05/08

The account pipeline reserves before the existing zero-queue concurrency check. A private receipt requires the machine branch of managed issuance, its transaction and immutable parent permit, guarded HTTP completion, both joined watchdogs and no observed cancellation. A successful server transfer cannot attest to later client receipt. Transport, client or grant parameters alone cannot authorize credit. Architecture and security review checked this chain. Test review checked the arithmetic, exact error threshold and published examples. Saturation and withheld machine publication are tracked separately in T008 and T009.

Rechecked the preflight inputs, including account setup, machine grant validation, response publication and the per-issuer window. The old digest rejected the integration with exit 2. All five preflight tests passed after the source review. With 10,000 other managed tokens, no machine tokens and zero authorizations, the T003 command now exits 0 with `measurement-required`. Across two uninterrupted peers, at most 111,600 total admissions intersect 30 minutes. The offered exchanges cap modeled successes at 90,000. Adding 20,090 retained machine tokens to both the total and the machine subset reduces headroom to 89,910 and returns exit 1. No throughput or release result follows.

The first builds flagged enum formatting and the changed transport return type in a Kestrel test helper. Updated the helper to assert the actual transfer result after failure or timeout. Independent test review confirmed that unexpected exceptions reach the test. SDK 10.0.405 builds and code quality passed. With the T006 host command and filter `FullyQualifiedName~Features.ProtocolTransport|FullyQualifiedName~IssuerAdmissionWindowTests|FullyQualifiedName~ProtocolClassificationDeadlineTests`, 57 tests passed without skips. This includes completed responses, invalid commit evidence, failed completion after headers and noncooperative deadline aborts.

Using the T002 administrator harness with filter `(FullyQualifiedName~MachineClientJourneyTests|FullyQualifiedName~KeyedMachineJourneyTests|FullyQualifiedName~ManagedInteroperabilityTests)&Provider=PostgreSql`, then SqlServer, all five cases passed on each engine without skips.

### T007 hosted consent control

The [first SQL Server consent run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53132075227/job/164530732289) on `453de7b8` passed 20 of 21 tests. The repeated disclosure journey received 400 instead of 302 after the factor submission. Coverage did not run. The four subset variants passed locally on the original SQL Server build. The hosted failure was reported just after a 30-second boundary. The fixture could select the oldest accepted-window counter, which expires at that transition. The specific cause of the 400 remains unconfirmed.

Use the existing stable proof fixture for both fresh disclosure approvals before starting the next ceremony. It excludes consumed proofs, can wait for one transition and performs no authentication retry. Test review checked the selection and replay constraints. The administrator build and quality gate passed. With the T002 command filtered to `(FullyQualifiedName~Given_AssignedScopes_When_UserConsentsToRequestedSubset|FullyQualifiedName~Given_PublishedBase32Vectors_When_EnrollmentOracleRuns)&Provider=SqlServer`, then PostgreSql, the four disclosure variants and independent factor oracle all passed on each engine without skips.

[PR #400](https://github.com/mosesparadise/OpenIdentityAdmin/pull/400) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53139692500) on corrected `8b280029`, including consent and coverage. The verified squash was `2f04f7d0`.

## T008 · Scenario 2 · FR-01/02/03/09/12, NFR-04/05/08

Expanded `ManagedInteroperabilityTests.Given_AccountCapacityHeld_When_ForwardingIsSpoofed_Then_ProtocolAndDiscoveryAreLimited`. Only the primary admission clock is controlled. Preload reservations directly on that host's real window and issue the deciding requests through Kestrel. The existing 16-slot concurrency denial consumes attempts even with spoofed headers. Once those slots are released the minute remains exhausted. A wrong credential, a verified human code exchange and successful discovery each retain their own charge. Two signed machine exchanges fit through the last uncredited slot, another issuer can issue while the primary is exhausted and the 1,800th total admission still closes the primary. Reconcile exactly four native machine tokens with the successful responses and four audit intents.

Architecture and security review checked peer isolation and test-only setup. Test review identified a weak HTTP-only assertion. Verify the human tokens independently after observing the denial. Join middleware after response completion before checking credit, including discovery. No changes to product clocks, credentials, limits or authentication.

On SDK 10.0.405 the administrator build, code quality and seven managed application selection tests passed. Run the T002 test command with `FullyQualifiedName~Given_AccountCapacityHeld&Provider=PostgreSql` and again with SqlServer. One expanded case passed per provider without skips. Preloading the counters exercises the exact boundaries without measuring sustained request rates.

[PR #401](https://github.com/mosesparadise/OpenIdentityAdmin/pull/401) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53146994411) on attempt one. Verified the squash `a8f4e3e8` against the tested tree.

## T009 · Scenario 2 · FR-01/02/03/09/12, NFR-04/05/08

`MachineClientJourneyTests.Given_LastAttempt_When_MachinePublicationIsInterrupted_Then_OnlyCommittedWorkSurvivesWithoutCredit` reconciles the sole synthetic machine on a fresh lease in four phases. Throwing after the audit save and before commit returns a bounded 503 and leaves no token or audit row. Dropping the response at live publication leaves one pair. Cancelling the actual client at response start requires Kestrel to observe the original request cancellation and leaves two pairs. Advancing only the admission clock and filling the next minute at live publication yields a genuine signed token, validated at its API, with three pairs now retained. Each phase joins middleware and requires discovery to receive a fixed 429. No lost request is retried. T006 covers duplicate credits concurrently.

Architecture, security and test review checked that the transport hook sits outside product staging, restores features and preserves cancellation, independent retained-state checks and the denial oracle. The first build flagged test formatting. After correction, SDK 10.0.405 administrator build and code quality passed. Run the T002 command with `FullyQualifiedName~Given_LastAttempt_When_MachinePublicationIsInterrupted&Provider=PostgreSql`, then SqlServer. Both cases passed without skips.

Used `dotnet run --project tests/aspire/IdentityPlatform.Administrator.Tests --no-build --no-restore -- --pre-enumerate-theories on --list-tests json`. Compared all 3,309 prior names and metadata before adding exactly two discovered provider cases. Full inventory validation passed for 3,311 records including browser cases. Each provider now requires 45 managed issuance cases. Ran the managed application, application, browser session, protocol admission, lifecycle and administrator selection scripts (67 tests), plus provider and browser convergence scripts (18 tests). All passed.

[PR #402](https://github.com/mosesparadise/OpenIdentityAdmin/pull/402) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53156890896) on attempt one. Its squash `cef90d8f` matched the tested tree.

## T010 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Bound the reviewed input set to the real two-peer schedule, including its maximum 300-second warm-up, 1,800-second measurement and independently alternating streams. Existing counts are taken before warm-up. The [operator examples](../078-capacity-evidence/quickstart.md#review-admission-and-storage-before-running) use a five-minute reserve unless a shorter positive warm-up is supplied. Both competing workloads default to zero. This budget uses the maximum possible count of intersecting issuer windows and assumes immediate settlement for measured machine exchanges. T011 checks routing and phase boundaries separately.

Architecture and test review flagged uncredited commitments. A competing committed loss is included in uncredited work and needs one extra retained row. Validate the subset for each peer. With 5,089 prior machine tokens and one such loss per minute on the first peer, storage falls from 89,911 to 89,875 slots while 1,799 total and 599 uncredited permits remain there.

The first local run rejected a stale same-second Python bytecode copy of the source digest. An isolated cache and a forced local recompilation agreed on the reviewed sources. Ran `python3 scripts/test_capacity_preflight.py` (11 controls) and `python3 scripts/test_capacity_topology.py` (seven controls). All passed. CLI controls verified exit 0 for 89,960 available slots, exit 1 at 89,888 and exit 2 for invalid warm-up or an incomplete peer pair.

[PR #403](https://github.com/mosesparadise/OpenIdentityAdmin/pull/403) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53166360654) on attempt one. Verified the squash `50624d52`.

## T011 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

The [timing cases](bounds.md#t011--when-each-arrival-fits) compare the preflight with production admission windows driven by the complete native schedule. Independent architecture and test reviews found an incorrect skew formula despite matching full-minute totals. At 59% with a one-second warm-up Python routed 29 of the first 50 offers to the primary instead of 30, projecting 89,911 successes instead of 89,909. The added test failed before correction. Reviewers checked the corrected modulo calculation against cumulative rounding across 101 percentages and 100 positions each. Added both discriminating cases to each suite. Real completion latency remains unmodeled.

On SDK 10.0.405 the initial seven cases and 2,791 host tests passed before the two regression additions. Rebuilt and ran the T006 command with `FullyQualifiedName~CapacityAdmissionTests` and then the entire host suite with `--pre-enumerate-theories on --report-trx` and default parallelism. Nine focused cases and 2,793 total tests passed without skips. Reconciled each new test exactly once in the full report and advanced the host inventory by nine. Code quality, 16 preflight controls and seven topology controls passed. Exercised the four partial warm-up examples via CLI and verified their exit codes.

[PR #404](https://github.com/mosesparadise/OpenIdentityAdmin/pull/404) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53177387808) on attempt one. Verified the squash `41588068`.

## T012 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Architecture and test review caught a proposed second output marker that would have broken strict receipt validation. Retained the single dataset marker and added a nested, validated series. Reviewers confirmed the fix and the separate traffic minimum. The first .NET build rejected formatting in the removed output. The revised SDK 10.0.405 administrator build and code quality passed. Ran `python3 scripts/test_capacity_rehearsal.py` (ten cases including incomplete and inconsistent series) and `python3 scripts/test_capacity_compare.py` (eight cases). All passed.

Run the T002 command with filter `FullyQualifiedName~CapacityDatasetTests&Provider=PostgreSql` and repeat with SqlServer. Use `--report-trx` with a fresh private results directory for each. Run once with `IDENTITY_CAPACITY_DATASET` unset and repeat with `IDENTITY_CAPACITY_DATASET=population`. The [component results](measurements.md) separate first use from repeats and the acquisition commands from work performed after the lock.

All four fresh leases passed, one per engine and profile, without skips. Verified exact row counts, five advances per read, two equal production budgets on every sample, complete counters and rollback of governance revisions. Checked both small series using the paired receipt validator and independently reconciled population counts before interpreting their timings. The machine pool remained empty.

[PR #405](https://github.com/mosesparadise/OpenIdentityAdmin/pull/405) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53188894430) on attempt one. Verified the squash `ac7946d8`.

## T013 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Architecture and security review confirmed the separate, post-rollback replay of trusted synthetic reads. The prefix and role checks apply only to these known fixture queries. They cannot authorize arbitrary statements. Test review identified a possible swap between the two one-row results. Bound each to its table and aggregate role and added swapped and repeated query controls. The updated review passed.

The initial small captures passed on both engines. After binding query roles, rebuilt on SDK 10.0.405 and repeated the T012 command on all four fresh fixtures. Each ran one case with no skips. Verified ordered summaries, counts and profile-specific occupancy in the result files. Code quality, eleven receipt tests and eight paired comparison tests passed. The [results and call sequence](measurements.md#t013--work-behind-each-result) distinguish plan work from transferred rows. No change to production permissions, queries or lock ordering.

[PR #406](https://github.com/mosesparadise/OpenIdentityAdmin/pull/406) hit the five-minute solution build timeout in static analysis. All other jobs except final acceptance passed, including coverage. Retried only the two failed jobs on unchanged `974b55a9` and verified [155 successes](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53199872752/attempts/2). The squash `007faa00` matched the tested tree.

## T014 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Architecture review confirmed the preparation and final verification run outside timed intervals on one disposable lease. Test review found an ID-only check would miss reassignment of an original token and event counts would miss changes to historical actors and targets. Added an in-memory comparison of token ID, application and subject and repeated the grouped history checks, including the timestamp and expected event fields. Historical event identity is not checked row by row. The issued audit ID set must persist across all timed stages. Added strict traffic profile binding to the small CI receipt. The large profile remains a separate diagnostic.

The first build flagged property formatting. The revised SDK 10.0.405 build and code quality passed. Ran `python3 scripts/test_capacity_rehearsal.py` (12 checks including missing and mismatched retained counts) and `python3 scripts/test_capacity_compare.py` (eight checks). All passed. With `IDENTITY_CAPACITY_DATASET=population`, ran the T012 provider commands with `CapacityTrafficTests` as the filter class. One passed on each engine and the five stage reports validated separately. The [mixed-stage table](traffic.md) includes the observed PostgreSQL latency miss.

Unset the override and repeated with `(FullyQualifiedName~CapacityDatasetTests|FullyQualifiedName~CapacityTrafficTests|FullyQualifiedName~CapacityReplayTests)&Provider=PostgreSql` and SqlServer. Three cases passed per engine with no skips and both small TRX files passed local `rehearse.extract` validation. The local runs used the working tree with the base revision as a local label. Hosted evidence binds the actual build. Corrected the quickstart to match the existing eight-slot driver.

[PR #407](https://github.com/mosesparadise/OpenIdentityAdmin/pull/407) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53212215890) on attempt one. Verified the squash `86f60154`.

## T015 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Architecture review confirmed the start and end conditions for both peers. Authenticated reads bracket each action. There is no requirement that a particular read be blocked on the commit itself. Security and test review identified that existing control access alone would allow a blanket refusal of new machine requests. After disablement and drain, require distinct fresh control exchanges on both issuers and authenticate each on the opposite peer. Both reviewers confirmed the change. The additional controls are outside the five-second measurement.

The first population pair and six small cases passed. Assembly inspection showed that compilation began before the added positive issuance controls. Excluded that pass from the final control evidence.

Rebuilt on SDK 10.0.405, verified the `CapacityWithdrawal.RequireControlAsync` state machine in the assembly and repeated the T014 commands on both engines. All eight final cases passed with no skips. Both small TRX reports passed the extractor. The [observed intervals](traffic.md#t015--online-withdrawal-with-both-peers-warm) include the two additional disabled-target exchanges. Code quality, 12 receipt controls and eight comparison controls passed.

[PR #408](https://github.com/mosesparadise/OpenIdentityAdmin/pull/408) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53223802547) on attempt one. Verified the squash `41642b3d`.

## T016 · Scenario 3 · FR-09/17/21/24, NFR-02–05/08/11

Both mixed streams must reach each peer once in each phase. The primary alone rejects exchanges while its concurrent permits are held. On release, both issuers must issue again in warm-up and measurement. The replay test uses an independent lease of the chosen size. Reconcile the retained token and audit history after contention. The local receipt checker binds dataset, traffic and replay histories on each engine. Hosted receipts remain restricted to the small profile.

Architecture and test review identified that legacy standalone exports did not describe their dataset. New format 2 exports require exact matching counts. The [comparison](../../scripts/capacity/compare.py) rejects mixed versions and profiles and preserves the existing historical comparison of two format 1 exports without attributing a scale.

Built the administrator project on SDK 10.0.405 and passed code quality, 14 receipt and nine comparison controls. Both reviewers confirmed the new export binding. Ran the T014 combined commands first with `IDENTITY_CAPACITY_DATASET=population` then unset. All twelve native cases passed with no skips. Ran `python3 -m scripts.capacity.rehearse local` with `--population` for the first pair and without it for the second. Rechecked both pairs with `python3 -m scripts.capacity.compare` and independent file digests. The local working tree used the base revision as a declaration. The first small export destination collided with a scratch script. Discarded the resulting missing-file rejection, selected a fresh destination and verified both exports before repeating the negative checks. A mixed pair with correct digests and a population receipt supplied as small both returned exit 2.

The [overload and race results](traffic.md#t016--overload-recovery-and-concurrent-grants) retain both deliberate 429s and three 503s per engine. The latter are induced availability failures. No reference run was attempted.

[PR #409](https://github.com/mosesparadise/OpenIdentityAdmin/pull/409) passed [155 jobs](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53233352604) on attempt one. Verified the squash `60ae3cac`.

## T017 · Scenario 4 · FR-21/22/25, NFR-10–12/14

The [2 January reassessment](fixture.md) keeps the existing exception scope, fresh audit and expiry unchanged. With SDK 10.0.405, checked out the pinned source cleanly at `work/provider-compatibility-baseline` and ran `python3 scripts/prepare_provider_baseline.py`. Reconciled lockfile versions and content hashes with all six restored asset files, the runtime dependency subset with the wrapper lock and all output files against the build receipt. Ran all 24 `python3 scripts/test_supply_chain.py` cases. Reapplied `review_assets` to each restored project at the day before, on and after expiry. Five affected projects were rejected at expiry. Core stayed clean.

Restored and built `tests/persistence/IdentityPlatform.Persistence.Tests` in locked mode and supplied the prepared executable and manifest via `PROVIDER_BASELINE_PRODUCER` and `PROVIDER_BASELINE_MANIFEST`. Ran `dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --no-build --no-restore --parallel none --filter 'FullyQualifiedName~MigrationCompatibilityTests&Provider=PostgreSql'` and repeated with SqlServer. Both [upgrade cases](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/MigrationCompatibilityTests.cs) passed without skips on the pinned disposable engines. Rechecked hashes and removed the temporary historical checkout.

In a separate clean archive of the active revision, ran `dotnet restore IdentityPlatform.slnx --locked-mode --force --no-http-cache` with audit enabled on all dependencies at low severity and warnings as errors. Generated the advisory report with `dotnet list IdentityPlatform.slnx package --no-restore --vulnerable --include-transitive --format json`. Both `scripts/check_supply_chain.py` modes passed. Architecture and security review confirmed the decision boundary. Test review independently reconciled the local receipts, package counts, manifest hashes and date controls. No fixture replacement or new approval was made.

[PR #410](https://github.com/mosesparadise/OpenIdentityAdmin/pull/410) passed [all four selected documentation checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53242954492) on attempt one. Verified the squash `81999a4a`.

## T018 · Scenario 4 · FR-21/22/25, NFR-10–12/14

Architecture, security and test review checked the [operator procedure](../../docs/operations/issuer-capacity.md) against production joins, classifications, limits, revocation and rollback. Corrected two older published descriptions of the 600-attempt ceiling. Clarified that the concurrent limit covers protected routes. The aggregates observe occupancy. Their results cannot reserve capacity.

Extracted the exact two SQL blocks into private scratch files. In an isolated archive of `60ae3cac` with the same executable sources as `81999a4a`, added temporary query assertions to [ManagedCacheHistoryTests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/ManagedApplications/ManagedCacheHistoryTests.cs). Built on SDK 10.0.405 and ran the T002 command for each engine. All three cases per engine passed without skips. Each query returned one row, three 64-bit counts and no identifiers. The temporary assertions ran on the native migrated leases under the test runtime connection. They are local verification only.

| Point in the fixture | All managed | Machine | Authorizations |
| --- | ---: | ---: | ---: |
| Before adding history | 0 | 0 | 0 |
| Before last request cache | 9,999 | 0 | 0 |
| Full machine history plus 19,997 other rows and two noncanonical access types | 129,999 | 110,000 | 0 |
| Authorization limit | 0 | 0 | 2,000 |
| One cached request and one excess authorization | 1 | 0 | 2,001 |

Both shell examples matched their expected statuses and storage ceilings. Verified the 89,911 boundary, a full machine pool, excess other tokens, excess authorizations and equality on both independent limits. Ran `python3 scripts/test_capacity_preflight.py` and `python3 scripts/test_capacity_topology.py`. All 23 controls passed. Rechecked local links and confirmed the tested SQL bytes still matched the documented commands.

[PR #411](https://github.com/mosesparadise/OpenIdentityAdmin/pull/411) passed [four selected documentation checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53244098660) on attempt one. Verified the squash `53d6d72e`.

## T019 · Scenario 4 · FR-21/22/25, NFR-02–05/07/10–12/14

Reconciled both stores against the [reference gates](assessment.md). Ran `python3 -m scripts.capacity.topology worker` and confirmed the shared worker limit of 4,000 millicpu and 17,179,869,184 bytes. Ran the five `scripts/test_capacity_*.py` modules. All 55 controls passed, including invalid placement, unsuitable build, admission boundaries, paired receipt integrity and incomplete observation. Repeated the T018 procedure checks. Ran the T003 preflight inputs with default routing and with `--first-peer-percent 61`. The first returned exit 0 and a ceiling of 90,000. The second returned exit 1 and 89,100.

Rechecked the private T016 population digests against the [published values](traffic.md#contended-one-use-credentials). Repeated the local extraction and comparison commands in T016 for both dataset sizes with `--revision 16531af24ab58f2305a1896b3380eb52e0e791aa`, the final T016 feature commit. Verified the source tree against the squash and no differences under src, tests, scripts or eng through T018. This is a local revision declaration. It does not authenticate the original binaries. Both pairs passed validation and reported diagnostic scope with `reference_measured` false. Recomputed paired read medians from the five repeats in each population dataset. No new service or native database run was made.

Architecture and test reviewers checked the mixed latencies, accounting medians and withdrawal intervals against the private evidence. Security review confirmed the separation of saturation, containment, service failures and online withdrawal from release decisions. The diagnostic does not clear the topology, performance, deployment enforcement or availability gates.

[PR #412](https://github.com/mosesparadise/OpenIdentityAdmin/pull/412) passed [four selected documentation checks](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53244651958) on attempt one. After the initial merge request was held for check status, waited with `gh pr checks --watch --fail-fast` and rechecked successful workflows for both the exact PR and current base. Verified the squash `1b11d186` and the successful [main push](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/53244828607).

## T020 · Scenario 4 · FR-21/22/25, NFR-10–12/14

For the [delivery record](handoff.md#verified-delivery), fetched closed PRs and both pull request and push workflow metadata with `gh api`. Reconciled T001–T019 against `git rev-list --reverse --first-parent eff428ce..origin/main`. For each row checked the PR title, base, exact head, latest successful PR run completed by merge time, squash ID, subject, only parent and equality of both Git trees. Compared the main push results separately. Ten succeeded, seven failed and two were cancelled. Reviewed failed job metadata and selected error categories without publishing raw reports. No failed or cancelled push counts as successful evidence.

Architecture and test review confirmed the local commit and evidence index, the remaining capacity constraints and the handoff order. Security review checked scope, expiry and protected evidence. Rechecked links and section references, the full staged table, attempt numbers, task and scope selection and the absence of further executable changes since T016. Ran `PYTHONPATH=scripts python3 -m unittest scripts.test_convergence_workflow` for four successful workflow evidence controls. The instruction, assurance integrity and eight CI selection controls passed. T020 has separate GitHub verification and a squash receipt after publication.
