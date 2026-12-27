using System.Data.Common;
using System.Net;
using System.Text;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Distinguish competing issuer and management commands in the native lock graph using fixed SQL comments.</summary>
internal sealed class CapacityRace(string source) : DbCommandInterceptor
{
    private const string First = "CapacityPrimary", Second = "CapacityPeer", Reader = "CapacityRead";
    private const string Governance = "AdministratorGovernance";
    private static readonly CompositeFormat Format = CompositeFormat.Parse("/*{0}*/ ");
    private static readonly CompositeFormat Pattern = CompositeFormat.Parse("%{0}%AdministratorGovernance%");

    /// <summary>Activate the isolated offline profile and mark the original issuer.</summary>
    internal static void Primary(IServiceCollection services) => Register(services, First);

    /// <summary>Use a distinct marker for the independent issuer sharing the same canonical authority.</summary>
    internal static void Peer(IServiceCollection services) => Register(services, Second);

    /// <summary>Keep authenticated API requests distinguishable from either token request.</summary>
    internal static void Api(IServiceCollection services) => Register(services, Reader);

    /// <summary>Scope each observer to a single host without changing transaction order, isolation or deadlines.</summary>
    private static void Register(IServiceCollection services, string name)
    {
        if (name != Reader)
        {
            ManagedOfflineTests.Enable(services);
        }
        services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(new CapacityRace(name)));
    }

    /// <summary>Label just the existing governance lock command. No parameter values or request data enter the label.</summary>
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains(Governance, StringComparison.Ordinal))
        {
            command.CommandText = string.Format(System.Globalization.CultureInfo.InvariantCulture, Format, source) + command.CommandText;
        }
        return ValueTask.FromResult(result);
    }

    /// <summary>Release only after observing all three sources behind this exact blocker. Always join both requests.</summary>
    internal static async Task<HttpResponseMessage[]> CompeteAsync(ManagedCacheTestContext test,
        Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await new CeremonyLocks(db).AcquireAsync(new(true, false, [], []), token);
        var blocker = await DatabaseWaiters.IdentifyAsync(db, token);
        var lease = test.Http.Environment.Issuer.Account.Journey.Lease;
        return await ManagedCacheRaceTests.ReleaseAndJoinAsync(transaction, () =>
            Task.WhenAll(new[] { First, Second, Reader }.Select(name => DatabaseWaiters.ObserveAsync(lease, blocker,
                string.Format(System.Globalization.CultureInfo.InvariantCulture, Pattern, name), 1))), first(), second());
    }

    /// <summary>Require actual replay rejection and at most one success. A capacity denial cannot prove replay protection.</summary>
    internal static async Task<HttpResponseMessage?> ResultAsync(HttpResponseMessage[] responses)
    {
        Assert.Contains(HttpStatusCode.BadRequest, responses.Select(result => result.StatusCode));
        foreach (var denied in responses.Where(result => result.StatusCode != HttpStatusCode.OK))
        {
            if (denied.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                await ManagedCacheTestContext.UnavailableAsync(denied);
            }
            else
            {
                await ManagedTokenEvidence.ErrorAsync(denied, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
            }
        }
        return responses.SingleOrDefault(result => result.StatusCode == HttpStatusCode.OK);
    }
}
