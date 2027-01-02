# Issuer capacity and retained tokens

[Protocol operations](protocol-interoperability.md) · [Preflight](../../specs/078-capacity-evidence/quickstart.md#review-admission-and-storage-before-running) · [Component measurements](../../specs/082-issuer-capacity/measurements.md) · [Incident handling](identity-incident.md)

Use this guide for internal review of the split managed token budgets. It grants no production access, deployment or disposal authority.

## Measure the shared store

Use an authorized read-only observer on the Platform database. Take one consistent observation of the authoritative store. Use a quiescent interval or an already supported consistent snapshot. Avoid dirty reads and lagging replicas. Do not enable database options or take the issuer lock to run diagnostics. Limit command time and frequency. Both queries can scan substantial history. If a query times out or an observation is incomplete, mark occupancy unknown and hold the planned increase.

Run the query for the selected provider. It returns only the three inputs to the offline check. Do not log SQL parameters, client or subject IDs, credentials, session handles or individual rows. Record the UTC observation time, engine, application revision, active writer set and the three counts in the restricted operations record.

### PostgreSQL

```sql
SELECT count(*) AS managed_tokens,
       count(*) FILTER (
         WHERE t."Type" COLLATE "C" = 'urn:ietf:params:oauth:token-type:access_token'
           AND p."Profile" COLLATE "C" IN ('managed-machine-v1', 'managed-machine-key-v1')
       ) AS machine_tokens,
       (SELECT count(*)
        FROM platform."OpenIddictAuthorizations" AS g
        JOIN platform."OpenIddictApplications" AS a ON a."Id" = g."ApplicationId"
        JOIN platform."ApplicationPolicy" AS q ON q."ApplicationId" = a."Id" COLLATE "C"
       ) AS managed_authorizations
FROM platform."OpenIddictTokens" AS t
JOIN platform."OpenIddictApplications" AS c ON c."Id" = t."ApplicationId"
JOIN platform."ApplicationPolicy" AS p ON p."ApplicationId" = c."Id" COLLATE "C";
```

### SQL Server

```sql
SELECT COUNT_BIG(*) AS managed_tokens,
       COUNT_BIG(CASE
         WHEN (t.[Type] + N'|') COLLATE Latin1_General_100_BIN2 = N'urn:ietf:params:oauth:token-type:access_token|'
          AND (p.[Profile] + N'|') COLLATE Latin1_General_100_BIN2 IN (N'managed-machine-v1|', N'managed-machine-key-v1|')
         THEN 1 END) AS machine_tokens,
       (SELECT COUNT_BIG(*)
        FROM platform.OpenIddictAuthorizations AS g
        JOIN platform.OpenIddictApplications AS a ON a.Id = g.ApplicationId
        JOIN platform.ApplicationPolicy AS q ON q.ApplicationId = a.Id COLLATE Latin1_General_100_BIN2
       ) AS managed_authorizations
FROM platform.OpenIddictTokens AS t
JOIN platform.OpenIddictApplications AS c ON c.Id = t.ApplicationId
JOIN platform.ApplicationPolicy AS p ON p.ApplicationId = c.Id COLLATE Latin1_General_100_BIN2;
```

## Interpret the counts

Use [native accounting](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications/ManagedNativeBudget.cs) and the [managed limits](../../src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications/ManagedLoginRules.cs) for the deployed revision. Include every status and expiry and all disabled and retired applications. Never filter by live authorization. The SQL Server separator keeps trailing spaces significant under padded equality. A noncanonical type on a machine client stays in the other pool. An unmanaged application with no policy is outside these counts.

| Count or signal | Boundary | Action |
| --- | --- | --- |
| Machine access tokens | 110,000 across both peers | Remaining slots are 110,000 minus `machine_tokens`. At equality further machine issuance must stop. |
| Other managed tokens | 20,000 across both peers | Subtract `machine_tokens` from `managed_tokens`. An operation requiring a new row must fit its full delta. |
| Managed authorizations | 2,000 | Include revoked entries. Equality permits a machine exchange that adds no authorization if the other budgets permit it. |
| Retained and live managed requests | 10,000 retained, 128 live | Separate cache limits apply inside the other pool. Check the issuer's current request classification and expiry cutoff before diagnosing an interactive failure. Unknown status can count as live. |
| Protected traffic | Per process, 1,800 total and 600 uncredited attempts per fixed minute, 16 concurrent, no queue | Keep all account, protocol and discovery traffic in the same peer's budget. A committed and successfully published machine grant can return its own uncredited slot in that window. It never returns total capacity. |

The queries cover the first three rows. The issuer remains authoritative for concurrent reservations, request types, time cutoffs and final deltas. Administrator protocol quotas, session storage, disk capacity, log growth and audit forwarding have independent limits. No pool lends unused slots to another. Over-limit or inconsistent counts call for investigation before reopening traffic.

## Plan the next interval

1. Measure before warm-up. Reconcile in-flight and uncertain commitments once. Record the latest observation and a conservative upper bound for writes since it was taken. Include expected non-machine and authorization growth separately.
2. Reserve warm-up, test offers and other issuances. At 50 successful exchanges per second, 300 seconds of warm-up plus 1,800 measured seconds add 105,000 machine rows. Even an empty machine pool lasts only 2,200 seconds at that rate without reclamation. Do not repeat a run on the assumption that tokens have expired.
3. Estimate time to the limit by dividing free slots by a conservative sustained **commit** rate. Include failed publications that committed. At zero or unknown rate report the headroom and uncertainty. Alert the operations owner when the next planned interval and the time needed to stop writers could consume the remaining slots. Hold new traffic if safe headroom cannot be established.
4. Run the offline model below from the reviewed checkout. Recheck occupancy after warm-up, during sustained use at a safe cadence and after drain. Do not give post-warm-up counts to the same five-minute model without adjusting the plan. Preserve the actual window ages, routing and both peers' competing work in the run record.

For 10,000 other tokens, 5,000 machine tokens, no managed authorizations and no competing work, this leaves exactly 90,000 storage slots for measurement.

```sh
python3 -m scripts.capacity.preflight --managed-tokens 15000 --machine-tokens 5000 \
  --managed-authorizations 0 --warmup-seconds 300 --first-peer-percent 50
```

If the first peer also has one other attempt per minute that commits without credit, reserve both its attempt and its storage. With 5,089 existing machine tokens this reduces the measurement ceiling from 89,911 to 89,875.

```sh
python3 -m scripts.capacity.preflight --managed-tokens 15089 --machine-tokens 5089 \
  --managed-authorizations 0 --warmup-seconds 300 \
  --competing-attempts 1 0 --committed-attempts 1 0
```

Exit 0 means measurement is still required. Exit 1 blocks the declared plan. Exit 2 means inputs or reviewed sources are invalid or unavailable. Do not override a failed source check. Inspect `measurement_headroom`, `scheduled_denials` and `scheduled_success_upper_bound` separately. Even routing and timely publication are assumptions. See the [peer budget examples](../../specs/082-issuer-capacity/bounds.md).

## Respond to exhaustion

- For a local 429, pause new work and inspect concurrency, charged attempts and total admissions on that peer. Include discovery, failed requests and cancellations. Preserve denials in the error count. Do not restart a process, spoof forwarding information or switch peers to bypass the limit.
- For a 503, timeout or lost reply, stop automated submissions. Check capacity, database health, lock waits, transaction deadlines and publication outcomes. A 503 alone cannot identify the cause. Reconcile committed token and issuance audit counts against successful responses. Do not resubmit a code, rotating refresh token or uncertain mutation. Use the appropriate new authorization journey when needed.
- For a full pool, hold new issuance that requires space. Preserve existing revocation, introspection, sign-out and unaffected administrator access where safe. Verify those paths independently with approved synthetic controls. Escalate any authority inconsistency under the [identity incident procedure](identity-incident.md). Do not promise continuity from a successful health probe.
- Retain original catalogue references, policy history, audit intents and issued tokens even if delivery failed. Expiration, revocation and retirement do not release this capacity. Neither replica count nor credential replacement changes shared occupancy. Seek an approved capacity or retention change. No manual purge, quota override or shortening of a legal hold is authorized.

## Change versions and recover

1. Inventory all issuing and grant-writing processes. Drain and stop incompatible writers together. Confirm completion of outstanding transactions and reconcile uncertain commits. Preserve current signing, encryption and Data Protection material, canonical issuer, revocation state and the authoritative database.
2. Before reverting to a combined-budget release, compare **all** managed tokens with its 20,000-token ceiling. Include any writes that can still complete and space for the next permitted operation. Check the target revision's request, authorization, schema and key compatibility independently. For example 15,000 other and 6,000 machine tokens fit the split pools but exceed the old limit. At exactly 20,000 there is no room for a new token.
3. If compatibility, authority or headroom is uncertain, keep incompatible writers stopped and recover forward. Do not roll back the database to erase issuance or revocation evidence. An infrastructure restore requires its own reconciled [recovery controls](deletion-recovery.md). Preserve the [issuer keys and revocations](issuer-protection.md).
4. Before resuming planned work, verify matching writer versions, quotas, authoritative counts, both peers' current decisions, denial of withdrawn authority and an unaffected control. Record the chosen version, decision owner, remaining capacity and next observation. Keep the [reference workload and release gates](../../specs/082-issuer-capacity/spec.md) open until verified.
