using System.Globalization;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Core.Features.Access;

/// <summary>Parses bounded, exact filters and a public time boundary with an offset only among equal timestamps.</summary>
internal sealed record AccessQuery(string? Subject, string? Client, string? Status, DateTime? From, DateTime? Until,
    int Size, DateTime? Boundary, int Skip, string Query)
{
    internal const string User = "user", Application = "application", State = "status", Start = "from", End = "until",
        PageSize = "pageSize", Cursor = "cursor";
    internal const int Days = 31, MaximumOffset = 100000, MaximumField = 256;
    private const string Open = "open", Closed = "ended", Expired = "expired";
    internal const int SubjectLength = UserDirectoryRules.IdLength;
    private const string Pattern = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>Accepts paired UTC boundaries and single values only. Sessions have no downstream client binding.</summary>
    internal static AccessQuery? Parse(string route, IEnumerable<KeyValuePair<string, string[]>> fields)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, items) in fields)
        {
            if (name is not (User or Application or State or Start or End or PageSize or Cursor) ||
                route == AccessRoutes.Sessions && name == Application || items is not [var value] ||
                value != value.Trim() || route == AccessRoutes.Sessions && name == State && value is not (Open or Closed or Expired or AccessRoutes.Revoked) ||
                !ApplicationEditorRules.IsText(value, name == User ? SubjectLength : MaximumField) || !values.TryAdd(name, value))
            {
                return null;
            }
        }
        var size = ApplicationListQuery.DefaultSize;
        if (values.TryGetValue(PageSize, out var raw) && (!Number(raw, out size) || size is < 1 or > ApplicationListQuery.MaximumSize) ||
            !Time(values.GetValueOrDefault(Start), out var from) || !Time(values.GetValueOrDefault(End), out var until) ||
            from.HasValue != until.HasValue || from >= until || until - from > TimeSpan.FromDays(Days) ||
            !Continuation(values.GetValueOrDefault(Cursor), out var boundary, out var skip))
        {
            return null;
        }
        var query = string.Join('&', values.Select(field => field.Key + '=' + Uri.EscapeDataString(field.Value)));
        return query.Length > ApplicationProjection.MaximumQueryCharacters ? null :
            new(values.GetValueOrDefault(User), values.GetValueOrDefault(Application), values.GetValueOrDefault(State),
                from, until, size, boundary, skip, query);
    }

    /// <summary>Rejects impossible dates, offsets and noncanonical numbers without echoing input.</summary>
    internal static bool Continuation(string? raw, out DateTime? boundary, out int skip)
    {
        boundary = null;
        skip = 0;
        if (raw is null)
        {
            return true;
        }
        if (raw.Split('.') is not [var instant, var count] ||
            !long.TryParse(instant, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.UnixEpoch.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Number(count, out skip) || skip is < 1 or > MaximumOffset)
        {
            return false;
        }
        boundary = new DateTime(ticks, DateTimeKind.Utc);
        return true;
    }

    /// <summary>Requires a whole UTC second, inclusive at the start and exclusive at the end.</summary>
    private static bool Time(string? value, out DateTime? time)
    {
        time = null;
        if (value is null)
        {
            return true;
        }
        if (!DateTime.TryParseExact(value, Pattern, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed) || parsed < DateTime.UnixEpoch)
        {
            return false;
        }
        time = parsed;
        return true;
    }

    /// <summary>Allows only invariant unsigned decimal input.</summary>
    private static bool Number(string value, out int result) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) && result.ToString(CultureInfo.InvariantCulture) == value;
}
