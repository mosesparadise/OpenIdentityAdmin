using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Restricts public recovery to its canonical issuer, named account and exclusive confirmed recipient.</summary>
internal sealed class SelfServiceResetPolicy
{
    internal const string Enabled = "SelfServiceReset:Enabled", Key = "SelfServiceReset:Key";
    internal const string Start = "/account/forgot-password", Finish = "/account/reset-password";
    private const string Invalid = "Self-service reset requires ordinary recovery, mail delivery and a dedicated key.";
    private const int KeyBytes = 32;
    private readonly byte[] bindingKey;
    private readonly byte[] recipientKey;
    private readonly byte[] subjectKey;

    /// <summary>Derives independent purpose keys using the configured HTTPS authority only.</summary>
    internal SelfServiceResetPolicy(Uri? issuer, string? secret, ReadOnlySpan<byte> recoveryKey = default, string? registrationKey = null)
    {
        const string Binding = "reset/proof/v1/", Recipient = "reset/recipient/v1/", Subject = "reset/subject/v1/";
        Span<byte> key = stackalloc byte[KeyBytes];
        Span<byte> other = stackalloc byte[KeyBytes];
        if (issuer is null || issuer.Scheme != Uri.UriSchemeHttps ||
            !Convert.TryFromBase64String(secret ?? string.Empty, key, out var length) || length != KeyBytes ||
            key.IndexOfAnyExcept((byte)0) < 0 || CryptographicOperations.FixedTimeEquals(key, recoveryKey) ||
            (registrationKey is not null && Convert.TryFromBase64String(registrationKey, other, out var count) &&
                count == KeyBytes && CryptographicOperations.FixedTimeEquals(key, other)))
        {
            throw new InvalidOperationException(Invalid);
        }
        bindingKey = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(Binding + issuer.AbsoluteUri));
        recipientKey = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(Recipient + issuer.AbsoluteUri));
        subjectKey = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(Subject + issuer.AbsoluteUri));
        CryptographicOperations.ZeroMemory(key);
        CryptographicOperations.ZeroMemory(other);
    }

    /// <summary>Requires explicit activation and rejects key reuse wherever the other secrets are available.</summary>
    internal static SelfServiceResetPolicy? Read(IConfiguration config, Uri? issuer, ReadOnlySpan<byte> recoveryKey = default) =>
        config.GetValue<bool>(Enabled) ? new(issuer, config[Key], recoveryKey, config[RegistrationProtection.Key]) : null;

    /// <summary>Prevents a second issue for either identifier without retaining a readable mailbox.</summary>
    internal ResetCooldown Reserve(PlatformUser user, long expiresAt) => new()
    {
        Subject = Convert.ToHexString(HMACSHA256.HashData(subjectKey, Encoding.UTF8.GetBytes(user.Id))),
        Recipient = Convert.ToHexString(HMACSHA256.HashData(recipientKey, Encoding.UTF8.GetBytes(user.NormalizedEmail!))),
        ExpiresAt = expiresAt
    };

    /// <summary>Authenticates the immutable generation, original deadline, address, name, subject and native credential stamp.</summary>
    internal string Bind(PlatformUser user, RecoveryRequest request) =>
        Convert.ToHexString(HMACSHA256.HashData(bindingKey, JsonSerializer.SerializeToUtf8Bytes(new
        {
            Request = request.Id,
            request.ExpiresAt,
            user.Id,
            user.UserName,
            user.Email,
            user.SecurityStamp
        })));

    /// <summary>Excludes every other address holder and all protected subjects, independently of password lockout time.</summary>
    internal static async Task<bool> EligibleAsync(PlatformDbContext db, PlatformUser user, CancellationToken token)
    {
        if (!user.LockoutEnabled || user.TwoFactorEnabled || string.IsNullOrEmpty(user.UserName) ||
            string.IsNullOrEmpty(user.NormalizedEmail) || RecoveryRequest.Bind(user, confirmAddress: false) is null ||
            await ClosedAccountSubject.ExistsAsync(db, user.Id, token) || await OrdinaryVault.ExistsAsync(db, user.Id, token) ||
            await db.Users.AnyAsync(row => row.Id != user.Id && row.NormalizedEmail == user.NormalizedEmail, token))
        {
            return false;
        }
        try
        {
            await DeletionTarget.RequireUnprotectedAsync(db, string.Empty, user.Id, token);
            return true;
        }
        catch (UserProfileRejected) { return false; }
    }
}
