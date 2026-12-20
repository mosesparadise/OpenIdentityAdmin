namespace IdentityPlatform.Core.Features.ConfigurationHealth;

/// <summary>Restrict reads to one known application or a fixed-size forward seek over canonical management identifiers.</summary>
internal sealed record DashboardQuery(string? Application, string? State, string? Rule, string? After, string Query)
{
    internal const string Target = "application", Status = "state", Check = "rule", Cursor = "cursor";
    internal const string Open = "open", Resolved = "resolved", Clean = "clean", Retired = "retired";
    internal const string Pending = "unevaluated", Interrupted = "interrupted", Running = "running";
    internal const int Size = 10, MaximumField = 96;
    private const char Separator = '.';

    /// <summary>Reject ambiguous keys, unbounded inputs, alternate spellings and positions belonging to different filters.</summary>
    internal static DashboardQuery? Parse(IEnumerable<KeyValuePair<string, string[]>> input)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, items) in input)
        {
            if (key is not (Target or Status or Check or Cursor) ||
                items is not [{ Length: > 0 and <= MaximumField } value] || !values.TryAdd(key, value))
            {
                return null;
            }
        }
        var id = values.GetValueOrDefault(Target);
        var state = values.GetValueOrDefault(Status);
        var rule = values.GetValueOrDefault(Check);
        if (id is not null && !DashboardRules.Identifier(id) || DashboardRules.Rule(rule) != rule ||
            state is not (null or Open or Resolved or Clean or Retired or Pending or Interrupted or Running))
        {
            return null;
        }
        var cursor = values.GetValueOrDefault(Cursor);
        var after = cursor?.Split(Separator)[0];
        var query = new DashboardQuery(id, state, rule, after, string.Join('&', values.Select(pair => pair.Key + '=' + pair.Value)));
        return cursor is null || id is null && DashboardRules.Identifier(after) && cursor == query.Position(after!) ? query : null;
    }

    /// <summary>A public seek position never authorizes access or changes a filter.</summary>
    internal string Position(string id) => string.Join(Separator, id, State, Rule);
}
