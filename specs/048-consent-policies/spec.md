# Managed application consent and fresh authentication

[M06-A](../../docs/roadmap.md) · [Requirements](../../docs/approved-v0.2/00-prd.md) · [Authorization state machine](../../docs/approved-v0.2/03-protocol-security.md)

| Scenario | Acceptance |
| --- | --- |
| C01 · FR-07/08/09, NFR-01/08 | A managed client asking for silent authentication receives a native login_required response with its state at its validated callback. No UI, cookies, grant or cached request. Never redirect to a substituted URI. |
| C02 · FR-07/08/09, NFR-01 | A managed client can require fresh login, explicit approval or both. One bound password and app proof suffices. A changed prompt, age, scope or callback cannot resume the flow. |
| C03 · FR-04/07/09, NFR-01/08 | A maximum age of zero requires fresh proof. A positive limit still applies when approval completes. Only a client requesting maximum age receives numeric auth_time in its ID token, from the original password verification. |
| C04 · FR-08/12/17/19/24, NFR-02/08 | Preserve one-time approval and cancellation. Exercise protocol and browser paths on PostgreSQL and SQL Server with synthetic identities. Keep protocol values out of evidence. |
| C05 · FR-04/08/10/12, NFR-01/05/08 | A person may explicitly remember access for this client across devices. Require the exact assigned and requested scopes, audience, catalogue, current subject and application revision. Show approval again for changed authority or an explicit consent prompt. |
| C06 · FR-08/17/19/24, NFR-02 | Existing approvals remain one-time. Revoking the permanent grant blocks subsequent reuse and UserInfo for its token families. Continue after MFA with same-origin navigation. Never offer remembering on device verification. |
| C07 · FR-07/08, NFR-02/08 | Verify both providers under the existing job, startup and test deadlines. Require pinned image identity and real Aspire readiness. An unavailable token endpoint produces one exchange, a fixed private diagnostic and no local session. |
| C08 · FR-04/08/17, NFR-02 | Scheduled cleanup must preserve the consumed MFA proof needed for consent, code exchange, approved device polling and UserInfo. Reclaim it at the end of its bounded use without extending authority. |

Ordinary account and administrator sessions have separate authority. These clients always require fresh authentication. Remembering consent can only skip the approval step.

[Plan](plan.md) · [Tasks](tasks.md) · [Verification](verification.md)
