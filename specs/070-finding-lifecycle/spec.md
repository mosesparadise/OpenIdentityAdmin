# M08-B · Durable configuration findings

[Approval](../../docs/approval.md) · [FR-13, NFR-02/08](../../docs/approved-v0.2/00-prd.md) · [Worker controls](../../docs/approved-v0.2/05-verification-operations.md)

An operator wants a reliable account of each managed application's configuration issues across restarts. Repeated observations must keep one record per application and fixed rule. A correction closes an issue only after all five checks succeed for that exact application with that rule clear. Recurrence reopens the record. Failed reads, unrelated applications and skipped pages never count as corrections.

## Clarifications

- Keep first occurrence, most recent opening and detection, resolution time, occurrence count, fixed reason and rule version. Both lifetime reasons share one rule. Keep the application ID as the record reference. Never copy the registration, credentials, callback addresses or exception details.
- Evaluate one registration per leased job on either Platform provider. Bound discovery, enforce expiry and ownership across processes, tolerate crashes and throttle persistent faults. Remove obsolete job state after permanent retirement without deleting findings or claiming a fix.
- The operator's existing point-in-time command stays read-only. Use explicit Worker configuration for persisted evaluation. No protocol changes or deployment. Dashboard, authorized record navigation and interactive reruns follow separately.
