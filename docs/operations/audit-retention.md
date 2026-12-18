# Plan audit retention

Use this one-shot command to estimate how many old journal events need review. The command reads Platform and Sessions, checks their migration histories and prints aggregate JSON. It has no apply mode. It cannot prune events, receipts, private files, notification requests, sessions or logs.

## Before running

1. Choose a proposed period with the people responsible for audit evidence and legal holds. The default of **365 days** comes from [NFR-10](../approved-v0.2/00-prd.md). It is a planning assumption. A deployment owner still needs to approve the policy for each jurisdiction, including copies, backups and downstream systems.
2. Use the Migrator build matching both deployed schemas. Have the secret store supply `ConnectionStrings__platform` and `ConnectionStrings__adminsessions` to this process only. Use separate read-only database identities with access to their respective migration histories, journals, dispatch ledgers and dependency tables. Do not put connection strings on the command line or give either application host the other store's credentials.
3. Set `Database__Provider` to `PostgreSql` or `SqlServer`. Leave `LocalDevelopment__ProvisionRuntimeRoles` unset or set it to `false`. Select a quiet period or use consistent restored copies. The planner bounds returned rows and has a cooperative 60-second deadline. Some correlation and ticket checks can scan unindexed history.
4. Run the published assembly with the **explicit operation** below. Omitting the operation selects the Migrator's existing upgrade default.

```sh
dotnet IdentityPlatform.Migrator.dll --Operation audit-retention-plan --AuditRetention:Days 365
```

For a source checkout, use `dotnet run --project src/migrations/IdentityPlatform.Migrator -- --Operation audit-retention-plan --AuditRetention:Days 365`. The optional `AuditRetention__Days` environment setting accepts the same whole days from 1 through 36,500. A missing setting uses the proposal. An invalid value fails the command.

## Interpret the report

Exit code 0 returns one JSON document with `dryRun`, `days`, `observedUtc`, `cutoffUtc`, `platform`, `browser` and `ticket`. A nonzero exit produces no usable plan. Check both credentials, configuration and migration histories. Resolve any upgrade through the separate deployment procedure. Never assume an unreadable journal is empty.

The command rounds the observation instant down to a whole UTC second, subtracts the specified days, then selects events strictly older than that cutoff. Platform uses Unix seconds. Browser and Ticket use UTC ticks. For each journal it orders by event time then native event ID, inspects at most the first 128 and uses one extra record to set `hasMore`. A true flag means the report covers only the oldest window. Repeating the command does not advance a cursor. Do not extrapolate counts to the rest of the journal.

Each examined row goes into the first matching category below. The five counts add up to `examined`.

| Count | Interpretation |
| --- | --- |
| `missingHandoff` | No receipt exists for this journal and event. This includes delivery that has never been enabled. |
| `pendingHandoff` | Delivery is outstanding, including leased work and scheduled or overdue retries. |
| `referenced` | The event has a protected dependency or belongs to a reserved class of evidence. |
| `reviewRequired` | The event or receipt has an unrecognized action, invalid identifier or suspect time. |
| `candidates` | No modeled hold was found for this delivered event. Review it under the approved policy before considering any future cleanup. |

Protection covers restrictive and cascading foreign keys, deployment and subject-grant evidence, browser logout reconciliation, ticket bindings, retained workflow identifiers, and shared or related correlations across both stores. A newer event can protect an older one. Reads run sequentially and can observe different committed states. This is a planning sample, with no cross-store snapshot guarantee. Only the [local handoff](audit-delivery.md) is recorded. The command cannot establish collector receipt, custody, statutory exceptions or litigation holds. Keep reports restricted. No count authorizes destruction.

## Rehearse on disposable data

With the pinned .NET SDK and Docker, run from the repository root.

```sh
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests --parallel none --filter-class '*AuditRetentionTests'
dotnet test --project tests/backend/IdentityPlatform.Host.Tests --filter-class '*AuditRetentionConfigurationTests'
```

The provider scenarios use synthetic records in disposable PostgreSQL and SQL Server databases. They check cutoff equality, same-ID isolation across journals, pending and missing delivery, restricted and cascading references, cross-store evidence, held tickets and truncation. They run the production command and compare database snapshots. The configuration tests check both provider models against the reviewed foreign-key inventory and exercise invalid options and role provisioning.
