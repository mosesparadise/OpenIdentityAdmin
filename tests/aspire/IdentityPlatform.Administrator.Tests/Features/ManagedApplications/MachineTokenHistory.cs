using System.Runtime.CompilerServices;
using IdentityPlatform.Administrator.Tests.Features.Bootstrap;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Fill only a synthetic machine registration on the disposable provider lease. Never create a redeemable fixture.</summary>
internal static class MachineTokenHistory
{
    private const int Limit = 110_000, Batch = 25_000;
    private const string Issued = "machine-token-issued";
    private const string Insert = """
        INSERT INTO platform."OpenIddictTokens"
          ("Id","ApplicationId","Type","Status","CreationDate","ExpirationDate")
        SELECT
        """;
    private const string Values = ",{0},{1},{2},{3},{4} FROM GENERATE_SERIES(1,{5})";
    private const string PostgreSqlId = "CAST(gen_random_uuid() AS text)";
    private const string SqlServerId = "CONVERT(nvarchar(36),NEWID())";

    /// <summary>Use the real client grant for the last free slot and require a closed response on overflow.</summary>
    internal static async Task RequireBoundaryAsync(ManagedCacheTestContext machine)
    {
        await ManagedConsentTest.SeedAsync(machine, machine: true);
        var token = TestContext.Current.CancellationToken;
        await SeedAsync(machine, token);
        var client = machine.Http.IssuerClient;
        using var last = await MachineClientProtocol.TokenAsync(client, machine.ClientIdentifier, ManagedConsentTest.ApiScope, machine.Secret, token);
        await MachineClientProtocol.RequireAccessAsync(client, last, machine.Id);
        var committed = await RequireRetainedAsync(machine, 0);
        using var denied = await MachineClientProtocol.TokenAsync(client, machine.ClientIdentifier, ManagedConsentTest.ApiScope, machine.Secret, token);
        await ManagedCacheTestContext.UnavailableAsync(denied);
        var unchanged = await RequireRetainedAsync(machine, 0);
        Assert.True(committed == unchanged);
    }

    /// <summary>Insert bounded batches of expired, revoked access metadata without a payload, reference or authorization.</summary>
    private static async Task SeedAsync(ManagedCacheTestContext machine, CancellationToken token)
    {
        await using var scope = machine.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var identifier = db.Database.IsNpgsql() ? PostgreSqlId : SqlServerId;
        var sql = Insert + Environment.NewLine + identifier + Values;
        var created = DateTimeOffset.FromUnixTimeSeconds(CapacityJournal.End).UtcDateTime;
        for (var offset = 0; offset < Limit - 1; offset += Batch)
        {
            var count = Math.Min(Batch, Limit - 1 - offset);
            var statement = FormattableStringFactory.Create(sql, machine.Id, OpenIddictConstants.TokenTypeIdentifiers.AccessToken,
                OpenIddictConstants.Statuses.Revoked, created, created.AddMinutes(1), count);
            Assert.Equal(count, await db.Database.ExecuteSqlAsync(statement, token));
        }
    }

    /// <summary>Verify one usable token and one atomic audit intent against committed state without fetching history.</summary>
    internal static async Task<(string? Token, Guid Audit)> RequireRetainedAsync(ManagedCacheTestContext machine, int additional)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = machine.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rows = db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Application!.Id == machine.Id);
        Assert.Equal(Limit + additional, await rows.CountAsync(token));
        Assert.Equal(Limit - 1, await rows.CountAsync(row => row.Status == OpenIddictConstants.Statuses.Revoked &&
            row.Payload == null && row.ReferenceId == null && row.Authorization == null, token));
        var valid = await rows.Where(row => row.Status == OpenIddictConstants.Statuses.Valid).Select(row => row.Id).SingleAsync(token);
        var audit = await db.Set<SecurityAuditIntent>().Where(row => row.Event == Issued && row.ActorId == machine.Id &&
            row.TargetId == machine.Id).Select(row => row.Id).SingleAsync(token);
        Assert.False(string.IsNullOrEmpty(valid));
        Assert.NotEqual(Guid.Empty, audit);
        return (valid, audit);
    }
}
