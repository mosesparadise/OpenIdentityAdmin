# Managed consent trust

M06-A continues [explicit consent](../048-consent-policies/verification.md) under [FR-02, FR-04, FR-08, FR-11, FR-12, FR-17, FR-21 and NFR-01/02/08](../../docs/approved-v0.2/00-prd.md). Existing registration authority permits configuring a client. The [consent requirements](../../docs/approved-v0.2/03-protocol-security.md#authorization-and-consent-state-machine) define additional policy modes. The [owner's existing decisions](../../docs/approval.md) require explicit consent for managed web sign-in and email disclosure.

## Existing behavior to protect

| Scenario | Required result |
| --- | --- |
| CT01 · FR-04/08 | A keyed registration starts with explicit consent. Changing its native descriptor to implicit or external cannot confer trust. |
| CT02 · FR-08/21 | On either database a managed web registration with an unsupported consent type cannot create a cached login or issue a credential. The original explicit configuration still admits the anonymous request. |
| CT03 · FR-08 | Neither a one-time approval nor cancellation creates a reusable grant link. Remembered consent remains a separate decision. |

## Approved user journeys

[Amendment A-011](../../docs/amendments/A-011-managed-consent-trust.md) was approved for development on 15 December 2026. CT04 covers designation and removal by a privileged administrator. CT05 covers first-party and subject-specific sign-in. CT06 covers denial, revocation and races. Existing applications remain explicit by default.

[Plan](plan.md) · [Tasks](tasks.md) · [Verification](verification.md)
