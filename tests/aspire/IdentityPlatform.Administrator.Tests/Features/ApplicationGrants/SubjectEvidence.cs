using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;

/// <summary>Drive the public review and command through independent issuer hosts before any cleanup can run.</summary>
internal static class SubjectEvidence
{
    private const string Route = "/api/v1/subject-revocations", Browser = "/bff" + Route, User = "?user=";
    private const string Proof = "/bff/api/v1/authorizations/antiforgery/token", Field = "requestToken";
    private const string Reason = "account-request", Changed = "security-review", Queued = "queued", Done = "succeeded";
    private const int Both = 2;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Prove previously usable tokens for two clients are denied at both warm issuers from the exact admission commit.</summary>
    internal static async Task DenyAsync(ManagedCacheTestContext test, ManagedCacheTestContext other, string first, string second,
        HttpClient peer, GrantBatchCommitObservation commit)
    {
        var http = test.Http;
        var review = await ReviewAsync(http);
        Assert.Equal(Both, review.GrantCount);
        Assert.Null(review.Job);
        var key = Guid.NewGuid().ToString();
        var input = new SubjectRevocation(review.Subject, review.Version, Reason, true, null);
        await SubmitAsync(http, input, key, HttpStatusCode.BadRequest, browser: true, proof: false);
        await SubmitAsync(http, input with
        {
            Confirmed = false
        }, key, HttpStatusCode.BadRequest);
        await ConsentCommitObservation.CheckAsync(other, first, peer, true);
        await ConsentCommitObservation.CheckAsync(test, second, peer, true);
        var job = (await SubmitAsync(http, input, key, HttpStatusCode.Accepted, browser: true))!;
        await ConsentCommitObservation.CheckAsync(other, first, peer, false);
        await ConsentCommitObservation.CheckAsync(test, second, peer, false);
        commit.RequireAdmission();
        Assert.Equal(Queued, job.State);
        Assert.Equal(Both, job.Total);
        Assert.Equal(0, job.Processed);
        await SubmitAsync(http, input with
        {
            Reason = Changed
        }, key, HttpStatusCode.Conflict);
        await SubmitAsync(http, input, Guid.NewGuid().ToString(), HttpStatusCode.Conflict);
        Assert.Equal(job.Id, (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!.Id);
        Assert.True(await BatchAsync(http, job.Id));
        Assert.False(await BatchAsync(http, job.Id));
        var completed = await http.Browser.GetFromJsonAsync<SubjectReview>(job.StatusUrl, Token);
        Assert.Equal(Done, completed!.Job!.State);
        Assert.Equal(Both, completed.Job.Processed);
        Assert.Equal(0, completed.GrantCount);
        Assert.Equal(Done, (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!.State);
    }

    /// <summary>Verify a separate sign-in grant and an active refresh family are denied before the worker starts.</summary>
    internal static async Task OfflineAsync(ManagedCacheTestContext test, string access, Func<Task> requireDenied)
    {
        var http = test.Http;
        var review = await ReviewAsync(http);
        Assert.Equal(Both, review.GrantCount);
        var input = new SubjectRevocation(review.Subject, review.Version, Reason, true, null);
        var accepted = await SubmitAsync(http, input, Guid.NewGuid().ToString(), HttpStatusCode.Accepted);
        using var response = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(response);
        await requireDenied();
        Assert.True(await BatchAsync(http, accepted!.Id));
        var after = await ReviewAsync(http);
        Assert.Equal(Done, after.Job!.State);
        Assert.Equal(0, after.GrantCount);
        await requireDenied();
    }

    /// <summary>Read by exact user ID independently of any displayed grant page.</summary>
    internal static async Task<SubjectReview> ReviewAsync(ApplicationHttpFixture http) =>
        (await http.Browser.GetFromJsonAsync<SubjectReview>(Browser + User + Uri.EscapeDataString(http.Environment.Issuer.Account.ActorId), Token))!;

    /// <summary>Use the same live application service composition as the actual worker.</summary>
    internal static Task<bool> BatchAsync(ApplicationHttpFixture http, Guid id) =>
        SubjectBatch.ExecuteAsync(http.Environment.Api!.Services.GetRequiredService<IServiceScopeFactory>(), id, http.Environment.Issuer.Account.Journey.Clock, Token);

    /// <summary>Assert both the independent HTTP status and the returned local status link.</summary>
    internal static async Task<SubjectProgress?> SubmitAsync(ApplicationHttpFixture http, SubjectRevocation input, string key,
        HttpStatusCode expected, bool browser = false, bool proof = true)
    {
        var csrf = browser && proof ? (await http.Browser.GetFromJsonAsync<JsonObject>(Proof, Token))![Field]!.GetValue<string>() : null;
        using var response = await http.CatalogueAsync(HttpMethod.Post, browser ? Browser : Route, JsonSerializer.Serialize(input, JsonSerializerOptions.Web),
            direct: !browser, csrf: csrf, key: key);
        Assert.Equal(expected, response.StatusCode);
        if (expected != HttpStatusCode.Accepted)
        {
            return null;
        }
        var review = await response.Content.ReadFromJsonAsync<SubjectReview>(Token);
        Assert.Equal(input.Subject, review!.Subject);
        var job = Assert.IsType<SubjectProgress>(review.Job);
        Assert.Equal(SubjectProgress.Link(job.Id, browser), job.StatusUrl);
        return job;
    }
}
