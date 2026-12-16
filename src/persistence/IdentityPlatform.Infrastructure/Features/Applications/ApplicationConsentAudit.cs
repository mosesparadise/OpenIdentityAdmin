using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Preserves the approved population digest and finite reason without retaining account lists or authentication material in audit.</summary>
internal sealed class ApplicationConsentAudit
{
    private const int DigestLength = 64;
    public Guid AuditId
    {
        get; init;
    }
    public long Revision
    {
        get; init;
    }
    public ApplicationLifecycleReason Reason
    {
        get; init;
    }
    public string Digest { get; init; } = string.Empty;

    /// <summary>Binds the non-secret decision witness to its owning immutable audit event.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        ConsentSuspension.Configure(builder);
        var row = builder.Entity<ApplicationConsentAudit>();
        row.HasKey(value => value.AuditId);
        row.Property(value => value.Digest).HasMaxLength(DigestLength);
        row.HasOne<SecurityAuditIntent>().WithOne().HasForeignKey<ApplicationConsentAudit>(value => value.AuditId).OnDelete(DeleteBehavior.Cascade);
        row.ToTable(nameof(ApplicationConsentAudit));
    }
}

/// <summary>Freezes the approved registration and verified subject bindings independently of remembered user grants.</summary>
internal sealed record ConsentDecision(Guid AuditId, long RegistrationRevision, long CredentialRevision, string Registration, ApprovedAccount[] Accounts, long ApprovedAtRevision = 0, bool Offline = false);

/// <summary>Retains only the immutable account ID and a digest of the exact enrollment, authentication and factor generations.</summary>
internal sealed record ApprovedAccount(string Id, string Binding);
