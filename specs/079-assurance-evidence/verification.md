# M09-D verification

[Ordered tasks](tasks.md) · [Reproduction](quickstart.md) · [Approved scope](spec.md)

Candidate source references and internal checks remain distinct from independent assessment and certification. The unmodified approved catalogue and the reviewed decision register remain authoritative.

- T001 · FR-25, NFR-01/08/13. Reviewed routing, privacy and catalogue consistency. Parsed the same bytes checked against the pinned digest. Ran the four Python commands in the quickstart (27 register and nine worklist tests), seven Config OP controls and eight CI scope tests. All passed. The 345 controls include 12 populated pilot rows. All decisions and results remain open. No runtime, provider or browser behavior changed.

- T002 · FR-21/25, NFR-01/08/13. Reviewed source attribution, ordering and xUnit declaration limits. Required explicit scope evidence for source-free checks and rejected ambiguous or disabled references, including multiline literals. Both quickstart check suites and both reports ran locally along with Config OP and CI scope controls (63 tests passed). Synthetic fixtures exercise a chapter pair. No real chapter was counted in advance.

### V1–V17 evidence baseline

For each chapter review, compare every named file with its tracked contents in [the full verification run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52367309991/attempts/2) at `0cfde605`. The first attempt returned 503 in the PostgreSQL/WebKit account membership journey. All 155 jobs passed in a fresh second attempt on the same commit, including both databases, browser checks, coverage and final acceptance. The cause of the first failure remains undetermined. The workflow result supplies context only. It does not establish that an individual assertion verifies an ASVS requirement. Retain candidate-specific test records and independent review before making that determination.

Reproduce chapter checks with the [quickstart](quickstart.md), `python3 scripts/test_config_op.py`, `python3 scripts/test_ci_scope.py` and `git diff 0cfde605 -- <referenced paths>`.

- T003 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T003.md) · 43 controls. 15 candidate methods. 27 files unchanged from the full run. Distinguished JSON serialization from HTML substitution. Kept separate approvals, resource disposal and human timing as manual checks. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T004 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T004.md) · 31 controls. 5 candidate methods. 16 files unchanged from the full run. The issuer sets a per-response script nonce. Verify effective CSP reporting and opener isolation at deployment. Kept embedding checks manual where tests only inspect viewer routes. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T005 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T005.md) · 29 controls. 2 candidate methods. 10 files unchanged from the full run. Updated request framing to the mutation input regression and verified audit spool path checks in source. Response lengths and intermediary behavior need independent confirmation. File intake, GraphQL and WebSocket scope awaits deployment review. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T006 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T006.md) · 47 controls. 9 candidate methods. 29 files unchanged from the full run. Verified section anchors against the pinned NIST publication source. Distinguished assertion issuance from authentication time and reset from routine password change. Verify the latter, blocklists, hardware enforcement and recovery assurance independently. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T007 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T007.md) · 19 controls. 11 candidate methods. 24 files unchanged from the full run. Matched administrator 30-minute idle and eight-hour absolute limits to policy and NIST guidance. Grant lists leave session self-service unverified. Distinguished local revocation from remote sign-out and maximum-age enforcement. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T008 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T008.md) · 13 controls. 5 candidate methods. 12 files unchanged from the full run. Separated persisted session checks from token admission. Reviewed grants.revoke replay, protected targets, consent-dependent fields and approval actor checks. Device posture and adaptive risk assessment remain unverified. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T009 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T009.md) · 7 controls. 3 candidate methods. 7 files unchanged from the full run. The API and issuer bind the same administrator resource. The BFF fixes RS256 for identity tokens. Distinguished tested iat and exp from open nbf, skew and dynamic audience checks. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T010 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T010.md) · 36 controls. 16 candidate methods. 40 files unchanged from the full run. Checked managed public refresh eligibility, assertion reuse at code exchange and discovery issuer mismatch. Linked OAuth and OIDC review references. External RFC pages were unavailable locally. Sender constraints, PAR across clients and strong client authentication remain review items. No conformance claim. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T011 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T011.md) · 36 controls. 5 candidate methods. 20 files unchanged from the full run. Reviewed issuer and BFF key custody and separated loopback trust from production certificate status. Connection policy checks alone cannot prove TLS on either database. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T012 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T012.md) · 34 controls. 8 candidate methods. 27 files unchanged from the full run. Distinguished scheduled rotation from retained key access, file modes from ownership and session deletion from read-only audit retention planning. Checked viewer rejection and browser-secret evidence boundaries. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T013 · FR-21/25, NFR-01/08/13. [Review procedures](../../docs/assurance/reviews/T013.md) · 50 controls. 12 candidate methods. 36 files unchanged from the full run. Verified shared header synchronization, timestamp conversion and serialization references. A cleanup failure metric leaves security error logging open. All twelve WebRTC controls retain explicit scope checks. The quickstart checks and local Config OP and CI scope controls passed (63 tests).

- T014 · FR-21/25, NFR-01/08/13. [Reconciliation](reconciliation.md) found 112 controls with candidate regressions, 154 manual and 79 external checks. Bound the referenced classes and reviewed provider cases and rejected repeated executions without conflating theory labels. All 79 local controls passed. The optional reader reconciled 219 observed rows for 75 methods from 58 authenticated TRX reports. Source and test trees matched the successful second attempt of PR #335. A-009 deferrals remain open.

PR #347 initially failed in the SQL Server local demo browser check with `ERR_NETWORK_CHANGED` during restored administrator session invalidation. A full second attempt on the same head passed all 155 jobs. The first failure remains unexplained.

- T015 · FR-21/25, NFR-01/13. [Private review](private-review.md) distinguishes the assessed baseline from the candidate and checks ownership, scope, risk and independent retest declarations. Reviewed private file handling, conflict checks and residual counts. Ran all 98 local controls including 19 synthetic findings tests. The example correctly flagged unresolved serious risk. No independent review or approval is inferred.

PR #348 hit the 300-second solution build timeout during the static analysis step. The cold local build timed out too. The local incremental self-test and the second full workflow attempt on the same commit passed, including all 155 jobs. No timeout or acceptance rule changed.

- T016 · FR-17/25, NFR-08/13. Compared the [terminal and condition checks](../../docs/operations/config-op.md) with the pinned Java event writer, lifecycle, API and discovery conditions. Reviewed transient finalization, log attribution, unsupported PKCE metadata and informational entries. Ran 107 local controls including 16 synthetic Config OP tests. No local suite container or listener on 8443 was present. No official result claimed.

PR #349 first returned HTTP 503 instead of 200 during the SQL Server managed application lifecycle transition. This was outside the optional suite path. The second full workflow attempt passed all 155 jobs on the unchanged commit. The cause of the initial response remains open.

- T017 · FR-17/25, NFR-08/13. Reviewed [provider binding](../../docs/operations/config-op.md), issuer assembly identity, receipt digests, private outputs and process cleanup. All 117 Python controls passed including 11 receipt tests. The .NET 10.0.405 administrator test build and code-quality checks passed. Four local filtered discovery runs during development each passed PostgreSQL. The SQL Server container exited before readiness with access denied creating `/.system` in this workspace. Disk space also ran out during diagnostics. Docker returned to the original running set. Require the full CI matrix including the managed interoperability cases. No official suite run or browser change.

PR #350 passed 155 jobs on its first attempt, including the PostgreSQL and SQL Server managed application Disclosure jobs. Those jobs exercise the native discovery scenario without enabling the private suite.

- T018 · FR-17/25, NFR-08/13. [Versioned comparison](candidate.md) checks the externally anchored profile, paired deployment records, native versions, captured API bytes and both Config OP runs. Reviewed equal timestamps, profile substitutions and evidence custody. The .NET 10.0.405 administrator test build, code-quality checks and all 128 local controls passed including 11 synthetic candidate tests. Private originals, actual suite results and release equivalence still require independent review.

PR #351 initially timed out during the solution build in static analysis. A complete second attempt on the same commit passed all 155 jobs. The merged files matched the checked revision.

- T019 · FR-17/25, NFR-08/13. The [restricted inventory](submission.md) matches private Config OP records and export references to both providers. It reports security evidence, findings, test client cleanup and external decisions separately. Reviewed identifier suppression, file limits and the need for independent export attribution. All 138 local controls passed including 10 submission cases. No original submission package, external action or Basic OP exception was created.
