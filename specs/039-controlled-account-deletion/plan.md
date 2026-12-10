# Delivery plan for controlled account deletion

| Task | Implementation boundary | Verification |
| --- | --- | --- |
| T003 | Introduce the platform-only deletion grant. Upgrade an initialized catalogue and keep historical bootstrap receipts readable. Expose a versioned, permission-checked review, conditional deletion, status and resume operation through the API and protected BFF. | Upgrade the prior platform bundle on both providers. Preserve specialist choices and refuse malformed authority. Verify missing/stale versions, loss of authority and duplicate/lost responses. |
| T003 | Serialize acceptance with identity, governance and issuance changes. Commit an immutable subject reservation, blocked sign-in, durable receipt and acceptance audit together. Apply the reservation to directory and ordinary account operations. | Independently observe access and visibility before and after admission. Check a failed audit and protected target under a competing change. |
| T004 | The Worker processes bounded transactions, verifies the current operator and target, removes live identifying data, preserves terminal token evidence and releases the username only when cleanup commits. Separate the permanent subject reservation from the expiring job record. | Exercise two workers, interrupted cleanup, recovery after authority loss, retained audit, subject isolation, identifier reuse and downgrade refusal. |
| T005 | Show the exact account and consequences in Users, support known-ID access and reconcile interrupted responses against the status resource. Generate the browser contract and expose the operations in the existing permission-filtered Scalar and Swagger UI viewers. | Exercise real browser keyboard review, cancel, accept, status and return on both providers. Verify contract reproducibility, accessible focus/status and sanitized telemetry. |

The status-retention default is 30 days after completion, aligned with the proposed operational retention in NFR-10. The deployment can configure this period. Pending and paused jobs retain their receipts until completed. Permanent subject reservations and the security audit have separate lifecycles.

[Approved specification](spec.md) · [Task register](tasks.md)
