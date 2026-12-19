using System.Data;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>One opaque management record identifier and the fixed rule codes that currently apply to it.</summary>
internal sealed record ConfigurationFinding(string ApplicationId, string[] Rules);

/// <summary>One bounded point-in-time result. Every page is evaluated independently on the owning Platform store.</summary>
internal sealed record ConfigurationReport(long ObservedAt, int Page, int Examined, bool HasMore, ConfigurationFinding[] Findings)
{
    internal const int PageSize = 16, MaximumPage = 65535;
    private const int Callbacks = RegistrationCheck.CallbackLimit + 1, Metadata = RegistrationCheck.MetadataLimit + 1;
    private const string IdentifierFormat = "D";

    /// <summary>Obtain a consistent local view without writes. An orphan, aliased key or failed dependency read prevents a partial report.</summary>
    internal static async Task<ConfigurationReport> ReadAsync(PlatformDbContext db, int page, TimeProvider clock, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, MaximumPage);
        token.ThrowIfCancellationRequested();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var window = await db.Set<ApplicationPolicy>().AsNoTracking().Where(row => !row.Retired)
            .OrderBy(row => row.ApplicationId).Skip(page * PageSize).Take(PageSize + 1).ToArrayAsync(token);
        var policies = window.Take(PageSize).ToArray();
        if (now < 0 || page == MaximumPage && window.Length > PageSize)
        {
            throw new InvalidDataException();
        }
        var findings = await EvaluateAsync(db, policies, now, token);
        await transaction.RollbackAsync(token);
        return new(now, page, policies.Length, window.Length > PageSize, findings.Where(finding => finding.Rules.Length > 0).ToArray());
    }

    /// <summary>Generated keys have one canonical representation. Do not copy arbitrary identifiers to reports or persisted schedules.</summary>
    internal static void RequireIdentifier(string id)
    {
        if (!Guid.TryParseExact(id, IdentifierFormat, out var key) || key == Guid.Empty || id != key.ToString())
        {
            throw new InvalidDataException();
        }
    }

    /// <summary>Managed registrations have native GUID identifiers. Never reflect untrusted substitute keys into operator output.</summary>
    internal static async Task<ConfigurationFinding[]> EvaluateAsync(PlatformDbContext db, ApplicationPolicy[] policies, long now, CancellationToken token)
    {
        if (policies.Length == 0)
        {
            return [];
        }
        var ids = policies.Select(policy => policy.ApplicationId).ToArray();
        foreach (var id in ids)
        {
            RequireIdentifier(id);
        }
        var rows = await Rows(db, ids, db.GetDatabaseProvider().Model.SessionOrdinalCollation).ToDictionaryAsync(row => row.Id, StringComparer.Ordinal, token);
        var checks = policies.Select(policy => new RegistrationCheck(policy, rows[policy.ApplicationId], now)).ToArray();
        var scopes = await EligibleScopes.ReadAsync(db, checks, token);
        return checks.Select((check, index) => new ConfigurationFinding(ids[index], check.Evaluate(scopes))).ToArray();
    }

    /// <summary>Exclude system identities and bound all variable metadata in SQL with a one-character overflow probe.</summary>
    private static IQueryable<RegistrationMetadata> Rows(PlatformDbContext db, string[] ids, string ordinal) =>
        db.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().Where(row => ids.Contains(row.Id!) &&
            !db.Set<PilotManifest>().Any(pilot =>
                EF.Functions.Collate(pilot.ApplicationId, ordinal) == EF.Functions.Collate(row.Id!, ordinal)) &&
            !db.Set<AdministratorProtocolProfile>().Any(admin =>
                EF.Functions.Collate(admin.ApplicationId, ordinal) == EF.Functions.Collate(row.Id!, ordinal)))
            .Select(row => new RegistrationMetadata(row.Id!, row.ClientId,
                row.RedirectUris == null ? null : row.RedirectUris.Substring(0, Callbacks),
                row.PostLogoutRedirectUris == null ? null : row.PostLogoutRedirectUris.Substring(0, Callbacks),
                row.Requirements == null ? null : row.Requirements.Substring(0, Metadata),
                row.Permissions == null ? null : row.Permissions.Substring(0, Metadata),
                row.Settings == null ? null : row.Settings.Substring(0, Metadata)));
}
