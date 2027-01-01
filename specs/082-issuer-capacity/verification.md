# Verification history · Issuer capacity

[Tasks](tasks.md) · [Bounds](bounds.md)

## T001 · Scenario 1 · FR-01/02/03/09/12/17, NFR-02–05/10

On Linux at `eff428ce`, `python3 scripts/capacity/preflight.py --managed-tokens 10000 --managed-authorizations 0` returned the expected blocked exit 1. It reported a 37,200 admission ceiling and 10,000 retained slots. `python3 scripts/test_capacity_preflight.py` passed five tests and `python3 scripts/test_capacity_topology.py` passed seven. The source review traced the revoked device seed, shared counts, managed issuance and retained catalogue markers. This documents the baseline and proposed bounds only. No new provider run, throughput result or release assertion.

Architecture review identified a 20 ms serialized-work budget at the target rate. Separate lock wait from hold time in T012–T013. Test and security review distinguished commit from server publication. T007 and T009 now require positive evidence of each for credit, preserve committed records on lost replies and include FR-02/12. The instruction check, assurance integrity check, eight scope cases and local link and task checks passed.
