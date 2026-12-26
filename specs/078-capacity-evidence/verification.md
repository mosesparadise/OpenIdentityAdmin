# M09-C verification

[Tasks](tasks.md) · [Plan](plan.md) · [Measurement procedure](quickstart.md)

Use separate provider results and record incomplete checks explicitly. No production traffic or external availability declaration is authorized.

- T001 · NFR-02/03/04/05/07/11. Architecture, performance and test reviews identified credential renewal, fixed-window and retained-state constraints and the need for controls across nodes. Rechecked the issuer and storage guards in source. Verified offer and strict-error arithmetic independently, checked all relative links and ran test_ci_scope.py (8), check-ai-instructions.py, check_assurance.py and test_assurance.py (27). The local cgroup provides four CPUs and 16 GiB shared. No capacity result is inferred from this definition.

- T002 · NFR-03/04/11. Architecture and test review led to the partial-window allowance, separate admission and storage bounds, strict integer thresholds and explicit drift checks. Ran five controls and exercised the documented CLI on empty, nearly full, excess-authorization and negative inputs. The current no-reclamation model blocks reference demand even from empty. No runtime measurement or change to the guards.

The first T002 workflow stopped on Chromium focus after a reset error on SQL Server. The isolated SelfServiceResetBrowserTests case passed locally. All 155 jobs passed on the same commit in [attempt two](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51924715174/attempts/2). The original focus race remains unconfirmed.

- T003 · NFR-02/03/04/11. Architecture and test review informed distinct numeric placement, strict inputs, provider build checks and independent candidate verification. Fixed an initially missing test runner import. All 12 controls passed. Verified example declarations against the published release from 8971f0d9 and its independently supplied digest. Observed diagnostic for shared SQL Server and declared-match for dedicated PostgreSQL examples. The worker probe reported 4,000 millicpu and 17,179,869,184 bytes, diagnostic only. No deployment measured.

- T004 · FR-17, NFR-02/03/08. Architecture and test review led to a shared Bootstrap lease, explicit disabled state, exact names through the Identity normalizer and fresh-scope checks. Initial analysis flagged culture-dependent uppercase conversion. The first SQL Server probe rejected the PostgreSQL function alias. A native probe isolated the column alias issue and the corrected subquery passed. SDK 10.0.405 administrator build, complete 3,305-case discovery, 73 selection checks and both the 257 and 100,000-user profiles passed on PostgreSQL 18 and SQL Server 2022. These tests measure population correctness only.

T004’s first hosted analysis identified unnamed fixture values (CQ006). Named the scale choice and two failure messages. The local quality controls and repository scan then passed without changing allowances. The project rebuilt with zero warnings and the complete native inventory and both small provider exercises passed again.

The updated T004 workflow passed both Bootstrap groups. The PostgreSQL factor replacement form in SecurityHttpTests returned 503. That case passed locally and all 155 jobs passed on the unchanged [second attempt](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51957621163/attempts/2). The original failure remains unexplained.

- T005 · FR-01/17, NFR-02/03/08. Architecture and test reviews informed the disabled device profile, native uniqueness rollback and exact per-ID policy checks. Verified all pages, first and last details and the collision control on PostgreSQL 18 and SQL Server 2022. SDK 10.0.405 build, complete 3,305-case native inventory, 73 selection checks and quality controls passed. The small and full runs passed on both engines with 27 and 5,000 registrations alongside 257 and 100,000 disabled users respectively. No live issuance measured.
