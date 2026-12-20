# Configuration health dashboard

Approved v0.2 FR-13, FR-12 and [authority](../../docs/approval.md). M08-B builds on [durable findings](../070-finding-lifecycle/spec.md).

## User scenarios and testing

1. US1 (P1) An auditor searches applications by health, finding or opaque ID. One consistent page distinguishes no evaluation, clean at last check, open findings, resolved history and retirement. An interrupted check leaves the last success visible.
2. US2 (P1) An administrator with current read and evaluation permissions and recent MFA checks a single live application. A conflicting lease or stale observation cannot overwrite a newer result. Success and one sanitized event commit together.
3. US3 (P1) In the authenticated console an auditor examines a finding and opens permitted application and audit records. An evaluator confirms and refreshes a check. Losing authority clears results. Loading, no matches, stale work, denial and service failure remain distinct.

## Requirements and success criteria

Only fixed v1 rule reasons, lifecycle times, counts and management IDs may appear. No source values, supplied rules or redirects. A page must be bounded even for a large estate. Never label an unevaluated application clean. Verify pagination and atomic transitions on both providers, HTTP denial and browser behavior including themes. NFR-02/05/08/09/12 apply. NFR-03/04 measurement and manual release review stay in M09.

## Assumptions

A rerun checks the complete fixed rule set so absence has meaning. Retired history is read-only. Status reflects the recorded observation time. The schedule remains optional. No deployment, migration or key operations.
