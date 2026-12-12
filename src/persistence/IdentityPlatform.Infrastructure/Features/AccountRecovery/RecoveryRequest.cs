using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Binds one pending user action to a credentialed ordinary account, its exact mailbox and its credential generation.</summary>
internal sealed class RecoveryRequest
{
    internal const int DigestSize = 32;
    internal const int BindingLength = DigestSize * 2;
    internal const int LifetimeSeconds = 900;
    internal const int MaximumDeliveries = 4;
    public required string UserId
    {
        get; init;
    }
    public Guid Id
    {
        get; set;
    }
    public required string Binding
    {
        get; set;
    }
    public bool SelfService
    {
        get; set;
    }
    public bool ConfirmAddress
    {
        get; set;
    }
    public long ExpiresAt
    {
        get; set;
    }
    public long NextAttemptAt
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }
    public string? Verifier
    {
        get; set;
    }
    public bool Delivered
    {
        get; set;
    }
    public bool Consumed
    {
        get; set;
    }
    public Guid Revision
    {
        get; set;
    }

    /// <summary>Captures the exact confirmed mailbox and credential generation without persisting a second email or password hash.</summary>
    internal static string? Bind(PlatformUser user, bool confirmAddress)
    {
        if (!user.IsEnabled || user.EmailConfirmed == confirmAddress || string.IsNullOrWhiteSpace(user.Email) ||
            string.IsNullOrEmpty(user.SecurityStamp) || string.IsNullOrEmpty(user.PasswordHash))
        {
            return null;
        }
        var input = JsonSerializer.SerializeToUtf8Bytes(new
        {
            user.Id,
            user.Email,
            user.SecurityStamp,
            confirmAddress
        });
        return Convert.ToHexString(SHA256.HashData(input));
    }

    /// <summary>Rechecks purpose and destination at dispatch and before the native credential change.</summary>
    internal async Task<bool> MatchesAsync(PlatformDbContext db, PlatformUser user, SelfServiceResetPolicy? policy, CancellationToken token)
    {
        if (UserId != user.Id)
        {
            return false;
        }
        return SelfService
            ? !ConfirmAddress && policy is not null && Binding == policy.Bind(user, this) &&
              await SelfServiceResetPolicy.EligibleAsync(db, user, token)
            : Binding == Bind(user, ConfirmAddress);
    }

    /// <summary>Starts a new generation only after the caller has serialized admission and verified the native account.</summary>
    internal void Begin(string binding, bool confirmAddress, long now, bool selfService = false)
    {
        Id = Guid.NewGuid();
        Binding = binding;
        SelfService = selfService;
        ConfirmAddress = confirmAddress;
        ExpiresAt = checked(now + LifetimeSeconds);
        NextAttemptAt = now;
        Attempts = 0;
        Delivered = false;
        Consumed = false;
        Verifier = null;
        Revision = Guid.NewGuid();
    }

    /// <summary>Verifies a canonical random mail credential in constant time against the digest committed before sending.</summary>
    internal bool Accepts(string proof)
    {
        const int EncodedSize = 43;
        if (proof.Length != EncodedSize || Verifier is not { Length: BindingLength })
        {
            return false;
        }
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(proof);
            return bytes.Length == DigestSize && WebEncoders.Base64UrlEncode(bytes) == proof &&
                CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Verifier), SHA256.HashData(bytes));
        }
        catch (FormatException) { return false; }
    }
}
