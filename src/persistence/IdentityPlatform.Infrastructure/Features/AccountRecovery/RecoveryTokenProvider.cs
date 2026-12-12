using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Lets native Identity validate the exact mail proof only inside its original redemption transaction.</summary>
internal sealed class RecoveryTokenProvider(PlatformDbContext database, TimeProvider clock, NativeOperation operation, SelfServiceResetPolicy? policy = null) : IUserTwoFactorTokenProvider<PlatformUser>
{
    internal const string Name = "OrdinaryAccountRecovery";
    private const string IdFormat = "N";
    private const char Separator = '.';
    private const int IdLength = 32, ProofLength = 43;

    /// <summary>Extracts a single canonical request identifier and proof from the privately posted code.</summary>
    internal static bool TryRead(string? code, out Guid id, out string proof)
    {
        id = Guid.Empty;
        proof = string.Empty;
        if (code is null || code.Length != IdLength + ProofLength + 1 || code[IdLength] != Separator ||
            !Guid.TryParseExact(code.AsSpan(0, IdLength), IdFormat, out id) || !code.AsSpan(0, IdLength).SequenceEqual(id.ToString(IdFormat)))
        {
            return false;
        }
        proof = code[(IdLength + 1)..];
        return true;
    }

    /// <summary>Checks a freshly persisted subject, mailbox binding and original deadline before the native password update.</summary>
    public async Task<bool> ValidateAsync(string purpose, string token, UserManager<PlatformUser> manager, PlatformUser user)
    {
        var confirmAddress = purpose == UserManager<PlatformUser>.ConfirmEmailTokenPurpose;
        if ((!confirmAddress && purpose != UserManager<PlatformUser>.ResetPasswordTokenPurpose) || database.Database.CurrentTransaction is null ||
            !TryRead(token, out var id, out var proof))
        {
            return false;
        }
        var cancellation = operation.Token;
        operation.RequireContext(database, cancellation);
        var current = await database.Set<RecoveryRequest>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.UserId == user.Id, cancellation);
        return current is not null && current.UserId == user.Id && current.ConfirmAddress == confirmAddress && !current.Consumed &&
            current.ExpiresAt > clock.GetUtcNow().ToUnixTimeSeconds() && current.Accepts(proof) &&
            await current.MatchesAsync(database, user, policy, cancellation);
    }

    /// <summary>Only the delivery worker can issue the original mail proof.</summary>
    public Task<string> GenerateAsync(string purpose, UserManager<PlatformUser> manager, PlatformUser user) => throw new NotSupportedException();

    /// <summary>The recovery provider is restricted to account password reset.</summary>
    public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<PlatformUser> manager, PlatformUser user) => Task.FromResult(false);
}
