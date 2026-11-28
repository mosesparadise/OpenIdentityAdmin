using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.Host.Tests.Features.ManagedApplications;

/// <summary>Checks that signed machine requests select exactly their original client at the native extraction boundary.</summary>
public sealed class ManagedAssertionTransportTests
{
    private const string Client = "service-key-example";
    private const string OtherClient = "other-service-example";
    private const string Scope = "orders.read";
    private const string NonAsciiProof = "synthetic-π";
    private const string WrongScopeCase = "Scope";
    private const string TokenPath = "/connect/token";
    private const string Proof = "synthetic-compact-value";
    private const string Origin = "https://service.example.test";
    private const string FormMediaType = "application/x-www-form-urlencoded";
    private const int MaximumProofLength = 8192;

    /// <summary>Only an exact backchannel request retains a receipt for the selected client after OpenIddict extraction.</summary>
    [Theory]
    [InlineData(SignedForm.Valid, true)]
    [InlineData(SignedForm.MaximumProof, true)]
    [InlineData(SignedForm.Origin, false)]
    [InlineData(SignedForm.MissingScope, false)]
    [InlineData(SignedForm.ScopeAlias, false)]
    [InlineData(SignedForm.RepeatedScope, false)]
    [InlineData(SignedForm.InteractiveGrant, false)]
    [InlineData(SignedForm.WrongAssertionType, false)]
    [InlineData(SignedForm.EmptyProof, false)]
    [InlineData(SignedForm.OversizeProof, false)]
    [InlineData(SignedForm.NonAsciiProof, false)]
    [InlineData(SignedForm.IdentityScope, false)]
    public async Task Given_SignedMachineForm_When_NativeTransportRuns_Then_OnlyCompleteBackchannelInputBindsClient(SignedForm variant, bool accepted)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = TokenPath;
        http.Request.ContentType = FormMediaType;
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = TokenPath;
        if (variant == SignedForm.Origin)
        {
            http.Request.Headers.Origin = Origin;
        }
        using var form = new FormUrlEncodedContent(Fields(variant));
        using var body = new MemoryStream(await form.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        http.Request.Body = body;
        http.Request.ContentLength = body.Length;
        var transaction = new OpenIddictServerTransaction { EndpointType = OpenIddictServerEndpointType.Token };
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(http.Request);
        var context = new OpenIddictServerEvents.ProcessRequestContext(transaction);
        Assert.True(await NativeTokenTransport.TryHandleAsync(context));
        Assert.Equal(!accepted, context.IsRejected);
        Assert.Equal(accepted ? null : OpenIddictConstants.Errors.InvalidRequest, context.Error);
        Assert.Equal(accepted, ManagedAssertionTransport.Matches(transaction, Client));
        Assert.False(ManagedAssertionTransport.Matches(transaction, OtherClient));
        Assert.False(NativeTokenTransport.Matches(transaction, Client));
    }

    /// <summary>Starts with one expected value per signed machine form field, varying one transport contract per case.</summary>
    private static List<KeyValuePair<string, string>> Fields(SignedForm variant)
    {
        var proof = variant switch
        {
            SignedForm.EmptyProof => string.Empty,
            SignedForm.MaximumProof => new string('a', MaximumProofLength),
            SignedForm.OversizeProof => new string('a', MaximumProofLength + 1),
            SignedForm.NonAsciiProof => NonAsciiProof,
            _ => Proof
        };
        List<KeyValuePair<string, string>> fields =
        [
            new(OpenIddictConstants.Parameters.ClientId, Client),
            new(OpenIddictConstants.Parameters.GrantType, variant == SignedForm.InteractiveGrant ?
                OpenIddictConstants.GrantTypes.AuthorizationCode : OpenIddictConstants.GrantTypes.ClientCredentials),
            new(OpenIddictConstants.Parameters.ClientAssertionType, variant == SignedForm.WrongAssertionType ?
                OtherClient : OpenIddictConstants.ClientAssertionTypes.JwtBearer),
            new(OpenIddictConstants.Parameters.ClientAssertion, proof)
        ];
        if (variant != SignedForm.MissingScope)
        {
            fields.Add(new(variant == SignedForm.ScopeAlias ? WrongScopeCase : OpenIddictConstants.Parameters.Scope,
                variant == SignedForm.IdentityScope ? OpenIddictConstants.Scopes.Email : Scope));
        }
        if (variant == SignedForm.RepeatedScope)
        {
            fields.Add(new(OpenIddictConstants.Parameters.Scope, Scope));
        }
        return fields;
    }
}

/// <summary>Names independent properties of the signed machine form at its original HTTP boundary.</summary>
public enum SignedForm
{
    Valid, MaximumProof, Origin, MissingScope, ScopeAlias, RepeatedScope, InteractiveGrant, WrongAssertionType,
    EmptyProof, OversizeProof, NonAsciiProof, IdentityScope
}
