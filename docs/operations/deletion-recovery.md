# Reconcile account closure after a restore

[Ordinary account deletion](../../specs/039-controlled-account-deletion/verification.md) · [Review schedules](../../specs/080-release-integrity/retention.md) · [Personal data](../../specs/080-release-integrity/data-flows.md) · FR-05/12/25 · NFR-05/06/08/10/11

Rehearse only with disposable subjects. Use an independently protected register of accepted and completed decisions, keyed by deployment, issuer and exact subject. Record timestamps, phase, job and audit references, recovery point and reconciliation evidence privately. Preserve gaps, interventions and later decisions after the backup. Never infer identity from a recycled username, shared mailbox or case-insensitive comparison.

## Before admitting work

1. Confirm the request, lawful scope, operational authority, holds and dependency owners. Where required preservation conflicts with deletion, stop for an authorized decision **before acceptance**. The Worker can proceed after acceptance. The offline retention checker cannot pause it or enforce a hold. Escalate any later conflict immediately. Preserve required evidence separately under authorized controls.
2. Review the exact ordinary account, current `users.delete` permission, recent MFA, target eligibility and version, final confirmation and browser antiforgery proof. Exclude self and protected identities. Use the [conditional operation](../../specs/039-controlled-account-deletion/spec.md). A lost reply requires an authorized status lookup by original subject before any further action.
3. Track acceptance separately from completion. Confirm closure, sign-in denial and audit evidence. If cleanup pauses after authority changes, keep access blocked and the name reserved. Use authorized conditional resumption on the existing job. Confirm the original subject has no active access or recoverable profile before recording completion. An unrelated same-mailbox account must remain unaffected.
4. Apply the [privacy procedure](privacy-review.md) to downstream copies. Reconcile permitted retention and separately authorized disposal with each processor. Keep outstanding acknowledgments visible. [Application retirement](../../specs/025-application-clone-retirement/retirement-acceptance.md) is a separate workflow. Its client ID remains reserved with grant job and audit history.

## Inject a stale backup

Keep web traffic, issuance, recovery mail, scheduled workers and downstream delivery isolated. Restore both databases, configuration and protected dependencies into a separate recovery environment. Compare the external decision register through isolation with the backup and later transaction history in both directions. Missing intervals or unexpected closures require investigation.

Run the [read-only comparison](../../specs/039-controlled-account-deletion/restore-check.sql) with the [documented binding procedure](../../specs/039-controlled-account-deletion/verification.md#check-each-trusted-deletion-against-the-restored-database) on the matching Platform schema for every accepted subject. Use the latest independently witnessed phase through isolation, including post-backup completions. Set `completed=1` for known completion and `0` for acceptance without that witness. The comparison tolerates later completion. Never choose the checkpoint from the restored job itself.

| Restored observation | Required response |
| --- | --- |
| Missing reservation or enabled former account | Keep isolated. Restore the protected later state and recheck the permanent closure. |
| Disabled account, pending or paused job | A match for acceptance only. Reject regression after witnessed completion. Reconcile authority before resumption. |
| Completed status with profile, session, interaction, usable or unscrubbed grant or token | Stop. Preserve evidence and recover a consistent copy. Include indirect credentials through the native authorization. |
| Scrubbed native grant with a remaining device polling window | Stop even if the grant is revoked. Compare the exact native authorization identifier. A different case belongs to a different identifier. |
| Completed and subsequently pruned status | Still require the permanent reservation and completed-state cleanup. Verify the independent completion and audit records. |

A match only covers the query predicates. Verify enforced foreign keys and native child cleanup, remaining offline-session and consent metadata, grant and job history, disabled recovery, session-store isolation, external token lifetimes, deliveries, replicas, archives and holds separately. Do not repurpose the deletion Worker for other stores. Test stale credentials and independent authorized journeys before any staged reopening. Require signed operational review, security confirmation and independent authorization to resume. Keep isolation on any disagreement.

## What can survive

- A permanent subject reservation prevents reuse. Completed job status expires after the separately configured `AccountDeletion__StatusRetentionDays` (default 30, range 1–3,650). Maintain consistent API and Worker settings. Pending and intervention records remain. This clock is independent of the proposed ended-session period.
- Sanitized audit, terminal native metadata and other allowed history can still identify a person indirectly. Check [journal dependencies](audit-retention.md) and linked evidence separately. Require processor and backup schedules. Document remaining limits when responding to the requester.
- A new account using a released name must have a new subject, independent address verification and no inherited rights. Previously delivered mail can arrive, though an invalidated proof must fail. Verify platform enforcement within five seconds of committed revocation and account for external offline validity through lifetime plus allowed skew.

## Repeat the drill

Use the pinned SDK and disposable database containers from the checkout root.

```sh
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --parallel none \
  --filter-class '*AccountDeletion*' --filter-class '*UserDeletion*' --filter-class '*AuditRetentionConfigurationTests'
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none \
  --filter-class '*DeviceKeyUpgradeTests'
```

The [restore fixture](../../tests/persistence/IdentityPlatform.Persistence.Tests/Features/ProviderCompatibility/AccountDeletionRestoreEvidence.cs) constructs synthetic checkpoints on real providers and executes the operator query, including a stale window before and after receipt pruning. Verify case and trailing-space variants do not match, the exact link blocks recovery, and removing that link restores a match. Retain evidence of both provider outcomes. Include the [Worker scenarios](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/AccountDeletionWorkerTests.cs), [independent device control](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Accounts/DeletionDeviceWindows.cs) and [isolated backup exercise](identity-incident.md#observed-checks) in full verification. The latter restores synthetic revocations. The deletion comparison uses constructed database states. A complete deployment restore with actual deletion checkpoints remains an operator exercise.
