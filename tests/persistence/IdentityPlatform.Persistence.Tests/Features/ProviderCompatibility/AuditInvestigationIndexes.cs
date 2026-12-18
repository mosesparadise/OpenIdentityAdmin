using System.Text.Json;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Verify the physical journal indexes on both engines before comparing all predecessor schema and history.</summary>
internal static class AuditInvestigationIndexes
{
    internal const string PostgresMigration = "20261218074727_AuditInvestigation", SqlMigration = "20261218074747_AuditInvestigation";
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
        var query = pg ? MigrationCompatibilityTests.PostgresIndexes : MigrationCompatibilityTests.SqlIndexes;
        var name = pg ? PgName : SqlName;
        var result = DeviceKeyUpgradeTests.RemoveMigration(snapshot, pg ? PostgresMigration : SqlMigration, []);
        var rows = result[query].Select(raw => (Raw: raw, Values: JsonSerializer.Deserialize<string?[]>(raw)!)).ToArray();
        foreach (var (index, columns) in Expected)
        {
            var matches = rows.Where(row => row.Values[name] == index).Select(row => row.Values).ToArray();
            Assert.All(matches, row => Assert.True(row[0] == Schema && row[1] == Journal));
            if (pg)
            {
                var definition = Assert.Single(matches)[Definition]!;
                Assert.StartsWith(Ordinary, definition);
                Assert.EndsWith($"({string.Join(Separator, columns.Select(column => $"\"{column}\""))})", definition);
            }
            else
            {
                RetirementUpgradeIndexes.RequireSql((Journal, index, false, columns), matches, result[DatabaseSnapshot.Columns]);
            }
        }
        result[query] = rows.Where(row => row.Values[name] is not { } key || !Expected.ContainsKey(key)).Select(row => row.Raw).ToArray();
        return result;
    }
}
