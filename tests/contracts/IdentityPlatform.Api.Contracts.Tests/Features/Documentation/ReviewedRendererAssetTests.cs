using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using IdentityPlatform.Api.Contracts.Tests.Fixtures;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Documentation;

/// <summary>Checks selected viewer provenance through the native assembly and public documentation fixture.</summary>
public sealed class ReviewedRendererAssetTests
{
    private const string Scalar = "scalar";
    private const string Swagger = "swagger";
    private const string ScalarBundle = "/docs/scalar/scalar.js";
    private const string SwaggerBundle = "/docs/swagger/swagger-ui-bundle.js";

    /// <summary>Both the selected CLR resource and actual HTTP body must match the reviewed decompressed JavaScript.</summary>
    [Theory]
    [InlineData(Scalar, ScalarBundle)]
    [InlineData(Swagger, SwaggerBundle)]
    public async Task Given_ReviewedRendererBundle_When_RequestedThroughMiddleware_Then_ServedAndEmbeddedBytesMatchReview(string renderer, string path)
    {
        await using var host = await ContractHost.StartAsync(true);
        using var response = await host.Client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ReviewedBundleHash(renderer), Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    /// <summary>Checks the bytes served by the actual middleware against the selected embedded bundle review.</summary>
    private static string ReviewedBundleHash(string renderer)
    {
        const string PolicyDirectory = "eng/contracts";
        const string ViewerReview = "viewer-review.json";
        const string SelectedAssessment = "selectedPackagesAssessment";
        const string Renderers = "renderers";
        const string ResourceDigest = "resourceSha256";
        const string PackageId = "packageId";
        const string ResourceName = "resourceName";
        var directory = Path.Combine(ContractFixtureConfiguration.RepositoryRoot(), PolicyDirectory);
        var policy = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, ViewerReview)))!;
        var assessment = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, policy[SelectedAssessment]!.GetValue<string>())))!;
        var reviewed = assessment[Renderers]![renderer]!;
        var assembly = Assembly.Load(new AssemblyName(reviewed[PackageId]!.GetValue<string>()));
        using var resource = assembly.GetManifestResourceStream(reviewed[ResourceName]!.GetValue<string>());
        Assert.NotNull(resource);
        using var decoded = new GZipStream(resource, CompressionMode.Decompress);
        var expected = reviewed[ResourceDigest]!.GetValue<string>();
        Assert.Equal(expected, Convert.ToHexStringLower(SHA256.HashData(decoded)));
        return expected;
    }
}
