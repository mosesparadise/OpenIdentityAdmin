using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Stable identities for the five checks. A changed lifetime reason is still the same issue.</summary>
internal enum ConfigurationRule
{
    Redirect = 1, Pkce, Scope, Expiry, Lifetime
}

/// <summary>Retain one bounded summary per affected managed application and versioned rule across corrections and recurrences.</summary>
internal sealed class ConfigurationIssue
{
    internal const int CurrentVersion = DashboardRules.Version;
    private const int ReasonLength = 32;
    private const string State = "CK_ConfigurationIssue_State";
    private const string Valid = """
        "Rule" BETWEEN 1 AND 5 AND "Version" = 1 AND "Occurrences" > 0 AND
        "FirstSeenAt" >= 0 AND "OpenedAt" >= "FirstSeenAt" AND "LastSeenAt" >= "OpenedAt" AND
        ("ResolvedAt" IS NULL OR "ResolvedAt" >= "LastSeenAt")
        """;
    public string ApplicationId { get; private set; } = string.Empty;
    public ConfigurationRule Rule
    {
        get; private set;
    }
    public int Version
    {
        get; private set;
    }
    public string Reason { get; private set; } = string.Empty;
    public long FirstSeenAt
    {
        get; private set;
    }
    public long OpenedAt
    {
        get; private set;
    }
    public long LastSeenAt
    {
        get; private set;
    }
    public long? ResolvedAt
    {
        get; private set;
    }
    public long Occurrences
    {
        get; private set;
    }

    /// <summary>Use the application policy's ordinal identifier semantics on both engines.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<ConfigurationIssue>();
        row.ToTable(nameof(ConfigurationIssue), table => table.HasCheckConstraint(State, dialect.Identifiers(Valid)));
        row.HasKey(value => new { value.ApplicationId, value.Rule });
        row.Property(value => value.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength).UseCollation(dialect.IdentityOrdinalCollation);
        row.Property(value => value.Reason).HasMaxLength(ReasonLength);
    }

    /// <summary>Reject unknown reasons before reconciling any existing record.</summary>
    internal static ConfigurationRule Identify(string reason) => reason switch
    {
        RegistrationCheck.RedirectRule => ConfigurationRule.Redirect,
        RegistrationCheck.PkceRule => ConfigurationRule.Pkce,
        RegistrationCheck.ScopeRule => ConfigurationRule.Scope,
        RegistrationCheck.ExpiryRule => ConfigurationRule.Expiry,
        LifetimeCheck.Excessive or LifetimeCheck.Invalid => ConfigurationRule.Lifetime,
        _ => throw new InvalidDataException()
    };

    /// <summary>Only a first observation or recurrence starts a new episode.</summary>
    internal static ConfigurationIssue Open(string id, string reason, long now) => new()
    {
        ApplicationId = id,
        Rule = Identify(reason),
        Version = CurrentVersion,
        Reason = reason,
        FirstSeenAt = now,
        OpenedAt = now,
        LastSeenAt = now,
        Occurrences = 1
    };

    /// <summary>A completed evaluation may close an open issue once. Never advance a resolution on repeated clean observations.</summary>
    internal void Observe(string? reason, long now)
    {
        if (Version != CurrentVersion || Rule != Identify(Reason) || now < (ResolvedAt ?? LastSeenAt))
        {
            throw new InvalidDataException();
        }
        if (reason is null)
        {
            ResolvedAt ??= now;
            return;
        }
        if (Identify(reason) != Rule)
        {
            throw new InvalidDataException();
        }
        if (ResolvedAt.HasValue)
        {
            OpenedAt = now;
            Occurrences = checked(Occurrences + 1);
            ResolvedAt = null;
        }
        LastSeenAt = now;
        Reason = reason;
    }
}
