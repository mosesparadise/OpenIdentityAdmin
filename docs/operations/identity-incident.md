# Rehearse a suspected administrator compromise

Use a private case and disposable data. This tabletop exercises FR-25 and NFR-01/05/06/08. It authorizes no operational changes. The example assumes a single region, a lost administrator device, a later corroborating signal and a restore from before containment.

## Decision log

Times are offsets from the simulated report. They describe the order of the exercise. Start real clocks from the applicable events and record UTC times, decision makers, confidence, affected scope, evidence references, action results and next review in the restricted case.

| Inject | Decision taken in the exercise | Owner and exit condition |
| --- | --- | --- |
| +0 min · Last known administrator reports loss of a device | Use the neutral [support response](credential-loss.md). Escalate immediately. A report alone leaves account state unchanged. Preserve relevant records and open the notification assessment now. | Support routes to incident command. Security starts independent validation. |
| +3 min · Correlated ticket activity after reported loss | Treat access as suspect. Check issuer and platform [journals](audit-investigation.md), [browser state](administrator-browser-sessions.md), external provider and relying-party observations. Preserve original records and integrity results before rotation or expiry where safe. Record gaps and clock uncertainty. | Security scopes the affected identities, devices, applications, data categories, time window and locations. Evidence owner restricts access and suspends disposal under the case hold. |
| +5 min · Independent evidence warrants containment, no verified successor | Request authorized infrastructure isolation of affected ingress, issuance, administrative access and downstream use. Keep mandatory enforcement in force even if administration becomes unavailable. Refuse discretionary removal of the last usable administrator. Apply only supported revocations with current authority. | Incident command requires confirmation on each instance and downstream system. Escalate unavailable controls and keep isolation until exposure is bounded. |
| +9 min · Data loss requires a pre-containment backup | Reject direct traffic cutover. Preserve the originals and the independent post-backup change record. Restore both stores offline and check for reappearing access as below. | Recovery owner reconciles through the isolation time. Any unknown interval, failed check or partial change keeps traffic closed. |
| +20 min · Isolated checks pass, proof of ownership and disclosure scope remain uncertain | Maintain isolation. No support reset, proof bypass, transfer to a new subject or bootstrap replay. Record potential indefinite loss of administration. Update affected-party and regulator assessments now. | Incident command reconvenes with security, service owners and privacy counsel before the earliest applicable deadline or immediately on new evidence. |

The evidence custodian records source, acquisition time, digest, custodian, access and each transfer privately. Verify integrity at handover. Preserve records under every applicable hold. Require documented release by each issuing authority and disposal authorization from the records owner under the approved schedule before any destruction. Retain disposal evidence separately.

The offsets set no service level. If signing keys, encryption credentials, the issuer ring or backups might be compromised, distrust those copies and escalate to key custodians immediately. Require separately authorized replacement, issuer and relying-party trust updates, revocation and exposure review before resuming. The [ordinary restore procedure](issuer-protection.md) with the original keys cannot resolve that incident.

## Verify recovery before reopening

1. Reconcile disablement, changed credentials, lost factors, sessions and tickets, grants and revocable tokens, application state, erased data and outstanding jobs against trusted changes since capture. Check both databases and their dependencies, protected material, configuration, build provenance and [audit integrity](audit-integrity.md). Preserve immutable history. Quarantine stale or conflicting state. Never run the rehearsal fixture SQL on operational data.
2. Verify committed revocations independently. Test rejection by each platform-owned API instance within five seconds of commit. Account for external offline acceptance until maximum token lifetime plus allowed skew, or obtain verified earlier containment. Include external sessions and downstream copies. A restored row count cannot establish enforcement.
3. Use only [supported recovery](credential-loss.md#contain-risk-and-close-the-case) for a holder with sufficient proof. Require evidence of safe administration, denied stale access, healthy authorized paths, reconciled delivery queues, monitoring and a return-to-isolation plan. Record service and security sign-off and the incident commander's decision before staged reopening. Stop on divergence. Review causes, remedial owners, retest dates and outstanding notifications independently of service recovery.

## Decide who needs notice

Open a separate decision for each controller, processor, partner, regulator, affected group and contractual contact in scope. Privacy and legal owners determine applicable jurisdictions, awareness events, reporting thresholds, time limits, time zones and delegated authority. Track the earliest possible deadline and escalate uncertainty immediately to their alternates. Do not wait for full attribution or recovery. Record the grounds and next review for every pending, required or unnecessary notice.

In this scenario the lost device and ticket activity do not establish which records were viewed. Escalate possible exposure and prepare a restricted brief with known facts, uncertainties, scale, likely consequences, containment, protective actions and a contact route. **The notification decision remains open.** Require authorized delivery, receipts and follow-up for required notices, including any staged reports. No message was sent. Keep [vulnerability disclosure](vulnerability-response.md) separate. Neither process cancels the other's deadlines.

## Observed checks

The [two-provider exercise](../../specs/077-release-packaging/quickstart.md) used an already disabled administrator, unusable credentials and synthetic session and grant records. The [reconciliation check](../../scripts/product_release/recovery.py) observed missing post-backup invalidations in the isolated copies, reapplied the fixture invalidations and rechecked originals, restores and protected dependencies. The most recent full run used for this tabletop was PR #365, run `52685724966` attempt 2, job `163073400293`, PR head `9ec261632b0f069a9eb6bdc50d24e682c75a7ec7`, tested merge build `aad4732002144b98b22ab936d34c1fd203c2be68`.

| Provider | Snapshot age in ns | Isolated recovery in ns |
| --- | ---: | ---: |
| PostgreSQL | 1518764890 | 7667174876 |
| SQL Server | 1712344874 | 7664732943 |

Both fixtures met the proposed 900-second point and 3,600-second recovery bounds. These intervals end before any traffic cutover. Production scale, independently enforced revocation latency, human response, live failover and legal deadlines remain unmeasured here.

Repeat the disposable [installation exercise](../../scripts/rehearse_release.py) in the controlled release job. Run the recovery, PostgreSQL restore, SQL Server restore, replacement and rollover suites (`scripts/test_release_*.py`) and the [triage rehearsal](vulnerability-response.md#rehearsal). All 37 recovery-related controls passed locally. The separate synthetic triage exercise retained the unresolved, late and stale-scope outcomes. Require the gate to reject even a one-nanosecond overrun and incomplete reconciliation.
