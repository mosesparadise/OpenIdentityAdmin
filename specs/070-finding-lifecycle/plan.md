# Implementation plan

Add two Platform tables with provider ordinal keys and portable concurrency tokens. Keep the matching sessions schema unchanged. Track the fixed rule as a stable number, a bounded reason and UTC seconds. Protect populated history on rollback. Share the five-rule evaluator with the existing diagnostic.

An explicitly enabled Worker walks a bounded keyset of application policies. Race new claims through a primary key and later claims through compare-and-swap. A lease consumes a durable attempt before evaluating. Fence completion with the claim revision, a deadline and a serializable transaction. Commit all transitions and the next due time together. Use an extended delay after three unsuccessful attempts. A later scheduled cycle may recover. Remove retired job state only after lease expiry. Keep output free of record identifiers.

Use deterministic clocks and both real database engines. Verify upgrades, lost ownership, parallel claimants, interrupted work, expiry, rule recurrence, cancellation, correction and retirement. Use the approved repository architecture, test and security reviews. Preserve least privilege, secret handling and test inventory enforcement.
