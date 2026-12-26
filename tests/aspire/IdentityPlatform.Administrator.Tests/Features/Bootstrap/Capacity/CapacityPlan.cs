using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Reduce native plans to fixed numerical observations. Never retain command, parameter or object text.</summary>
internal sealed record CapacityPlan(int Rows, int Operators, int Scans, int Seeks, int Sorts, long MaxExecutions)
{
    private const string Plan = "Plan", Plans = "Plans", Actual = "Actual Rows", Loops = "Actual Loops", Type = "Node Type";
    private const string Scan = "Scan", Seek = "Seek", Sort = "Sort";
    private static readonly XNamespace ShowPlan = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
    private const string Relational = "RelOp", Operation = "PhysicalOp", Counters = "RunTimeCountersPerThread", RowsAttribute = "ActualRows";
    private const string Executions = "ActualExecutions";

    /// <summary>Require actual root cardinality from one EXPLAIN ANALYZE result.</summary>
    internal static CapacityPlan PostgreSql(string document)
    {
        using var json = JsonDocument.Parse(document);
        Assert.Equal(1, json.RootElement.GetArrayLength());
        var root = json.RootElement[0].GetProperty(Plan);
        var operators = new List<string>();
        var maximum = Collect(root, operators);
        var rows = root.GetProperty(Actual).GetDecimal();
        Assert.Equal(1, root.GetProperty(Loops).GetDecimal());
        Assert.Equal(decimal.Truncate(rows), rows);
        return Count(checked((int)rows), operators, maximum);
    }

    /// <summary>Traverse child nodes without inspecting predicates or outputs.</summary>
    private static long Collect(JsonElement node, List<string> operators)
    {
        var maximum = node.GetProperty(Loops).GetInt64();
        operators.Add(node.GetProperty(Type).GetString()!);
        if (node.TryGetProperty(Plans, out var children))
        {
            foreach (var child in children.EnumerateArray())
            {
                maximum = Math.Max(maximum, Collect(child, operators));
            }
        }
        return maximum;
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
        return Count(rows, nodes.Select(node => (string)node.Attribute(Operation)!).ToArray(), maximum);
    }

    /// <summary>Classify by each engine's physical operator labels without assuming index use or plan stability.</summary>
    private static CapacityPlan Count(int rows, IReadOnlyCollection<string> operators, long maximum) => new(rows, operators.Count,
        operators.Count(name => name.Contains(Scan, StringComparison.Ordinal)),
        operators.Count(name => name.Contains(Seek, StringComparison.Ordinal)),
        operators.Count(name => name.Contains(Sort, StringComparison.Ordinal)), maximum);
}
