using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises the shared administration contract for registering and rotating public keys on confidential clients.</summary>
internal static class KeyedApplicationTest
{
    private const string Slash = "/";
    private const string Replacements = "/key-replacements";
    private const int AssignedRevision = 2;

    /// <summary>Recovers the current version from protected application details and compares the BFF read before rotating the key.</summary>
    internal static async Task<(string Version, ApplicationCredentialMetadata Credential)> RotateAsync(ApplicationHttpFixture http, ApplicationDetails application, NativeAssertionMaterial replacement, string expiry)
    {
        var path = ApplicationHttpFixture.ApiCollection + Slash + Uri.EscapeDataString(application.Id);
        using var details = await http.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Equal(ApplicationVersion.Create(application.Id, AssignedRevision), details.Headers.ETag?.Tag);
        using var browserDetails = await http.Browser.GetAsync(ApplicationHttpFixture.Collection + Slash + Uri.EscapeDataString(application.Id), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, browserDetails.StatusCode);
        using var assigned = await http.CatalogueAsync(HttpMethod.Get, ApplicationScopeHttpTests.Path(application.Id, direct: true));
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        var rotate = new ApplicationKeyReplacement(PublicKey(replacement), expiry, true);
        using var rotated = await http.CatalogueAsync(HttpMethod.Post, ApplicationHttpFixture.Collection + Slash + Uri.EscapeDataString(application.Id) + Replacements,
            JsonSerializer.Serialize(rotate, JsonSerializerOptions.Web), details.Headers.ETag!.Tag, direct: false, csrf: await http.TokenAsync());
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var updated = await rotated.Content.ReadFromJsonAsync<ApplicationDetails>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(updated);
        Assert.NotNull(updated.Credential);
        Assert.NotNull(rotated.Headers.ETag);
        return (rotated.Headers.ETag.Tag, updated.Credential);
    }

    /// <summary>Exports only the client's public key and signs bounded independent assertions against the actual configured issuer.</summary>
    internal static ApplicationPublicKey PublicKey(NativeAssertionMaterial material)
    {
        var key = material.Policy.Key.CreateNativeKey();
        return new(key.Kty, key.Kid, key.Alg, key.Use, key.N, key.E);
    }
}
