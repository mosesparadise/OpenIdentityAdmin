using System.Text.Json;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Verify the physical journal indexes on both engines before comparing all predecessor schema and history.</summary>
internal static class AuditInvestigationIndexes
{
    internal const string PostgresMigration = "20261218074727_AuditInvestigation", SqlMigration = "20261218074747_AuditInvestigation";
    internal const string PostgresSessions = "20261218115441_SessionAuditInvestigation";
    internal const string SqlSessions = "20261218115459_SessionAuditInvestigation";
    internal const string PostgresFindings = "20261219230931_ConfigurationFindings";
    internal const string PostgresPlatformDelivery = "20261218133716_AuditDelivery";
    internal const string PostgresSessionsDelivery = "20261218133732_AuditDelivery";
    internal const string SqlFindings = "20261219230936_ConfigurationFindings";
    internal const string SqlPlatformDelivery = "20261218133748_AuditDelivery";
    internal const string SqlSessionsDelivery = "20261218133802_AuditDelivery";
    private const string Postgres = "PostgreSql", Schema = "platform", Journal = "SecurityAuditIntent";
    private const string Separator = ", ", Ordinary = "CREATE INDEX ";
    private const int PgName = 4, SqlName = 3, Definition = 6;
    private static readonly Dictionary<string, string[]> Expected = new()
    {
        ["IX_SecurityAuditIntent_OccurredAt_Id"] = ["OccurredAt", "Id"],
        ["IX_SecurityAuditIntent_ActorId_OccurredAt_Id"] = ["ActorId", "OccurredAt", "Id"],
        ["IX_SecurityAuditIntent_TargetId_OccurredAt_Id"] = ["TargetId", "OccurredAt", "Id"]
    };

    /// <summary>Strip only the validated additive delta. Keep the prior time index and every original row in the comparison.</summary>
    internal static Dictionary<string, string[]> Predecessor(string provider, Dictionary<string, string[]> snapshot)
    {
        var pg = provider == Postgres;
        snapshot = DeviceKeyUpgradeTests.RemoveMigration(snapshot, pg ? PostgresFindings : SqlFindings, [Issue, Schedule]);
        RequireDeliveryIndex(pg, snapshot, Schema);
        var prior = DeviceKeyUpgradeTests.RemoveMigration(snapshot, pg ? PostgresPlatformDelivery : SqlPlatformDelivery, [Ledger]);
        var result = DeviceKeyUpgradeTests.RemoveMigration(prior, pg ? PostgresMigration : SqlMigration, []);
        return CheckIndexes(pg, result, Schema, Journal, Expected);
    }

    private const string Issue = "ConfigurationIssue", Schedule = "ConfigurationJob";
    private const string Ledger = "AuditDispatch", DueIndex = "IX_AuditDispatch_Journal_DueAt_EventId";
    private static readonly string[] DueKeys = ["Journal", "DueAt", "EventId"];

    /// <summary>Check the queue index independently in each schema even when the index names coincide.</summary>
    private static void RequireDeliveryIndex(bool pg, Dictionary<string, string[]> snapshot, string schema)
    {
        var query = pg ? MigrationCompatibilityTests.PostgresIndexes : MigrationCompatibilityTests.SqlIndexes;
        var matches = snapshot[query].Select(raw => JsonSerializer.Deserialize<string?[]>(raw)!)
            .Where(row => row[0] == schema && row[1] == Ledger && row[pg ? PgName : SqlName] == DueIndex).ToArray();
        if (pg)
        {
            var definition = Assert.Single(matches)[Definition]!;
            Assert.StartsWith(Ordinary, definition);
            Assert.EndsWith($"({string.Join(Separator, DueKeys.Select(column => $"\"{column}\""))})", definition);
        }
        else
        {
            RetirementUpgradeIndexes.RequireSql((Ledger, DueIndex, false, DueKeys), matches, snapshot[DatabaseSnapshot.Columns], schema);
        }
    }

    private const string Sessions = "bff", Browser = "BrowserSessionAudit", Tickets = "AdminSessionAudit";
    private const string BrowserIndex = "IX_BrowserSessionAudit_OccurredAt_Id", TicketIndex = "IX_AdminSessionAudit_OccurredAt_Id";
    private static readonly string[] Position = ["OccurredAt", "Id"];

    /// <summary>Validate the session indexes separately, retaining both migrations for the sessions history check.</summary>
    internal static Dictionary<string, string[]> SessionPredecessor(string provider, Dictionary<string, string[]> snapshot)
    {
        RequireDeliveryIndex(provider == Postgres, snapshot, Sessions);
        var result = CheckIndexes(provider == Postgres, new(snapshot), Sessions, Browser,
            new()
            {
                [BrowserIndex] = Position
            });
        return CheckIndexes(provider == Postgres, result, Sessions, Tickets,
            new()
            {
                [TicketIndex] = Position
            });
    }

    /// <summary>Compare real engine definitions against the exact schema, table and ordered keys.</summary>
    private static Dictionary<string, string[]> CheckIndexes(bool pg, Dictionary<string, string[]> result, string schema, string table,
        Dictionary<string, string[]> expected)
    {
        var query = pg ? MigrationCompatibilityTests.PostgresIndexes : MigrationCompatibilityTests.SqlIndexes;
        var name = pg ? PgName : SqlName;
        var rows = result[query].Select(raw => (Raw: raw, Values: JsonSerializer.Deserialize<string?[]>(raw)!)).ToArray();
        foreach (var (index, columns) in expected)
        {
            var matches = rows.Where(row => row.Values[name] == index).Select(row => row.Values).ToArray();
            Assert.All(matches, row => Assert.True(row[0] == schema && row[1] == table));
            if (pg)
            {
                var definition = Assert.Single(matches)[Definition]!;
                Assert.StartsWith(Ordinary, definition);
                Assert.EndsWith($"({string.Join(Separator, columns.Select(column => $"\"{column}\""))})", definition);
            }
            else
            {
                RetirementUpgradeIndexes.RequireSql((table, index, false, columns), matches, result[DatabaseSnapshot.Columns], schema);
            }
        }
        result[query] = rows.Where(row => row.Values[name] is not { } key || !expected.ContainsKey(key)).Select(row => row.Raw).ToArray();
        return result;
    }
}
