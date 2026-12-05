# M05-A account editor tasks

| Task | Deliverable | Acceptance |
| --- | --- | --- |
| T001 | Identity profile creation and replacement | FR-05/06/12/17. Validate native normalization and duplicate handling, eligible targets, confirmation, concurrency and atomic audit on PostgreSQL and SQL Server. |
| T002 | Private detail read, versioned API and BFF | FR-06/11/16. Verify current authority and MFA for writes, same-origin cookie and proof handling, status codes, ETags, expiry and filtered contracts. |
| T003 | Users workspace forms and generated client | FR-05/11, NFR-12. Exercise create, edit and stale-profile recovery through the React route. Verify keyboard access, focus and clearing of private state. |
| T004 | Integrated provider and browser acceptance | FR-17, NFR-11/12. Review provider results, real browser journeys, generated artifacts, coverage floors and hosted checks for the delivered revision. |

[Scenario specification](spec.md) · [Verification](verification.md)

T001–T004 completed on 5 December 2026. Both databases and both retained browser engines passed on the tree merged to main at `76d844a7`. The full attempt passed 149 jobs, including aggregate coverage. [Hosted acceptance](verification.md#hosted-acceptance-on-main)
