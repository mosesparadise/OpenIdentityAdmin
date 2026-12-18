using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Core.Features.Audit;

/// <summary>Parses single-valued filters and a public keyset position. The cursor grants no access.</summary>
internal sealed record AuditQuery(string? Actor, string? Target, string? Action, string? Outcome, int Size,
    long? From, long? Until, long? Last, Guid Id, string Query, string? Journal)
{
    internal const string ActorField = "actor", TargetField = "target", ActionField = "action", OutcomeField = "outcome";
    internal const string Start = "from", End = "until", Cursor = "cursor", PageSize = "pageSize";
    internal const int MaxField = 160, DefaultDays = 7, MaxDays = 31;
    private const string UtcFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'", Compact = "N";
    private const string JournalSeparator = "|";
    private const char Separator = '.';

    /// <summary>Reject duplicates, aliases, unknown values and malformed intervals at both HTTP boundaries.</summary>
    internal static AuditQuery? Parse(IEnumerable<KeyValuePair<string, string[]>> input, bool browser = false)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, items) in input)
        {
            if (items is not [{ Length: > 0 and <= MaxField } value] || !values.TryAdd(key, value))
            {
                return null;
            }
        }
        var journal = values.GetValueOrDefault(SessionAuditRules.Journal);
        if (journal is not null && (!browser || journal is not (SessionAuditRules.Browser or SessionAuditRules.Ticket)) ||
            values.Any(pair => !Allowed(pair.Key, pair.Value, journal)))
        {
            return null;
        }
        var size = ApplicationListQuery.DefaultSize;
        if (values.TryGetValue(PageSize, out var raw) && (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out size) ||
            size is < 1 or > ApplicationListQuery.MaximumSize || raw != size.ToString(CultureInfo.InvariantCulture)) ||
            !Time(values.GetValueOrDefault(Start), out var from) || !Time(values.GetValueOrDefault(End), out var until) ||
            from.HasValue != until.HasValue || from is { } start && !Window(start, until!.Value))
        {
            return null;
        }
        var query = string.Join('&', values.Select(pair => pair.Key + '=' + Uri.EscapeDataString(pair.Value)));
        var parsed = new AuditQuery(values.GetValueOrDefault(ActorField), values.GetValueOrDefault(TargetField),
            values.GetValueOrDefault(ActionField), values.GetValueOrDefault(OutcomeField), size, from, until, null, Guid.Empty, query, journal);
        return values.TryGetValue(Cursor, out var cursor) ? parsed.Continue(cursor) : parsed;
    }

    /// <summary>Restrict query vocabulary to fields that can actually be displayed.</summary>
    private static bool Allowed(string key, string value, string? journal) => key switch
    {
        ActorField or TargetField => journal is null && AuditRules.Identifier(value),
        SessionAuditRules.Journal => true,
        ActionField when journal == SessionAuditRules.Browser => SessionAuditRules.Transitions.Contains(value),
        ActionField when journal == SessionAuditRules.Ticket => SessionAuditRules.Mutations.Contains(value),
        OutcomeField when journal is not null => value == SessionAuditRules.Committed,
        ActionField => AuditRules.Actions.Contains(value),
        OutcomeField => AuditRules.Outcomes.Contains(value),
        Start or End or Cursor or PageSize => true,
        _ => false
    };

    /// <summary>Require UTC whole seconds without offsets or unspecified time zones.</summary>
    private static bool Time(string? text, out long? seconds)
    {
        seconds = null;
        if (text is null)
        {
            return true;
        }
        if (!DateTimeOffset.TryParseExact(text, UtcFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var result))
        {
            return false;
        }
        seconds = result.ToUnixTimeSeconds();
        return true;
    }

    /// <summary>Validate a bounded half-open range before converting timestamps or doing arithmetic.</summary>
    internal static bool Window(long from, long until) => from >= 0 && from < until &&
        until <= DateTimeOffset.MaxValue.ToUnixTimeSeconds() && until - from <= TimeSpan.FromDays(MaxDays).TotalSeconds;

    /// <summary>Use a checksum to detect mixed searches. Reauthorize each request separately, including arbitrary positions.</summary>
    internal string Position(long from, long until, long last, Guid id)
    {
        var key = FormattableString.Invariant($"{from}.{until}.{last}.{id:N}");
        var binding = FormattableString.Invariant($"{key}|{Actor}|{Target}|{Action}|{Outcome}|{Size}");
        if (Journal is not null)
        {
            binding += JournalSeparator + Journal;
        }
        return key + Separator + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(binding)));
    }

    /// <summary>Seek on native ticks for session records and Unix seconds for platform records.</summary>
    internal long Boundary(long seconds) => Journal is null ? seconds : DateTimeOffset.FromUnixTimeSeconds(seconds).UtcTicks;

    /// <summary>Keep the original window even when the initial range was implicit.</summary>
    internal AuditQuery? Continue(string text)
    {
        if (text.Split(Separator) is not [var start, var end, var instant, var key, _] ||
            !long.TryParse(start, NumberStyles.None, CultureInfo.InvariantCulture, out var from) ||
            !long.TryParse(end, NumberStyles.None, CultureInfo.InvariantCulture, out var until) ||
            !long.TryParse(instant, NumberStyles.None, CultureInfo.InvariantCulture, out var last) ||
            !Guid.TryParseExact(key, Compact, out var id) || !Window(from, until) || last < Boundary(from) || last >= Boundary(until) ||
            From.HasValue && (From != from || Until != until) || text != Position(from, until, last, id))
        {
            return null;
        }
        return this with
        {
            From = from,
            Until = until,
            Last = last,
            Id = id
        };
    }
}
