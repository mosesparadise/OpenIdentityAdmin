using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Users;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Exercises native HTTP deletion admission and the public subject-bound job projection with ordinary synthetic identifiers.</summary>
public sealed class AccountDeletionEndpointTests
{
    private const string Subject = "sample account", Other = "another.account";
    private const string Path = "/api/v1/users/sample%20account", Review = "/deletion", Job = "/deletion-job", Resume = "/resume";
    private const string GuidText = "0123456789abcdef0123456789abcdef", ZeroGuid = "00000000000000000000000000000000";
    private const string ReceiptPath = "/bff/api/v1/users/sample%20account/deletion-job", Foreign = "https://example.test";
    private const string Wildcard = "*", Weak = "W/", MediaType = "application/json", Replay = "Idempotency-Key", Value = "extra", Separator = "/";
    private const string Status = "status", NoStore = "no-store", SeparatorAlias = "..";
    private static readonly string Tag = UserProfileVersion.Create(Subject, GuidText);
    private static readonly DateTimeOffset Expiry = DateTimeOffset.UnixEpoch.AddMinutes(1);

    /// <summary>Requires a single strong precondition on each write before unauthenticated requests reach the native bearer gate.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_AConditionalDeletionAction_When_ThePreconditionIsValidated_Then_OnlyOneStrongVersionReachesAuthentication(bool resume)
    {
        var path = Path + (resume ? Job + Resume : string.Empty);
        var method = resume ? HttpMethods.Post : HttpMethods.Delete;
        Func<HttpContext, Task> invoke = http => AccountDeletionEndpoint.WriteAsync(http, Subject, resume);
        await RequireAsync(method, path, invoke, _ => { }, StatusCodes.Status428PreconditionRequired);
        foreach (var value in new[] { Wildcard, Weak + Tag })
        {
            await RequireAsync(method, path, invoke, http => http.Request.Headers.IfMatch = value, StatusCodes.Status412PreconditionFailed);
        }
        await RequireAsync(method, path, invoke, http => http.Request.Headers.IfMatch = new[] { Tag, Tag }, StatusCodes.Status412PreconditionFailed);
        await RequireAsync(method, path, invoke, http => http.Request.Headers.IfMatch = Tag, StatusCodes.Status401Unauthorized);
        await RequireAsync(method, path, invoke, http => http.Request.ContentType = MediaType, StatusCodes.Status400BadRequest);
        await RequireAsync(method, path, invoke, http => http.Request.Headers[Replay] = Value, StatusCodes.Status400BadRequest);
        await RequireAsync(method, path, invoke, http => http.Request.Body = new MemoryStream([1]), StatusCodes.Status400BadRequest);
    }

    /// <summary>Rejects conditional reads, aliases and cross-origin transport framing before locating a profile or revealing a job.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_ADeletionObservation_When_TheExactBodylessGetIsAdmitted_Then_NoUnauthenticatedTargetIsDisclosed(bool job)
    {
        var path = Path + (job ? Job : Review);
        Func<HttpContext, Task> invoke = http => AccountDeletionEndpoint.ReadAsync(http, Subject, job);
        await RequireAsync(HttpMethods.Get, path, invoke, _ => { }, StatusCodes.Status401Unauthorized);
        await RequireAsync(HttpMethods.Get, path, invoke, http => http.Request.Headers.IfMatch = Tag, StatusCodes.Status400BadRequest);
        await RequireAsync(HttpMethods.Get, path, invoke, http => http.Features.Get<IHttpRequestFeature>()!.RawTarget = path + Separator, StatusCodes.Status400BadRequest);
        await RequireAsync(HttpMethods.Get, path, invoke, http => http.Request.Scheme = Uri.UriSchemeHttp, StatusCodes.Status400BadRequest);
        await RequireAsync(HttpMethods.Post, path, invoke, _ => { }, StatusCodes.Status400BadRequest);
        await RequireAsync(HttpMethods.Get, path, http => AccountDeletionEndpoint.ReadAsync(http, SeparatorAlias, job), _ => { }, StatusCodes.Status400BadRequest);
    }

    /// <summary>A pending receipt cannot redirect a reader or mix status across subjects, API surfaces, job IDs or clocks.</summary>
    [Fact]
    public void Given_DeletionJobData_When_ValidatingAReceiptOrStatus_Then_OnlyTheCanonicalSubjectAndFiniteStateAreAccepted()
    {
        var receipt = new AccountDeletionReceipt(GuidText, ReceiptPath, Expiry);
        Assert.True(receipt.IsValid(Subject, browser: true));
        Assert.False(receipt.IsValid(Subject, browser: false));
        Assert.False(receipt.IsValid(Other, browser: true));
        Assert.False((receipt with
        {
            StatusUrl = Foreign + ReceiptPath
        }).IsValid(Subject, browser: true));
        Assert.Throws<ArgumentException>(() => AccountDeletionRules.StatusPath(SeparatorAlias, browser: false));
        var view = new AccountDeletionStatus(GuidText, Subject, AccountDeletionRules.Pending, Expiry);
        foreach (var state in new[] { AccountDeletionRules.Pending, AccountDeletionRules.Completed, AccountDeletionRules.InterventionRequired })
        {
            Assert.True((view with
            {
                State = state
            }).IsValid(Subject));
        }
        Assert.False((view with
        {
            State = Value
        }).IsValid(Subject));
        Assert.False((view with
        {
            JobId = ZeroGuid
        }).IsValid(Subject));
        Assert.False((view with
        {
            JobId = GuidText.ToUpperInvariant()
        }).IsValid(Subject));
        Assert.False((view with
        {
            ExpiresAt = DateTimeOffset.UnixEpoch
        }).IsValid(Subject));
        Assert.False((view with
        {
            ExpiresAt = Expiry.ToOffset(TimeSpan.FromHours(1))
        }).IsValid(Subject));
        Assert.False(view.IsValid(Other));
    }

    /// <summary>Invokes the real handler with an exact HTTPS native target and verifies a sanitized non-cacheable Problem Details response.</summary>
    private static async Task RequireAsync(string method, string path, Func<HttpContext, Task> invoke, Action<HttpContext> arrange, int expected)
    {
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().AddSingleton(TimeProvider.System).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Method = method;
        http.Request.Path = PathString.FromUriComponent(path);
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = path;
        await using var output = new MemoryStream();
        http.Response.Body = output;
        arrange(http);
        await invoke(http);
        Assert.Equal(expected, http.Response.StatusCode);
        Assert.Equal(NoStore, http.Response.Headers.CacheControl);
        Assert.Equal(0, http.Response.Headers.ETag.Count);
        Assert.Equal(0, http.Response.Headers.Location.Count);
        using var json = JsonDocument.Parse(output.ToArray());
        Assert.Equal(expected, json.RootElement.GetProperty(Status).GetInt32());
    }
}
