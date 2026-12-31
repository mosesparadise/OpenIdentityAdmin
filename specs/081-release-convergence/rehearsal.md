# Candidate review rehearsal

[Combined review](combined.md) · [Private workflow projection](workflow.md) · [Fixture](../../scripts/test_convergence_rehearsal.py)

FR-21/22/25 and NFR-01/08/11/12/14. Use a trusted Linux checkout. Run `python3 scripts/test_convergence_rehearsal.py` to execute the three scenarios, or `python3 scripts/test_convergence_requirements.py` to include them in the full 19-case convergence control group. The assurance job uses the latter command.

## Controlled evidence

The fixture copies the required sources into an isolated local Git repository, creates a synthetic commit and uses an adjacent private evidence directory. It does not change the original checkout or contact a remote. The tests supply synthetic provider rows, workflow outcomes, role and evidence references and artifact identities. They use actual source anchors and the reviewed selection of 155 jobs, 17 modules, 25 mutation reports and 129 review entries. No real test, mutation or human outcome is established by the generated records.

| Exercise | Expected CLI behavior |
| --- | --- |
| Remove the WCAG record and put Core below its line floor | Exit 2 names both gaps. |
| Supply a separate corrected record and retain the original | Exit 0 reports no discrepancy. The first input remains byte-identical. |
| Substitute the independently pinned review digest | Exit 1 emits only the fixed failure diagnostic. |
| Put a private canary in the reviewer reference | Exit 1 suppresses the supplied text. |
| Mark the Administrator UI job failed despite an overall success | Exit 2 retains the unsuccessful workflow result. |
| Add an untracked file to the disposable checkout | Exit 1 refuses the changed checkout. |
| Change report bytes without changing the report pin | Exit 1 rejects the altered report. |
| Record a surviving edit and update the pin | Exit 1 still rejects the content. |

Successful and blocked summaries both retain `releaseApproved` as false. Invalid inputs produce no summary. The temporary repository, cases and records are discarded on cleanup. Use only synthetic data in the rehearsal.

## Actual recovery

Keep the failed artifact, exact attempt and any approved restrictions under private custody. Investigate the cause with the assigned owner, obtain new results and a new authenticated digest, then reassess without overwriting the original. Preserve failed or unavailable checks even if recovery succeeds. Reproduce product defects in permanent tests and repeat affected provider, browser and operating profiles. A different checkout or configuration needs separately bound evidence.
