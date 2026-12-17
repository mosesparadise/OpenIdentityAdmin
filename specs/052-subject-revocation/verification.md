# Subject revocation verification

## Acceptance evidence

| Item | Scenario and observable result |
| --- | --- |
| SR01 · FR-10 | `ConsentPolicyUpgradeTests` upgrades both stores and exercises refusal to drop populated history. `ManagedOfflineTests.Given_OptionalOfflineAccess…` checks denial of an independently active refresh family and a sign-in grant before and after native cleanup. |
| SR02 · FR-10 | `GrantIssuerLifecycleTests` uses genuine browser proof and direct bearer requests. Missing proof, missing confirmation, conflicting key use and overlapping jobs fail. Exact replay returns the same job. `GrantHttpTests` checks stale review and read-permission removal on replay. |
| SR03 · FR-10 | `SubjectRecoveryEvidence` in `GrantHttpTests` inspects an eight-of-nine commit, removes actual role claims, observes a stopped job, and checks the original set, later grant, other user and exact durable audit events. |
| SR04 · FR-10 | `ApplicationScopeBrowserTests` confirms the user by keyboard, runs a separate Worker host, rediscovers the job and checks completion and zero-grant preapproval controls. `GrantHttpTests` proves an old version cannot resume, a fresh decision can, and replay adds no approval. |
| SR05 · NFR-05/08 | `GrantIssuerLifecycleTests` exercises two real client tokens against two warm HTTPS issuer hosts before admission and again before cleanup. The stopwatch starts in the relational commit callback. Both hosts must deny both tokens inside five seconds. `ProtectedDocumentHttpTests` and `ProtectedViewerBrowserTests` exercise live permission filtering and the Swagger UI and Scalar documents. |

## Review decisions

Architecture and security review led to separate durable membership, governance serialization, immediate denial and explicit recovery. Native authorization IDs define membership independent of wall-clock ties. A failed progress commit cannot advance counters or clear a pending target. Worker authority binds to the effective approval and its audit. A missing actor lock can still leave a durable stop under governance.

API and usability review added read permission to command receipt publication, aligned nullable recovery input and numeric progress contracts, refreshed the post-commit review version, linked confirmation to its user and impact and allowed suspension after a completed job with no grants. Test review led to independent pre-commit positive controls and post-commit checks without a running worker.

## Limits

These checks concern internal development against a shared primary database. They do not establish five-second native cleanup, external token validation, third-party logout, production load or certification. See the [runbook](../../docs/operations/administrator-accounts.md#revoke-all-managed-grants-for-one-user) for the rollout order, cap, evidence and recovery.

## Local evidence and merge gate

Using .NET SDK 10.0.405 and the isolated provider fixtures, the two migration cases, two warm-issuer cases and two Chromium workspace journeys passed on PostgreSQL and SQL Server. The full solution build, static analysis with three seeded failures, code quality controls and the contract supply-chain check passed. Four generation tests, 48 contract checks and 190 UI tests passed, including deterministic regeneration and TypeScript checks.

The scoped local runs complement the hosted matrix. Use the final pull request head for provider, browser, mutation, coverage and packaging acceptance. Retain hosted logs under the repository evidence policy. No production rollout is part of this change.
