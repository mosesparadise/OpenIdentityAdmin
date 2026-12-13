using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>One ordinary owner's protected native factor generation and bounded replay history.</summary>
internal sealed class OrdinaryMaterial
{
    public required string Owner
    {
        get; init;
    }
    public required string Seed
    {
        get; init;
    }
    public Guid Generation { get; init; } = Guid.NewGuid();
    public OrdinaryPasskey? Passkey
    {
        get; set;
    }
    public Guid? Pending
    {
        get; set;
    }
    public List<string> Verifiers { get; set; } = [];
    public Dictionary<string, long> Accepted { get; init; } = [];
    public long LastAccepted
    {
        get; set;
    }

    /// <summary>Records only codes accepted by the native authenticator. Its validity window uses system UTC.</summary>
    internal async Task<bool> VerifyAsync(UserManager<PlatformUser> manager, PlatformUser user, FactorAccess access, string code, CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (code.Length != AdministratorPolicy.CodeDigits || code.Any(value => value is < '0' or > '9') || now < LastAccepted)
        {
            return false;
        }
        foreach (var prior in Accepted.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray())
        {
            Accepted.Remove(prior);
        }
        using var selected = access.SelectOrdinary(this, token);
        if (Accepted.Count >= AdministratorPolicy.ReplayEntries || Accepted.ContainsKey(code) ||
            !await manager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            return false;
        }
        LastAccepted = now;
        Accepted.Add(code, checked(now + AdministratorPolicy.ReplaySeconds));
        return true;
    }

    /// <summary>Stores only domain-separated verifiers of the native manager's high-entropy codes.</summary>
    internal Task ReplaceAsync(IEnumerable<string> codes)
    {
        var values = codes.Take(RecoveryVerifier.Count + 1).ToList();
        if (values.Distinct(StringComparer.Ordinal).Count() != RecoveryVerifier.Count || values.Count != RecoveryVerifier.Count ||
            values.Any(code => !RecoveryVerifier.IsCanonical(code)))
        {
            throw new FactorUnavailableException();
        }
        Verifiers = values.Select(Digest).ToList();
        return Task.CompletedTask;
    }

    /// <summary>Consumes one verifier under the account lock. The caller persists it with replacement and audit.</summary>
    internal Task<bool> RedeemAsync(string code) => Task.FromResult(RecoveryVerifier.IsCanonical(code) && Verifiers.Remove(Digest(code)));

    /// <summary>Separates ordinary backup codes from administrator material and from other owners and generations.</summary>
    private string Digest(string code)
    {
        const string Domain = "IdentityPlatform.OrdinaryRecovery.v1";
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Domain,
            Owner,
            Generation,
            code
        })));
    }
}

/// <summary>Uses a private provider excluded from generic token access. Native user deletion cascades to this one encrypted row.</summary>
internal sealed class OrdinaryVault(IDataProtectionProvider ring, FactorProtectionOptions options)
{
    private const string WithPasskey = "passkey.v1.";
    private const string Provider = "[IdentityPlatform.Ordinary]", Name = "Authenticator", Purpose = "IdentityPlatform.OrdinaryFactor.v1";

    /// <summary>Detects mismatched native flags even in flows which must not have access to factor secrets.</summary>
    internal static Task<bool> ExistsAsync(PlatformDbContext db, string subject, CancellationToken token) =>
        Rows(db, subject).AnyAsync(token);

    /// <summary>Restricts selection to a single owner and a provider name that the generic Identity store rejects.</summary>
    private static IQueryable<IdentityUserToken<string>> Rows(PlatformDbContext db, string subject) =>
        db.Set<IdentityUserToken<string>>().Where(row => row.UserId == subject && row.LoginProvider == Provider && row.Name == Name);

    /// <summary>Opens only the exact user's authenticated envelope with this issuer's keys.</summary>
    internal async Task<OrdinaryMaterial?> ReadAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var row = await Rows(db, subject).AsNoTracking().SingleOrDefaultAsync(token);
        if (row is null)
        {
            return null;
        }
        if (row.UserId != subject || row.LoginProvider != Provider || row.Name != Name || row.Value is null)
        {
            throw new FactorUnavailableException();
        }
        try
        {
            var extended = row.Value.StartsWith(WithPasskey, StringComparison.Ordinal);
            var payload = extended ? row.Value[WithPasskey.Length..] : row.Value;
            var state = JsonSerializer.Deserialize<OrdinaryMaterial>(Protector(subject).Unprotect(payload));
            return state?.Owner == subject && extended == (state.Passkey is not null) && state.Generation != Guid.Empty && !string.IsNullOrEmpty(state.Seed)
                ? state : throw new FactorUnavailableException();
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Writes under the existing transaction and checks persisted ciphertext independently before the caller commits.</summary>
    internal async Task SaveAsync(PlatformDbContext db, OrdinaryMaterial state, CancellationToken token)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new FactorUnavailableException();
        }
        var rows = Rows(db, state.Owner);
        var row = await rows.SingleOrDefaultAsync(token);
        if (row is null)
        {
            row = new IdentityUserToken<string> { UserId = state.Owner, LoginProvider = Provider, Name = Name };
            db.Add(row);
        }
        if (row.UserId != state.Owner || row.Name != Name || row.LoginProvider != Provider)
        {
            throw new FactorUnavailableException();
        }
        var value = Protector(state.Owner).Protect(JsonSerializer.Serialize(state));
        // Older issuers must fail closed instead of dropping the passkey binding on an ordinary TOTP save.
        if (state.Passkey is not null)
        {
            value = WithPasskey + value;
        }
        row.Value = value;
        await db.SaveChangesAsync(token);
        if (await rows.AsNoTracking().Select(saved => saved.Value).SingleAsync(token) != value)
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Separates the issuer and exact case-sensitive subject from every other protection purpose.</summary>
    private IDataProtector Protector(string subject) => ring.CreateProtector(Purpose, options.Issuer.AbsoluteUri,
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(subject))));
}
