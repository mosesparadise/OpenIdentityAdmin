using System.Text;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Admin.Api.Features.ConfigurationHealth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Require exact framing before storage and fail closed before exposing observations.</summary>
public sealed class DashboardHttpTests
{
    private const string Path = "/api/v1/configuration-health", Scheme = "https";

    /// <summary>Separate invalid input from missing bearer credentials without disclosing resource existence.</summary>
    [Theory]
    [InlineData("?state=unknown", 400)]
    [InlineData("?state=open&state=open", 400)]
    [InlineData("?state=open", 401)]
    public async Task Given_UnauthenticatedRead_When_QueryIsParsed_Then_ReturnFiniteProblem(string query, int status)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = Scheme;
        context.Request.Path = Path;
        context.Request.QueryString = new(query);
        await ConfigurationEndpoint.ReadAsync(context);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }

    /// <summary>Keep every negative result outside the commit path with a finite status.</summary>
    [Fact]
    public void Given_IncompleteEvaluation_When_ConsideringCommit_Then_RejectEveryUnstagedResult()
    {
        EvaluationOperation.RequireStaged(EvaluationOutcome.Staged);
        Assert.Equal(409, Assert.Throws<ApplicationHttpRejected>(() => EvaluationOperation.RequireStaged(EvaluationOutcome.Busy)).Status);
        Assert.Equal(412, Assert.Throws<ApplicationHttpRejected>(() => EvaluationOperation.RequireStaged(EvaluationOutcome.Stale)).Status);
        Assert.Equal(404, Assert.Throws<ApplicationHttpRejected>(() => EvaluationOperation.RequireStaged(EvaluationOutcome.Unavailable)).Status);
    }

    /// <summary>Reject missing or malformed preconditions and unconfirmed or extended payloads before bearer processing.</summary>
    [Theory]
    [InlineData(null, true, 428)]
    [InlineData("*", true, 412)]
    [InlineData("exact", false, 400)]
    [InlineData("exact", true, 401)]
    public async Task Given_ConditionalCheck_When_FramingChanges_Then_RequireExactConfirmation(string? tag, bool confirmed, int status)
    {
        const string id = "63c6bc70-f79e-47d0-b581-75189c143365", exact = "exact", json = "application/json";
        const string yes = """{"confirmed":true}""", no = """{"confirmed":false}""";
        await using var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Post;
        context.Request.Scheme = Scheme;
        context.Request.Path = EvaluationRequest.Path(id, false);
        context.Request.ContentType = json;
        context.Request.Headers.IfMatch = tag == exact ? new EvaluationRequest(id, Guid.Empty).Version : tag;
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(confirmed ? yes : no));
        await EvaluationEndpoint.EvaluateAsync(context, id);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }

    /// <summary>Prevent cross-application replay of the initial revision and reject caller-supplied evaluation logic.</summary>
    [Fact]
    public void Given_InitialObservation_When_ReusedForAnotherTarget_Then_RejectTheTagAndCustomFields()
    {
        const string id = "63c6bc70-f79e-47d0-b581-75189c143365", other = "63c6bc70-f79e-47d0-b581-75189c143366";
        const string extended = """{"confirmed":true,"rule":"custom"}""", duplicate = """{"confirmed":false,"confirmed":true}""";
        var command = new EvaluationRequest(id, Guid.Empty);
        Assert.Null(EvaluationRequest.Parse(other, command.Version));
        Assert.Equal(command, EvaluationRequest.Parse(id, command.Version));
        Assert.Throws<System.Text.Json.JsonException>(() => EvaluationRequest.RequireConfirmation(Encoding.UTF8.GetBytes(extended)));
        Assert.Throws<InvalidDataException>(() => EvaluationRequest.RequireConfirmation(Encoding.UTF8.GetBytes(duplicate)));
    }
}
