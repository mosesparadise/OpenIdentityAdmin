# Combined evidence review

[Candidate workflow](workflow.md) · [Coverage observations](observations.md) · [Mutation outcomes](mutations.md#reconcile-outcomes) · [Product review](human.md) · [Operations](operations-review.md) · [Decisions](decisions.md)

FR-17–19/21–25 and NFR-01–14. Run the [offline checker](../../scripts/check_convergence.py) from the clean Linux checkout of the candidate. The custodian independently verifies GitHub responses, artifact origin, content, deployment configuration, reviewer authority and the restricted evidence behind each decision. This program checks consistency and enumerates blockers. It cannot authenticate a person, establish the truth of a record or approve a release.

## Inputs

Use one private directory outside the checkout with owner-only access. Keep the review JSON file at mode 0600 and directories at 0700. Use a single regular file without links, UTF-8 JSON under 1 MiB with unique keys and no fractional values. Keep original artifacts and personal data separately. Bind the review bytes with an independent SHA-256 and provide the exact source revision, tree, configuration digest, workflow run ID and latest attempt separately.

| Field | Source |
| --- | --- |
| schema, revision, tree, configuration, run, attempt | Integer 1, two lowercase 40-digit Git hashes, SHA-256 of the reviewed effective configuration, numeric Actions run ID and positive latest attempt. Use a protected configuration record without secret values. |
| workflow | The [full projection](workflow.md#private-json-projection) or null if missing. Keep each historical attempt. |
| coverage | From the original-method bounds report, project commit, tree, runId and runAttempt from build as strings and modules as a list. Retain only module, linesCovered, linesTotal, branchesCoveredLowerBound, branchesTotal and the Boolean zeroBranchPopulation per row. Use null if unavailable. |
| mutationDigests | Map the 25 [folder names](mutations.md#reconcile-outcomes) to records with numeric run, attempt, job and artifact IDs plus archive and report SHA-256 strings. Use the original archive and the exact extracted report bytes. Keep each folder below the sibling directory named `mutations`. Use null if absent. |
| decisions | Map the applicable inventory keys to restricted decision references. An empty object leaves all outstanding. Unrecognized keys are invalid. |

The configuration and review digests are SHA-256 values in lowercase hexadecimal. A decision record has exactly `outcome`, `reviewer` and `evidence`. For verified or failed observations, supply separate SHA-256 references to the protected reviewer assignment and evidence record. Use `verified`, `failed` or `pending`. Only pending permits null references. An omitted key remains open. Retain issue history, assessor independence, scope, expiry and signatures under separate custody. Treat a changed build, configuration, assignment or scope as requiring renewed reconciliation.

## Run and interpret

```sh
python3 scripts/check_convergence.py --inventory
python3 scripts/check_convergence.py "$RECORD" "$COMMIT" "$TREE" "$CONFIG_SHA256" "$RUN_ID" "$LATEST_ATTEMPT" "$RECORD_SHA256"
```

The 129 entries comprise 74 requirement checks for 38 R1 requirements (two shared and 36 per provider), 30 paired journey, browser and operations checks and 25 shared decisions. Preserve FR-20 as later parity. Use the [source matrix](requirements.md) for applicability and require every applicable underlying scenario. For example, the WebKit and Firefox decisions require the deferred and unallocated work to be resolved for release. The certification and representative decisions concern actual independently retained dispositions. No external execution follows from this command.

- **Exit 1** means unusable or inconsistent input. Preserve the failed record privately. Correct the source and obtain a fresh independent digest. Do not edit the observed outcome to fit the expected one.
- **Exit 2** lists missing or unsuccessful decisions, workflow issues or coverage gaps. Absence of an entire technical record is a blocker. A partial or inconsistent mutation package is invalid. Retain a failed verification and its follow-up as separate events.
- **Exit 0** means no discrepancy was detected in the supplied review. `releaseApproved` remains false for every summary. Missing external authority cannot be replaced by a local status.

Reconcile the 17 modules with exact integer floors. Investigate a change in the two reviewed empty branch populations. For mutation evidence verify the digest of each file as read, job success and common application bundle IDs. Independently match the supplied archive digests and IDs to trusted service records. A report digest alone cannot establish its origin.
