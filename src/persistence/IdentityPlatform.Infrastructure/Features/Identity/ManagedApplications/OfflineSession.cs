using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Independent authority for one offline approval. No plaintext credential, browser proof or contact details survive here.</summary>
internal sealed class OfflineSession
{
    internal const long Duration = 8 * 60 * 60;
    public required string SelectorDigest
    {
        get; init;
    }
    public required string ApplicationId
    {
        get; init;
    }
    public required string UserId
    {
        get; init;
    }
    public required string Proof
    {
        get; init;
    }
    public required string Policy
    {
        get; init;
    }
    public required Guid CorrelationId
    {
        get; init;
    }
    public required long PasswordVerifiedAt
    {
        get; init;
    }
    public required long AuthenticatedAt
    {
        get; init;
    }
    public required long ExpiresAt
    {
        get; init;
    }
    public required long ObservedAt
    {
        get; set;
    }
    public required string Ceiling
    {
        get; set;
    }
    public string? AuthorizationId
    {
        get; set;
    }
    public string? TokenId
    {
        get; set;
    }
    public long Revision
    {
        get; set;
    }
    public bool Blocked
    {
        get; set;
    }

    /// <summary>Limit approval to the original MFA window and the reviewed credential lifetime.</summary>
    internal static long Deadline(long mfa, long credential) => Math.Min(checked(mfa + Duration), credential);

    /// <summary>Keep family identifiers distinct across providers, independently of login cleanup and native pruning.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<OfflineSession>();
        row.HasKey(value => value.SelectorDigest);
        FactorSchema.Text(row, nameof(SelectorDigest), FactorSchema.DigestLength, dialect);
        FactorSchema.Text(row, nameof(UserId), FactorSchema.UserLength, dialect);
        FactorSchema.Text(row, nameof(ApplicationId), ApplicationProjection.IdentifierLength, dialect);
        FactorSchema.Text(row, nameof(AuthorizationId), ApplicationProjection.IdentifierLength, dialect);
        FactorSchema.Text(row, nameof(TokenId), ApplicationProjection.IdentifierLength, dialect);
        row.Property(value => value.Revision).IsConcurrencyToken();
        row.HasIndex(value => value.AuthorizationId).IsUnique();
        row.HasIndex(value => new { value.UserId, value.ExpiresAt });
        row.ToTable(nameof(OfflineSession));
    }
}
