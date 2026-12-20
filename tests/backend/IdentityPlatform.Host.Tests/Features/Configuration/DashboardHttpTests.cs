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
}
