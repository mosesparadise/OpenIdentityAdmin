using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Withdraws the real BFF session in its separate store while the authenticated API acceptance is outstanding.</summary>
internal sealed class DeletionResponseWitness : SaveChangesInterceptor
{
    private const string JobId = "jobId";
    private Func<CancellationToken, Task>? revoke;

    /// <summary>Requires the API to commit exactly once while the browser receives a safe unauthorized response and no receipt.</summary>
    internal async Task RequireAsync(ApplicationHttpFixture test, string id)
    {
        var tag = await DeletionWire.ReviewAsync(test, id, DeletionLifecycle.Owner, true);
        var proof = await AccountEditorWire.ProofAsync(test, DeletionWire.Review);
        revoke = async token =>
        {
            await using var scope = test.Environment.Client.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
            var now = test.Now.UtcTicks;
            var changed = await db.Set<AdminSessionTicket>().Where(ticket => ticket.SourceSession == test.SourceSession && ticket.RevokedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(ticket => ticket.RevokedAt, now).SetProperty(ticket => ticket.Revision, ticket => ticket.Revision + 1), token);
            Assert.Equal(1, changed);
        };
        using var denied = await DeletionWire.DeleteAsync(test, id, tag, direct: false, proof);
        await UserDirectoryHttpTests.RequireProblemAsync(denied, HttpStatusCode.Unauthorized);
        Assert.Null(denied.Headers.Location);
        Assert.Null(denied.Headers.ETag);
        Assert.Null(revoke);
        using var current = await test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(id) + DeletionWire.Job);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        using var body = JsonDocument.Parse(await current.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        using var replay = await DeletionWire.DeleteAsync(test, id, tag);
        Assert.Equal(body.RootElement.GetProperty(JobId).GetString(), await DeletionWire.ReceiptAsync(test, replay, id));
    }

    /// <summary>Places the session withdrawal after initial BFF authorization and token forwarding and before API response publication.</summary>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (revoke is not null && eventData.Context!.ChangeTracker.Entries<SecurityAuditIntent>().Any(entry =>
            entry.State == EntityState.Added && entry.Entity.Event == DeletionWire.AcceptedEvent))
        {
            var action = Interlocked.Exchange(ref revoke, null);
            if (action is not null)
            {
                await action(cancellationToken);
            }
        }
        return result;
    }
}
