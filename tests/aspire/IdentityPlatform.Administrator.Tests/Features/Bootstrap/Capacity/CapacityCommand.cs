using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Observe just the synthetic read scope. Keep native command text and parameters in memory only.</summary>
internal sealed class CapacityCommand : DbCommandInterceptor
{
    private const string Select = "SELECT ", Explain = "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) ";
    private const string Enable = "SET STATISTICS XML ON", Disable = "SET STATISTICS XML OFF";
    private const int Reads = 3, MaxCharacters = 1_048_576;
    private const string Authorizations = "OpenIddictAuthorizations", Tokens = "OpenIddictTokens", Aggregate = "COUNT(";
    private const string BigAggregate = "COUNT_BIG(";
    internal enum BudgetQuery
    {
        AuthorizationTotal,
        TokenTotals,
        OtherMetadata
    }

    internal sealed record BudgetPlan(BudgetQuery Query, CapacityPlan Plan);
    private readonly List<(string Sql, DbParameter[] Parameters)> commands = [];
    private readonly List<int> expected = [];

    /// <summary>Retain the provider's own parameter types for a single read-only replay.</summary>
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (!command.CommandText.StartsWith(Select, StringComparison.Ordinal))
        {
            throw new InvalidOperationException();
        }
        Assert.True(commands.Count < Reads);
        var parameters = command.Parameters.Cast<DbParameter>().Select(value => (DbParameter)((ICloneable)value).Clone()).ToArray();
        commands.Add((command.CommandText, parameters));
        return ValueTask.FromResult(result);
    }

    /// <summary>Classify the three fixed synthetic reads by table and aggregate before binding their summaries.</summary>
    internal BudgetQuery[] ExpectBudget()
    {
        BudgetQuery[] expectedQueries = [BudgetQuery.AuthorizationTotal, BudgetQuery.TokenTotals, BudgetQuery.OtherMetadata];
        ExpectRows(1, 1, 0);
        var queries = commands.Select(command => Classify(command.Sql)).ToArray();
        Assert.Equal(expectedQueries, queries);
        return queries;
    }

    /// <summary>Reject ambiguous or unrecognized sources without including SQL in the failure.</summary>
    private static BudgetQuery Classify(string sql)
    {
        var count = sql.Contains(Aggregate, StringComparison.OrdinalIgnoreCase) || sql.Contains(BigAggregate, StringComparison.OrdinalIgnoreCase);
        return (sql.Contains(Authorizations, StringComparison.Ordinal), sql.Contains(Tokens, StringComparison.Ordinal), count) switch
        {
            (true, false, true) => BudgetQuery.AuthorizationTotal,
            (false, true, true) => BudgetQuery.TokenTotals,
            (false, true, false) => BudgetQuery.OtherMetadata,
            _ => throw new InvalidOperationException()
        };
    }

    /// <summary>Detect omitted or additional statements before replaying any query.</summary>
    internal void ExpectRows(params int[] counts)
    {
        expected.AddRange(counts);
        Assert.Equal(expected.Count, commands.Count);
    }

    /// <summary>Inspect actual execution counters on the isolated fixture observer and reset session settings even on failure.</summary>
    internal async Task<List<CapacityPlan>> PlansAsync(DbConnection observer, bool postgres, CancellationToken token)
    {
        Assert.Equal(Reads, expected.Count);
        var plans = new List<CapacityPlan>();
        await using var settings = observer.CreateCommand();
        try
        {
            if (!postgres)
            {
                settings.CommandText = Enable;
                await settings.ExecuteNonQueryAsync(token);
            }
            foreach (var (sql, parameters) in commands)
            {
                await using var query = observer.CreateCommand();
                query.CommandText = postgres ? Explain + sql : sql;
                query.Parameters.AddRange(parameters);
                var rows = expected[plans.Count];
                var document = await ReadAsync(query, postgres, rows, token);
                var plan = postgres ? CapacityPlan.PostgreSql(document) : CapacityPlan.SqlServer(document);
                Assert.Equal(rows, plan.Rows);
                Assert.True(plan.Operators > 0);
                Assert.True(plan.MaxExecutions > 0);
                Assert.True(plan.MaxOperatorRows >= rows);
                plans.Add(plan);
            }
            return plans;
        }
        finally
        {
            if (!postgres)
            {
                settings.CommandText = Disable;
                await settings.ExecuteNonQueryAsync(CancellationToken.None);
            }
        }
    }

    /// <summary>Consume the SQL Server replay result before the one-row plan. PostgreSQL returns only the plan.</summary>
    private static async Task<string> ReadAsync(DbCommand command, bool postgres, int rows, CancellationToken token)
    {
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!postgres)
        {
            var seen = 0;
            while (await reader.ReadAsync(token))
            {
                seen++;
            }
            Assert.Equal(rows, seen);
            Assert.True(await reader.NextResultAsync(token));
        }
        Assert.Equal(1, reader.FieldCount);
        Assert.True(await reader.ReadAsync(token));
        var document = reader.GetString(0);
        Assert.InRange(document.Length, 1, MaxCharacters);
        Assert.False(await reader.ReadAsync(token));
        Assert.False(await reader.NextResultAsync(token));
        return document;
    }
}
