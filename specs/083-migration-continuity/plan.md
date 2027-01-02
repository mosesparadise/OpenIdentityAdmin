# Implementation plan

[Scenarios](spec.md) · [Tasks](tasks.md) · [Evidence](verification.md)

## Design and dependencies

- First record native observations from the original permitted preparation before its fixed deadline. Keep commit `38eb41e06d40b6addbe57e3af839f912645e6dea` and the wrapper source. Supply separate dependency pins and lock files for the six historical projects. Require a zero-warning restore and an isolated build. Reject old evidence. Compare metadata, history and synthetic rows on fresh PostgreSQL and SQL Server databases. An EF runtime patch may change the writer version of newly created history. Never edit that field to disguise a difference.
- Next investigate the failures in the [preceding verification history](../082-issuer-capacity/handoff.md#verification-caveats). Reproduce the affected steps where possible. Use controlled failures to distinguish phases without outputting raw data. Keep unresolved causes visible.
- Then compare issuer work with the [native measurements](../082-issuer-capacity/measurements.md). Prefer a measured improvement using the authoritative rows before adding stored counters. Compare query plans, lock time and client observations under matched conditions. Require provider parity and failure controls before accepting a change.
- Deliver one item at a time. Each PR requires review, local checks, successful GitHub verification at the reviewed head, squash and equality of the resulting tree on main before its successor.

## Constitution and acceptance checklist

- [x] Preserve provider implementation separation, locked dependencies, independent test expectations, normal protocol owners and online authorization.
- [x] Keep logs private, use synthetic data and disposable databases, and publish only bounded evidence.
- [x] Map every item to a scenario with a positive result, a failure condition and a verification record. Include reviewer dispositions and failed attempts.
- [x] No release action, retention change, third provider, new network trust, weakened CI gate or automatic retry of a security mutation.
