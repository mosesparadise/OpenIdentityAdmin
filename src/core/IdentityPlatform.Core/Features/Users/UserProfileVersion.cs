using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Binds the exact native subject and concurrency stamp to a single strong editor precondition.</summary>
/// <example><code>bool canonical = UserProfileVersion.IsCanonical(response.Headers.ETag);</code></example>
public static class UserProfileVersion
{
    private static readonly SearchValues<char> LowerHex = SearchValues.Create("0123456789abcdef");
    private const int DigestLength = 64;
    private const int QuotedLength = DigestLength + 2;

    /// <summary>Hashes unambiguous subject and stamp fields without returning either native stamp to the caller.</summary>
    /// <example><code>var version = UserProfileVersion.Create(user.Id, user.ConcurrencyStamp);</code></example>
    public static string Create(string subject, string? concurrencyStamp)
    {
        if (!UserProfileRules.IsId(subject) || string.IsNullOrEmpty(concurrencyStamp))
        {
            throw new InvalidDataException();
        }
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(subject, '\0', concurrencyStamp)));
        return string.Concat('"', Convert.ToHexStringLower(digest), '"');
    }

    /// <summary>Accepts exactly one quoted lowercase SHA-256 digest.</summary>
    /// <example><code>bool usable = UserProfileVersion.IsCanonical(ifMatch);</code></example>
    public static bool IsCanonical(string? value) => value is { Length: QuotedLength } && value[0] == '"' && value[^1] == '"' &&
        value.AsSpan(1, DigestLength).IndexOfAnyExcept(LowerHex) < 0;
}
