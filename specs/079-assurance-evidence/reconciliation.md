# M09-D regression reconciliation

[Review procedure](quickstart.md) · [Control register](../../docs/assurance/README.md) · [Verification](verification.md)

The engineering inventory covers 345 controls, 80 sections and 17 chapters. It references 129 source files. All 345 applicability decisions remain pending and all results remain unassessed. Every row has outstanding work, including rows with a candidate regression.

| Chapter | Candidate regression | Manual source review | External scope evidence | Total |
| --- | ---: | ---: | ---: | ---: |
| V1 | 14 | 5 | 11 | 30 |
| V2 | 7 | 6 | 0 | 13 |
| V3 | 6 | 20 | 5 | 31 |
| V4 | 4 | 4 | 8 | 16 |
| V5 | 0 | 2 | 11 | 13 |
| V6 | 10 | 29 | 8 | 47 |
| V7 | 14 | 5 | 0 | 19 |
| V8 | 7 | 5 | 1 | 13 |
| V9 | 5 | 2 | 0 | 7 |
| V10 | 18 | 13 | 5 | 36 |
| V11 | 2 | 17 | 5 | 24 |
| V12 | 3 | 4 | 5 | 12 |
| V13 | 3 | 12 | 6 | 21 |
| V14 | 6 | 6 | 1 | 13 |
| V15 | 7 | 13 | 1 | 21 |
| V16 | 6 | 11 | 0 | 17 |
| V17 | 0 | 0 | 12 | 12 |
| **Total** | **112** | **154** | **79** | **345** |

## Observed native tests

The [successful second attempt for PR #335](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52367309991/attempts/2) checked `0cfde6051f085f2547d6431f0b24242001eaca09`. The first attempt failed in the PostgreSQL/WebKit account journey. See [execution history](verification.md). The counts below describe the successful attempt only. At T014 the referenced product and test sources were unchanged from that commit.

For this comparison, the GitHub artifact inventory was filtered by head revision and the second attempt's start and completion times. All 68 selected archives matched their recorded lengths and SHA-256 digests. The comparison used the 58 TRX reports containing the referenced methods. All 5,011 result rows in those reports passed. Of these, 219 rows matched 75 distinct candidate methods. Repeated parameter labels were distinguished by execution ID.

| Test project | Methods | Matching result rows | Observed scope |
| --- | ---: | ---: | --- |
| Administrator | 46 | 120 | 60 per database, including 14 browser results per database |
| Host | 22 | 86 | Unit job, with repeated theory labels |
| API contracts | 3 | 3 | Contract core job |
| AppHost | 1 | 2 | One per database |
| Issuer | 2 | 6 | Three per database |
| Persistence | 1 | 2 | One per database |

The reviewed administrator and persistence matrices account for 108 distinct named cases, 54 on PostgreSQL and 54 on SQL Server. The 14 further executions of those cases came from the second browser engine. Chromium and WebKit both ran the issuer keyboard-login journey. The issuer certificate rejection case ran on Chromium only. [A-009](../../docs/amendments/A-009-roadmap-browser-deferral.md) records the WebKit certificate and Firefox deferrals. No deferred case is counted as passed.

## Follow-up for the security owner

Review each candidate assertion against the full control and its outstanding step. Resolve the 154 manual checks and 79 external scope checks with the named delivery owners. Check the password-change and blocklist evidence, mandatory hardware and passkey coverage, session controls, sender constraints, PAR coverage, key custody, transport settings and audit completeness. Record applicability, independent assessment and any required approval in their designated registers. Reconcile again after changes to the candidate, configuration, methods or test inventories.
