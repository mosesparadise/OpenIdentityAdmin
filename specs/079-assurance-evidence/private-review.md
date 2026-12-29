# Private review procedure

Use [the approved assessment scope](../../docs/approved-v0.2/09-security-certification.md) and [the reconciliation](reconciliation.md) with an independent assessor. Agree in advance on the candidate, authenticated roles, protocol abuse and recovery scenarios, protected storage, access, retention and reporting. Restrict any testing to authorized environments. Keep original reports, issue identifiers, evidence, corrections, retests and the identity mapping there. Compare the register against every finding in the report.

## Input

On a trusted Linux host use an owner-only directory (0700) outside the checkout and a single regular file (0600, no links, at most 1 MiB). Use UTF-8 JSON with the exact fields below. No duplicate keys or fractional values. This synthetic record describes an **open high risk**.

```json
{
  "schema": 1,
  "revision": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "configuration": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
  "original": {
    "revision": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    "configuration": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
  },
  "reviewed": "2026-10-15",
  "report": "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc",
  "assessor": "reviewer-1",
  "contributors": ["engineer-1"],
  "roles": ["application-administrator", "identity-administrator"],
  "scope": ["authenticated_administration", "protocol_abuse", "authorization", "credentials", "account_recovery"],
  "count": 1,
  "findings": [{
    "id": "issue-1", "controls": ["v5.0.0-6.4.3"],
    "severity": "high", "exploitability": "yes", "disposition": null,
    "owner": "owner-1", "due": "2026-11-15",
    "correction": null, "retest": null
  }]
}
```

- Use the reviewed Git commit (40 lowercase hexadecimal digits) and SHA-256 of the controlled configuration record (64 lowercase hexadecimal digits). Supply the current candidate independently on the command line. Preserve the original assessed pair under `original`. A change blocks automatic reconciliation even after a successful retest. Have the assessor review the delta and issue an updated report before replacing the baseline. Retain the previous version.
- Use SHA-256 for the original report, disposition and separate retest records. Verify each against the protected original. Use stable opaque identifiers of up to 96 lowercase ASCII letters, digits, dots, underscores or hyphens, starting with a letter or digit. Never include credentials, raw observations or personal details.
- Include every contributor and at least two distinct authenticated administrative roles from `platform-administrator`, `application-administrator`, `identity-administrator` and `auditor`. Include all five scope labels shown above. Check actual permissions and role coverage in the report. Assessor and retest reviewer must be independent of the contributors and cannot own the risk under review.
- Enter the report count, unique finding IDs and a nonempty list of relevant ASVS identifiers per finding. Escalate gaps in mapping to the assessor. Never drop a finding to make the check succeed. Use `critical`, `high`, `medium`, `low` or `informational` and `yes`, `unknown` or `no` for exploitability. Only `no` requires a disposition digest. Otherwise leave it null. Assign an owner and a due date to each risk.
- When fixed, set `correction` to an object with `reference` (opaque change identifier) and `applied` (date). Set `retest` only after a separate review. Include `revision` and `configuration` for the corrected candidate, `reviewer`, `tested` (date), `evidence` (distinct digest) and `result` (`passed` or `failed`). Use UTC calendar dates in YYYY-MM-DD order. The assessment must precede or coincide with correction and correction with retest. None can be future dated.

## Reconcile

```sh
python3 -m scripts.assurance.findings "$PRIVATE_REGISTER" "$EXPECTED_COMMIT" "$EXPECTED_CONFIGURATION_SHA256"
```

Exit 1 indicates invalid or unavailable evidence. Exit 2 means a changed assessment baseline, an unresolved exploitable or uncertain high or critical finding, an overdue risk, or an outstanding or failed retest. The summary groups non-retested risks by severity and reports overlapping blocker counts. Exit 0 means no such blockers in the declared inventory. Review all residual risks, including serious findings declared nonexploitable, with the responsible owners.

This offline comparison cannot verify signatures, identities, independence, completeness, test quality or acceptance. Keep those decisions and any reassessment triggers in the protected record. Never infer release approval or update an ASVS result from the exit code.
