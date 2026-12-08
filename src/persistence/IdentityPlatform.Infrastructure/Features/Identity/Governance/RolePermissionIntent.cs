using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Governance;

/// <summary>One pending API-owned decision. Its opaque locator never supplies issuer confirmation authority.</summary>
internal sealed class RolePermissionIntent
{
    internal const int HandleLength = 32, SubjectLength = 450, PayloadLength = 16_384;
    public string Handle { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public long CreatedAt
    {
        get; set;
    }
    public long ExpiresAt
    {
        get; set;
    }

    /// <summary>Applies the same bounded storage and lookup model on both database providers.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        var row = builder.Entity<RolePermissionIntent>();
        row.HasKey(value => value.Handle);
        row.Property(value => value.Handle).HasMaxLength(HandleLength).IsUnicode(false);
        row.Property(value => value.ActorId).HasMaxLength(SubjectLength);
        row.Property(value => value.Payload).HasMaxLength(PayloadLength);
        row.HasIndex(value => value.ActorId);
        row.HasIndex(value => value.ExpiresAt);
        var audit = builder.Entity<RolePermissionAuditDetail>();
        audit.HasKey(value => value.AuditId);
        audit.Property(value => value.Permission).HasMaxLength(RolePermissionAuditDetail.PermissionLength).IsUnicode(false);
        audit.HasOne<SecurityAuditIntent>().WithOne().HasForeignKey<RolePermissionAuditDetail>(value => value.AuditId).OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>Requires the same immutable record and original deadline regardless of database collation or EF tracking.</summary>
    internal bool Matches(RolePermissionIntent? row) => row is not null && row.Handle == Handle && row.ActorId == ActorId &&
        row.Payload == Payload && row.CreatedAt == CreatedAt && row.ExpiresAt == ExpiresAt;

    /// <summary>Accepts only the original active interval and rejects clock rollback and expiry equality.</summary>
    internal void RequireTime(long now)
    {
        if (CreatedAt <= 0 || ExpiresAt <= CreatedAt || ExpiresAt - CreatedAt > RolePermissionIntents.LifetimeSeconds)
        {
            throw new FactorUnavailableException();
        }
        if (now < CreatedAt || now >= ExpiresAt)
        {
            throw new RolePermissionOriginRejected();
        }
    }
}

/// <summary>Retains only authenticated identities and fixed callback metadata from the original management bearer.</summary>
internal sealed record RolePermissionOrigin(string ActorId, string SessionId, string TokenId, string AuthorizationId, string Callback);

/// <summary>Stores the bounded immutable selection and native authority observed under the original management locks.</summary>
internal sealed record RolePermissionCommand(RolePermissionOrigin Origin, string RoleId, string RoleName, string Permission, bool Add,
    GovernanceVersions Versions, string NativeBinding)
{
    /// <summary>Rebuilds only a single grant operation from the stored selection.</summary>
    internal GovernanceRequest Request() => GovernanceRequest.Create(Add ? GovernanceAction.AddGrant : GovernanceAction.RemoveGrant,
        Versions, roleId: RoleId, permission: Permission) ?? throw new FactorUnavailableException();
}

/// <summary>Projects only the stored choice and original expiration to the issuer's human confirmation form.</summary>
internal sealed record RolePermissionSelection(string RoleName, string Permission, bool Add, long ExpiresAt);

/// <summary>Retains the exact code-owned permission and revision associated with a committed grant audit.</summary>
internal sealed class RolePermissionAuditDetail
{
    internal const int PermissionLength = 100;
    public Guid AuditId
    {
        get; set;
    }
    public string Permission { get; set; } = string.Empty;
    public long ReviewedAuthorityRevision
    {
        get; set;
    }
}

/// <summary>Indicates loss of a known original authorization before commit, distinct from an indeterminate native store failure.</summary>
internal sealed class RolePermissionOriginRejected : Exception;
