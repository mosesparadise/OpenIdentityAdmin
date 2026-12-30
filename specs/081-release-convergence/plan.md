# Release verification plan

[Scenarios](spec.md) · [Work](tasks.md) · [Results](verification.md)

Use the approved PRD and existing CI inventories as inputs. Keep an inspectable requirement matrix alongside the feature. Reuse the native administrator and persistence inventories, browser selection, contract baselines, coverage policy, mutation definitions and assurance procedures. Add narrow consistency checks in Python and permanent regressions beside the code being tested. Keep the same selected CI gates. Use Bash on Linux and the repository's pinned tools.

## Checklist and analysis

- [x] The four scenarios map to ordered deliverables with positive and negative checks. No approved requirement is removed to close a gap.
- [x] Separate planned, observed, missing and externally reviewed evidence. Bind results to candidate identity and retain original failures.
- [x] Exercise PostgreSQL and SQL Server through actual provider verification. Require relevant browser, HTTP, operational and independent evidence separately.
- [x] Use synthetic fixtures and aggregate results only. Preserve controls for access, personal data, signing and release authority.
- [x] Review, test, commit, wait for selected checks and verify the squash tree on main before beginning another item.

The principal risk is false confidence from counting links, job names or selected passing cases. Reconcile exact evidence where available and record residual gaps for decision owners. Escalate material changes to the approved scope separately.
