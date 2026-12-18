using System.Data.Common;
using System.Net;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Remove the live platform grant after the session database has returned a reader.</summary>
internal sealed class SessionAuditProbe : DbCommandInterceptor
{
    private const string Table = "AdminSessionAudit", Query = AuditContractJourney.Browser + "?journal=ticket";
    private Func<Task>? revoke;
    private int reads;

    /// <summary>Observe only the isolated BFF store of this test.</summary>
    internal void Configure(IServiceCollection services) =>
        services.AddDbContext<AdminSessionDbContext>((_, options) => options.AddInterceptors(this));

    /// <summary>Count real ticket journal reads and withdraw the grant once, on the first authorized query.</summary>
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains(Table, StringComparison.Ordinal) && revoke is { } remove)
        {
            if (Interlocked.Increment(ref reads) == 1)
            {
                await remove();
            }
        }
        return result;
    }

    /// <summary>Missing either live check would publish a result or allow a second unauthorized journal read.</summary>
    internal async Task RequireRevocationAsync(Func<Task> grant, Func<Task> remove, ApplicationHttpFixture test)
    {
        await grant();
        revoke = remove;
        var token = TestContext.Current.CancellationToken;
        using var lost = await test.Browser.GetAsync(Query, token);
        Assert.Equal(HttpStatusCode.Forbidden, lost.StatusCode);
        using var denied = await test.Browser.GetAsync(Query, token);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(1, reads);
        revoke = null;
        await grant();
    }
}
