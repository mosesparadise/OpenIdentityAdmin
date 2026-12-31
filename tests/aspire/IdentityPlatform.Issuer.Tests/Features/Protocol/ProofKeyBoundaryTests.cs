using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Issuer.Tests.Features.Protocol;

/// <summary>Checks the RFC 7636 upper bound through the real issuer exchange.</summary>
[Collection("issuer")]
public sealed class ProofKeyBoundaryTests(IssuerFixture fixture)
{
    private const int MaximumVerifierLength = 128;
    private const string ChallengeParameter = "code_challenge";
    private const string BypassMarker = "Critical decision bypass: pkce-maximum.";
    private const string ErrorProperty = "error";
    private const string InvalidGrant = "invalid_grant";
    private const string AccessToken = "access_token";
    private const string IdentityToken = "id_token";
    private const string RefreshToken = "refresh_token";
    private const string UnexpectedError = "Expected a denied code exchange.";

    /// <summary>Rejects the first excess byte even when the S256 challenge matches the complete verifier.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    [Trait("CriticalDecision", "pkce-maximum")]
    public async Task Given_MatchingChallenge_When_VerifierExceedsMaximum_Then_NoTokensAreIssued(string provider)
    {
        var environment = await fixture.GetAsync(provider);
        using var browser = IssuerEnvironment.CreateBrowserClient();
        var verifier = new string('~', MaximumVerifierLength + 1);
        var prepared = environment.RelyingParty.Prepare();
        prepared.QueryOverrides[ChallengeParameter] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var flow = await environment.AuthorizeAsync(browser, prepared: prepared);
        using var response = await environment.RelyingParty.ExchangeAsync(flow.Code, verifier, cancellationToken: TestContext.Current.CancellationToken);

        await CriticalDecisionAssertions.DeniedTokensAsync(response,
            async tokens => string.IsNullOrEmpty(await environment.RelyingParty.ValidateAsync(tokens, flow, TestContext.Current.CancellationToken)),
            BypassMarker);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(body.RootElement.TryGetProperty(ErrorProperty, out var error) &&
            error.ValueKind == JsonValueKind.String && error.ValueEquals(InvalidGrant), UnexpectedError);
        Assert.False(body.RootElement.TryGetProperty(AccessToken, out _));
        Assert.False(body.RootElement.TryGetProperty(IdentityToken, out _));
        Assert.False(body.RootElement.TryGetProperty(RefreshToken, out _));
    }
}
