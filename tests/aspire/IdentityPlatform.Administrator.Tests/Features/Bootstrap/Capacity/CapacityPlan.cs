using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Reduce native plans to fixed numerical observations. Never retain command, parameter or object text.</summary>
internal sealed record CapacityPlan(int Rows, int Operators, int Scans, int Seeks, int Sorts, long MaxExecutions, long MaxOperatorRows)
{
    private const string Plan = "Plan", Plans = "Plans", Actual = "Actual Rows", Loops = "Actual Loops", Type = "Node Type";
    private const string Scan = "Scan", Seek = "Seek", Sort = "Sort";
    private static readonly XNamespace ShowPlan = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
    private const string Relational = "RelOp", Operation = "PhysicalOp", Counters = "RunTimeCountersPerThread", RowsAttribute = "ActualRows";
    private const string Executions = "ActualExecutions", RowsRead = "ActualRowsRead", Removed = "Rows Removed by Filter";

    /// <summary>Require actual root cardinality from one EXPLAIN ANALYZE result.</summary>
    internal static CapacityPlan PostgreSql(string document)
    {
        using var json = JsonDocument.Parse(document);
        Assert.Equal(1, json.RootElement.GetArrayLength());
        var root = json.RootElement[0].GetProperty(Plan);
        var operators = new List<string>();
        var (maximum, processed) = Collect(root, operators);
        var rows = root.GetProperty(Actual).GetDecimal();
        Assert.Equal(1, root.GetProperty(Loops).GetDecimal());
        Assert.Equal(decimal.Truncate(rows), rows);
        return Count(checked((int)rows), operators, maximum, processed);
    }

    /// <summary>Estimate per-node work from per-loop returned and filtered rows without retaining predicates.</summary>
    private static (long Executions, long Processed) Collect(JsonElement node, List<string> operators)
    {
        var maximum = node.GetProperty(Loops).GetInt64();
        var filtered = node.TryGetProperty(Removed, out var removed) ? removed.GetDecimal() : 0;
        var processed = checked((long)decimal.Round((node.GetProperty(Actual).GetDecimal() + filtered) * maximum));
        operators.Add(node.GetProperty(Type).GetString()!);
        if (node.TryGetProperty(Plans, out var children))
        {
            foreach (var child in children.EnumerateArray())
            {
                var nested = Collect(child, operators);
                maximum = Math.Max(maximum, nested.Executions);
                processed = Math.Max(processed, nested.Processed);
            }
        }
        return (maximum, processed);
    }

    /// <summary>Sum actual root rows across execution threads, rejecting estimated-only output.</summary>
    internal static CapacityPlan SqlServer(string document)
    {
        using var text = new StringReader(document);
        using var xml = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var plan = XDocument.Load(xml);
        var nodes = plan.Descendants(ShowPlan + Relational).ToArray();
        var root = nodes.Single(node => !node.Ancestors(ShowPlan + Relational).Any());
        var counters = root.Elements().Elements(ShowPlan + Counters).ToArray();
        Assert.NotEmpty(counters);
        var rows = counters.Sum(row => (int)row.Attribute(RowsAttribute)!);
        var maximum = nodes.Max(node => node.Elements().Elements(ShowPlan + Counters)
            .Sum(thread => (long)thread.Attribute(Executions)!));
        var processed = nodes.Max(node => node.Elements().Elements(ShowPlan + Counters)
            .Sum(thread => Math.Max((long)thread.Attribute(RowsAttribute)!, (long?)thread.Attribute(RowsRead) ?? 0)));
        return Count(rows, nodes.Select(node => (string)node.Attribute(Operation)!).ToArray(), maximum, processed);
    }

    /// <summary>Classify by each engine's physical operator labels without assuming index use or plan stability.</summary>
    private static CapacityPlan Count(int rows, IReadOnlyCollection<string> operators, long maximum, long processed) =>
        new(rows, operators.Count,
            operators.Count(name => name.Contains(Scan, StringComparison.Ordinal)),
            operators.Count(name => name.Contains(Seek, StringComparison.Ordinal)),
            operators.Count(name => name.Contains(Sort, StringComparison.Ordinal)), maximum, processed);
}
