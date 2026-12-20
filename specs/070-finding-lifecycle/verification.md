# M08-B · Verification and review record

[Tasks](tasks.md) · [Operator procedure](../../docs/operations/configuration-health.md#schedule-durable-evaluations) · [Approved verification controls](../../docs/approved-v0.2/05-verification-operations.md)

## Traceability

FR-13 adds durable lifecycle behavior to the [five rule controls](../069-configuration-health/verification.md). [Host tests](../../tests/backend/IdentityPlatform.Host.Tests/Features/Configuration/FindingLifecycleTests.cs) exercise activation and state transitions. [Provider tests](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/FindingLifecycleTests.cs) use fresh contexts on PostgreSQL 18 and SQL Server 2022. The tests use synthetic application data and a controlled clock.

| Task | Test ID prefix | Required evidence |
| --- | --- | --- |
| FL01 | Given_ManagedDrift, Given_CompetingReplicas | NFR-02. Upgrade the immediate predecessor, permit empty rollback, block job-only and issue-only rollback. Confirm provider histories and earlier rows. |
| FL02 | Given_LifetimeReasonDrift, Given_ManagedDrift | A changed lifetime reason keeps the same episode. Reopen under the same key after a verified correction, preserve first detection and increment the count once. |
| FL03 | Given_ManagedDrift, Given_CompetingReplicas | A malformed setting cannot close any issue. Confirm single-rule and full resolution. Discard writes on lease expiry and cancellation between save and commit. |
| FL04 | Given_WorkerStartup, Given_UnknownConfiguration, Given_CompetingReplicas | NFR-08. Only explicit activation registers the processor. Reject unknown settings. Force a second context to win before the stale insert or update saves, reject stale completion and replay. |
| FL05 | Given_AbandonedClaims, Given_CompetingReplicas, Given_ManagedDrift | Enforce the attempt limit and cooldown, recover after abandonment, skip a malformed peer, cross the page boundary and preserve findings during retirement cleanup. |

## Reproduce

Use a restored checkout, the pinned SDK and Docker. The provider tests start disposable databases. Run them sequentially on resource-constrained hosts.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --filter 'FullyQualifiedName~FindingLifecycleTests|FullyQualifiedName~ConfigurationHealthTests'
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none --filter 'FullyQualifiedName~FindingLifecycleTests|FullyQualifiedName~ConfigurationHealthTests'
```

## Local results · 19 December 2026

- .NET SDK 10.0.405 and EF tooling 10.0.16. Both Platform contexts reported no pending model changes. The solution built with no warnings or errors. Locked restore, static analysis with seeded violations and all five architecture tests passed.
- The focused Host run passed 415 cases including the nine new cases. Both lifecycle scenarios passed on both databases, including forced claim races and post-save cancellation. The existing diagnostic, consent policy upgrade, browser audit migration and frozen baseline compatibility suites passed ten cases. No cases skipped.
- Inventory comparison found 2,654 Host cases and 57 persistence cases per provider. All 257 selection and verification tooling tests passed across 17 suites.

### Audit downgrade regression

The initial CI run on both engines exposed a test assumption that the audit delivery migration was still the newest. EF commits the empty findings downgrade before attempting the guarded audit step. The updated [delivery drill](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/AuditDeliveryTests.cs) verifies the exact predecessor, requires the populated ledger downgrade to fail with every receipt and history row intact, then reapplies the findings migration and compares the complete snapshot. SQL Server allocates new object IDs for the two recreated tables. Only those two identifiers are normalized in the final index comparison. All four local delivery cases passed across both providers.

## Review dispositions

- Architecture review confirmed separate claim and completion transactions, portable concurrency and downgrade guards. The operator procedure separates Worker activation from the Migrator page option.
- Security review identified malformed stored identifiers and SQL Server padding aliases. Claims validate the canonical ID before writing and compare the returned policy and job identities. Reconciliation checks each returned issue ID ordinally. The provider drill includes an untrusted policy key and a padded issue key.
- Test review requested deterministic contention, last-issue resolution, an active lease during retirement, post-save cancellation and a downgrade with only job history. The regression scenarios cover each case.

The tests exercise the actual polling method and Worker registration without provisioning a deployment. No production throughput, precise scheduling guarantee or external assurance is claimed. Dashboard authorization, manual reruns and links to authorized record and audit views remain open.

## Hosted evidence · 20 December 2026

The [initial provider run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50553427927) identified the audit downgrade assumption above. [PostgreSQL](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50555397366/job/155993745420) and [SQL Server](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50555397366/job/155993745388) both passed with the updated rollback test.

The [PostgreSQL Chromium sample](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50555397366/job/155993745419) completed its first application journey. The fresh disposable restart failed at the initial home request before an HTTP status or session assertion was available. The browser reason was unclassified. A [previous occurrence](../026-managed-client-profiles/verification.md) has the same signature. This does not establish the cause. The Cloud host could not retrieve the SDK image layer from the registry, so local reproduction was unavailable. Retain the original failure separately from any subsequent full verification result. No browser expectation, deadline, TLS policy or coverage requirement was changed.

The [subsequent full run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50557176208) passed both Chromium sample jobs. The [SQL Server WebKit Accounts job](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50557176208/job/155999307768) timed out in the authorized role creation call. The sanitized stack did not identify a particular inner step. The original SQL Server case passed locally. The cause of the hosted timeout remains unconfirmed.

The [role journey](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/RoleDirectoryBrowserJourney.cs) now observes the directory response after cancellation and requires focus restoration before reopening. It scopes submission to the role form and waits for the automatic refresh to finish before searching. The sanitized evidence includes the helper's source line. Review confirmed that validation, denial, real POST outcomes and persisted role lookup remain in place. No product behavior or deadline changed.

The revised journey passed locally on PostgreSQL and SQL Server with Playwright 1.63 headless WebKit. An overlapping local SQL Server fixture exhausted the workspace disk during startup. Its container was disposed and the SQL Server run completed in isolation. Local execution used the existing WPE bundle, synthetic trust roots and the headless graphical-library preflight exception described in the [earlier browser evidence](../068-audit-workloads/verification.md). TLS validation remained enabled.

The [sample restart failed a second time](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50561826364/job/156014117288) before a home response. The test now checks the canonical HTTPS health endpoint with a new empty browser context before restoring cookies, verifies the previous sample session is present in memory and then requests home once. It retains the original waiting-page and signed-out checks. No navigation is retried. The readiness and replay phases now fail separately. Four local Chromium navigation controls passed with the pinned headless shell. These controls check immediate rejection of an unavailable endpoint, incorrect body, preexisting session and missing restored session. They do not reproduce the full container restart.
