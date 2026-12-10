using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Interrupts native cleanup and changes its acting operator through a separately authenticated browser session.</summary>
internal static class DeletionWorkerEvidence
{
    private const string StateField = "state", ProofSuffix = "/antiforgery/token";
    private const string GuidFormat = "N", RequestToken = "requestToken", Origin = "Origin", Csrf = "X-CSRF-TOKEN";
    private const int MaximumBatches = 30;

    /// <summary>Checks a bounded committed first batch, current authority loss and resumption with the other operator's fresh proof.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture test, string id, string job, AccountEditorAuditFault fault)
    {
        var actor = test.Environment.Issuer.Account;
        using var successor = await SpecialistMember.CreateAsync(test, GrantCases.Platform);
        await BatchAsync(test, job);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var unfinished = await db.Set<OpenIddictEntityFrameworkCoreToken>().CountAsync(row => row.Subject == id && row.Status == Statuses.Valid, token);
        Assert.InRange(unfinished, 1, DeletionStorage.Backlog - 1);
        await GrantState.SetMembershipsAsync(actor, GrantCases.Auditor);
        await BatchAsync(test, job);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(id) + DeletionWire.Job), HttpStatusCode.Forbidden);
        var path = DeletionWire.Path(id, direct: false) + DeletionWire.Job;
        await ResumeAsync(test, successor, id, job, path);
        await GrantState.SetMembershipsAsync(actor, GrantCases.Platform);
        await DeletionWire.StatusAsync(test, id, job, DeletionWire.Pending);
        await CompleteAsync(test, id, job, fault);
        var events = await db.Set<SecurityAuditIntent>().Where(row => row.TargetId == id && row.CorrelationId == Guid.ParseExact(job, GuidFormat))
            .Select(row => new { row.Event, row.ActorId }).ToArrayAsync(token);
        Assert.Equal(actor.ActorId, Assert.Single(events, row => row.Event == DeletionWire.AcceptedEvent).ActorId);
        Assert.Equal(successor.Id, Assert.Single(events, row => row.Event == DeletionWire.ResumedEvent).ActorId);
        Assert.Equal(successor.Id, Assert.Single(events, row => row.Event == DeletionWire.CompletedEvent).ActorId);
    }

    /// <summary>Uses the second operator's own cookie, CSRF token, status URL and version to resume the same job.</summary>
    private static async Task ResumeAsync(ApplicationHttpFixture test, SpecialistMember successor, string id, string job, string path)
    {
        var token = TestContext.Current.CancellationToken;
        using var review = await successor.Browser.GetAsync(path, token);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        using var json = JsonDocument.Parse(await review.Content.ReadAsByteArrayAsync(token));
        Assert.Equal(DeletionWire.Paused, json.RootElement.GetProperty(StateField).GetString());
        using var proof = await successor.Browser.GetAsync(UserDirectoryData.BrowserCollection + DeletionWire.Review + ProofSuffix, token);
        Assert.Equal(HttpStatusCode.OK, proof.StatusCode);
        using var body = JsonDocument.Parse(await proof.Content.ReadAsByteArrayAsync(token));
        using var request = new HttpRequestMessage(HttpMethod.Post, path + DeletionWire.Resume);
        request.Headers.Add(Origin, test.Environment.Profile.ClientUri.GetLeftPart(UriPartial.Authority));
        request.Headers.Add(Csrf, body.RootElement.GetProperty(RequestToken).GetString());
        request.Headers.IfMatch.Add(review.Headers.ETag!);
        using var resumed = await successor.Browser.SendAsync(request, token);
        Assert.Equal(job, await DeletionWire.ReceiptAsync(test, resumed, id, direct: false, await successor.AccessExpiryAsync(test)));
    }

    /// <summary>Forces completion audit rollback, observes the preserved profile and then runs independently owned batches to completion.</summary>
    private static async Task CompleteAsync(ApplicationHttpFixture test, string id, string job, AccountEditorAuditFault fault)
    {
        var before = fault.Fired;
        fault.ArmedEvent = DeletionWire.CompletedEvent;
        for (var attempt = 0; attempt < MaximumBatches && fault.Fired == before; attempt++)
        {
            try
            {
                await BatchAsync(test, job);
            }
            catch (Exception) when (fault.Fired > before) { }
        }
        Assert.Equal(before + 1, fault.Fired);
        await DeletionWire.StatusAsync(test, id, job, DeletionWire.Pending);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.True(await db.Users.AnyAsync(row => row.Id == id, TestContext.Current.CancellationToken));
        fault.ArmedEvent = null;
        await Task.WhenAll(BatchAsync(test, job), BatchAsync(test, job));
        await DeletionWire.StatusAsync(test, id, job, DeletionWire.Completed);
    }

    /// <summary>Executes a single production batch with a fresh owned transaction independently of the authenticated browser.</summary>
    private static Task<bool> BatchAsync(ApplicationHttpFixture test, string job) =>
        AccountDeletionProcessor.ExecuteAsync(test.Environment.Api!.Services.GetRequiredService<IServiceScopeFactory>(), Guid.ParseExact(job, GuidFormat),
            test.Environment.Issuer.Account.Journey.Clock, TestContext.Current.CancellationToken);
}
