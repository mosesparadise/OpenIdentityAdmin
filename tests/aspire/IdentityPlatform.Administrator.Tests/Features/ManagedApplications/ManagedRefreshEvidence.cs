using System.Net;
using System.Text.Json;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Checks the current code-only managed web profile against public metadata, native errors and independently observed grants.</summary>
internal static class ManagedRefreshEvidence
{
    private const string Discovery = "/.well-known/openid-configuration";
    private const string Grants = "grant_types_supported";
    private const string Scopes = "scopes_supported";
    private const string OfflineRequest = "openid offline_access";

    /// <summary>Requires the working code grant and sign-in scope alongside the absence of both offline capabilities.</summary>
    internal static async Task DiscoveryAsync(ManagedCacheTestContext test)
    {
        using var metadata = JsonDocument.Parse(await test.Http.IssuerClient.GetByteArrayAsync(Discovery, TestContext.Current.CancellationToken));
        var grants = metadata.RootElement.GetProperty(Grants).EnumerateArray().Select(value => value.GetString()).ToArray();
        var scopes = metadata.RootElement.GetProperty(Scopes).EnumerateArray().Select(value => value.GetString()).ToArray();
        Assert.Contains(OpenIddictConstants.GrantTypes.AuthorizationCode, grants);
        Assert.DoesNotContain(OpenIddictConstants.GrantTypes.RefreshToken, grants);
        Assert.Contains(OpenIddictConstants.Scopes.OpenId, scopes);
        Assert.DoesNotContain(OpenIddictConstants.Scopes.OfflineAccess, scopes);
    }

    /// <summary>Asks explicitly for offline consent with an otherwise eligible callback, client and fresh S256 challenge.</summary>
    internal static async Task OfflineDeniedAsync(ManagedCacheTestContext test)
    {
        var request = ManagedCacheTestContext.Initial();
        var registration = await ManagedJourneyEvidence.RegistrationAsync(test);
        request[OpenIddictConstants.Parameters.Scope] = OfflineRequest;
        request[OpenIddictConstants.Parameters.Prompt] = OpenIddictConstants.PromptValues.Consent;
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        using var response = await test.SendAsync(request);
        await ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest, local: true);
        Assert.Equal(registration, await ManagedJourneyEvidence.RegistrationAsync(test));
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Checks that an accidental renewal cannot consume a still-valid code before the genuine exchange.</summary>
    internal static async Task PreserveCodeAsync(ManagedCacheTestContext test, ManagedTokenFlow flow, string code)
    {
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        await DeniedAsync(flow, code);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Submits two renewal requests together and checks the original signed credential still works without renewal.</summary>
    internal static async Task PreserveAccessAsync(ManagedCacheTestContext test, ManagedTokenFlow flow, string access, string subject)
    {
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        await Task.WhenAll(DeniedAsync(flow, access), DeniedAsync(flow, access));
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
        using var info = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.RequireAsync(info, subject, email: null, verified: false);
    }

    /// <summary>Requires a protocol error without a redirect, cookie or token response on the Basic-authentication transport.</summary>
    private static async Task DeniedAsync(ManagedTokenFlow flow, string value)
    {
        using var response = await flow.RefreshAsync(value);
        await ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest);
    }
}
