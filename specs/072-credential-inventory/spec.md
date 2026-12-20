# Issuer key inventory · M08-C

[FR-15](../../docs/approved-v0.2/00-prd.md) and NFR-05/08/09/12 govern this internal, read-only operation. [Approval](../../docs/approval.md) applies.

1. An operator enables a report from one designated issuer instance. Signing, token encryption and Data Protection wrapping certificates retain their configured roles through staging, activation and retirement. Only public identifiers and validity windows leave the issuer.
2. A current keys.read holder can inspect one complete, recent report. Missing, stale, inconsistent or foreign observations fail closed. A role change takes effect on the next read.
3. An administrator can distinguish configured role from validity, find expiry warnings, and refresh a time-stamped view using a keyboard on narrow or wide screens in both themes.

Clarifications from the approved scope and architecture review cover one instance per location, a 30-day inclusive warning period and opt-in publication. No fleet assertion, client credential management, raw key export, rotation, notification delivery or deployment.
