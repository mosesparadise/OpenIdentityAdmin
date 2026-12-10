using System.Text.Json;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Checks the seeded budget, new nullable end time and complete historical session rows in a current physical snapshot.</summary>
internal static class OrdinarySessionSchemaWitness
{
    internal const string PgMigration = "20261210221312_OrdinaryIssuerSession";
    internal const string SqlMigration = "20261210221316_OrdinaryIssuerSession";
    private const string Postgres = "PostgreSql", Schema = "platform", Window = "OrdinarySignInWindow", Sessions = "LocalIdentitySession";
    private const string End = "EndedAt", Nullable = "YES", BigInt = "bigint", Zero = "0", One = "1";
    private const string Rows = "SELECT * FROM", SessionRows = "SELECT * FROM \"platform\".\"LocalIdentitySession\"";
    private const string WindowRows = "SELECT * FROM \"platform\".\"OrdinarySignInWindow\"";
    private const int NameCell = 5, NullableCell = 8, TypeCell = 9;

    /// <summary>Projects the checked additive changes out before comparing every earlier metadata and data cell.</summary>
    internal static Dictionary<string, string[]> Predecessor(string provider, Dictionary<string, string[]> source)
    {
        var history = AdministratorUpgradeWitness.PlatformHistory;
        var migration = provider == Postgres ? PgMigration : SqlMigration;
        if (!source[history].Any(row => Cells(row)[0] == migration))
        {
            return source;
        }
        Assert.Equal([One, Zero, Zero], Cells(Assert.Single(source[WindowRows])));
        var columns = source[DatabaseSnapshot.Columns];
        var end = Assert.Single(columns, row => Cells(row) is [Schema, Sessions, ..] cells && cells[NameCell] == End);
        Assert.Equal(Nullable, Cells(end)[NullableCell]);
        Assert.Equal(BigInt, Cells(end)[TypeCell]);
        var result = new Dictionary<string, string[]>(source, StringComparer.Ordinal);
        result.Remove(WindowRows);
        foreach (var (query, rows) in source.Where(pair => !pair.Key.StartsWith(Rows, StringComparison.Ordinal)))
        {
            result[query] = rows.Where(row => Cells(row) is not [Schema, Window, ..] && (query != DatabaseSnapshot.Columns || row != end)).ToArray();
        }
        result[SessionRows] = source[SessionRows].Select(WithoutEnd).Order(StringComparer.Ordinal).ToArray();
        result[history] = source[history].Where(row => Cells(row)[0] != migration).ToArray();
        BrowserAuditMigrationRows.RequireHistory(result[history], source[history], migration);
        return result;
    }

    /// <summary>Requires each preexisting session's added value to be null before comparing its complete preceding representation.</summary>
    private static string WithoutEnd(string row)
    {
        var cells = Cells(row);
        Assert.Null(cells[^1]);
        return JsonSerializer.Serialize(cells[..^1]);
    }

    /// <summary>Reads one originally captured provider row.</summary>
    private static string?[] Cells(string row) => JsonSerializer.Deserialize<string?[]>(row)!;
}
