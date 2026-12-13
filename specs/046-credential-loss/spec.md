# Credential loss policy

Complete the policy portion of [M05-C](../../docs/roadmap.md) under [FR-05, FR-06, FR-07, FR-11 and FR-12](../../docs/approved-v0.2/00-prd.md). Apply the [existing recovery boundary](../008-administrator-foundation/governance-design.md#recovery-and-mandatory-security-enforcement) to ordinary and privileged accounts. This change gives support no new authority. It introduces no identity proofing service, emergency credential, second-administrator enrollment or federation link.

| Scenario | Acceptance |
| --- | --- |
| CL-01 · FR-07/11 | A holder who loses a device or password can identify any remaining route for sign-in and for management separately. Reset, replacement and revocation effects are clear for each account type. |
| CL-02 · FR-06/07/12 | An administrator can determine whether a restricted recovery can continue. Loss of the last proof, pending bootstrap password or sole administrator triggers escalation without creating a new privilege. |
| CL-03 · FR-05/11/12, NFR-01/02/05/08 | Support can give a neutral response, protect evidence, distinguish an incident from a recovery request and refer containment under existing permissions. A new account cannot inherit the old identity. |

[Plan](plan.md) · [Tasks](tasks.md) · [Verification](verification.md)
