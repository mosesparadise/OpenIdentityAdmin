# Candidate workflow evidence

FR-17/21/22/25 and NFR-11/12. Use the [workflow checker](../../scripts/convergence/workflow.py) with an authenticated, private projection of one direct main run. This is a consistency check. A trusted custodian must verify source, capture completeness, latest status, artifacts, effective configuration and custody separately.

## Select a candidate

Pin the repository, exact main commit, its Git tree, workflow path, full run ID and current attempt from independent sources. Fetch the Git objects through a trusted checkout. A pull request can test a merge ref different from its head. Record PR head, tested tree and squash separately. Require a full push, scheduled or manually dispatched main run on the actual candidate. Documentation selection cannot supply that evidence.

Use the [155 reviewed job names](../../scripts/convergence/workflow_jobs.json), including provider and browser labels with their exact spaces. The [independent test](../../scripts/test_convergence_workflow.py) pins the reviewed Git blob. Reconcile matrix changes before updating both. A new job or a renamed job requires renewed review.

## Private JSON projection

Read the final GitHub Actions run, each attempt from one through the latest, and **every page** of that attempt's jobs. Preserve complete original responses privately. Restrict the projection to these fields. Do not project logs, users, network addresses or signed links.

| Level | Fields | Source |
| --- | --- | --- |
| Root | schema, repository, path, event, head_branch, head_sha, tree, id, run_attempt, status, conclusion, attempts | Schema 1, repository full name, workflow run and Git commit tree SHA. The attempts array is chronological. |
| Attempt | id, run_attempt, head_sha, status, conclusion, total_count, jobs | Attempt metadata, the original job count from the attempt endpoint and concatenated job pages. |
| Job | id, name, run_id, run_attempt, head_sha, status, conclusion | Exact attempt job record. Keep numeric IDs as integers. |

Use an owner-only file in an owner-only directory outside the checkout. Record its SHA-256 independently. Recheck the latest attempt immediately before evaluation. Run from a trusted checkout containing the candidate object.

```sh
python3 -m scripts.convergence.workflow "$RECORD" "$COMMIT" "$TREE" "$RUN_ID" "$LATEST_ATTEMPT" "$RECORD_SHA256"
```

Exit 1 rejects invalid, unrecognized or unavailable evidence. Exit 2 records blockers, including partial attempt inventories, non-success results and reruns. A failed matrix can also omit expansion entirely. Keep its original record even when the projection is invalid. A later partial rerun cannot supply absent results for earlier attempts. Exit 0 covers this check only. There is no release grant.

## Observed comparison

[Main run 52985155710](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52985155710) on `ffb1000a512961e6b2a961888df2482b71da5c1a` matched tree `bbaf85417f2b5597c6a1a97a55d7cc16fa6d2778` with all 155 jobs successful on attempt one. Its names matched the [T012 PR run](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52985827241). This historical observation predates the checker. The two attempts for #375 and three for #376 remain [intermittent evidence](intermittent.md). Preserve the failed heads of #374, #382 and #384 in their own histories.
