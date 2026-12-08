using System.Security.Cryptography;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using Microsoft.AspNetCore.DataProtection;

namespace IdentityPlatform.AuthServer.Features.Accounts.RolePermissions;

/// <summary>Binds the rendered issuer form to one pending command and the native session that reviewed it.</summary>
internal sealed class RolePermissionReview(IDataProtectionProvider protection)
{
    private const string Purpose = "IdentityPlatform.AuthServer.RolePermissionReview.v1";
    private const int MaximumLength = 512;
    private readonly IDataProtector protector = protection.CreateProtector(Purpose);

    /// <summary>Protects the digest of the immutable command locator and current native account and session.</summary>
    internal string Issue(string handle, JourneySessionCandidate session) => protector.Protect(Binding(handle, session));

    /// <summary>Rejects edited locators, foreign sessions and malformed receipts before any credential reaches the transaction.</summary>
    internal bool Matches(string value, string handle, JourneySessionCandidate session)
    {
        if (value.Length > MaximumLength)
        {
            return false;
        }
        try
        {
            return protector.Unprotect(value) == Binding(handle, session);
        }
        catch (Exception error) when (error is CryptographicException or FormatException) { return false; }
    }

    /// <summary>Includes the exact original issuer subject and session in a length-unambiguous digest.</summary>
    private static string Binding(string handle, JourneySessionCandidate session) => FactorBinding.Digest(new { handle, session.UserId, session.SessionId });
}
