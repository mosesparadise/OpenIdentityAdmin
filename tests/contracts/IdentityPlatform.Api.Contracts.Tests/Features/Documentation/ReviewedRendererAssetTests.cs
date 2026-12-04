using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using IdentityPlatform.Api.Contracts.Tests.Fixtures;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Documentation;

/// <summary>Checks selected viewer provenance through the native assemblies and documentation fixture.</summary>
public sealed class ReviewedRendererAssetTests
{
    private const string Scalar = "scalar";
    private const string Swagger = "swagger";
    private const string AssemblyPath = "assemblyPath";
    private const string Resources = "resources";
    private const string Name = "name";
    private const string HttpPath = "httpPath";
    private const string Digest = "sha256";

    /// <summary>Every delivered vendor asset must match both the reviewed resource and actual HTTP response.</summary>
    [Theory]
    [InlineData(Scalar, "/docs/scalar/scalar.js")]
    [InlineData(Scalar, "/docs/scalar/scalar.aspnetcore.js")]
    [InlineData(Scalar, "/docs/scalar/favicon.svg")]
    [InlineData(Swagger, "/docs/swagger/swagger-ui-bundle.js")]
    [InlineData(Swagger, "/docs/swagger/swagger-ui.css")]
    public async Task Given_ReviewedRendererAsset_When_RequestedThroughMiddleware_Then_ServedAndEmbeddedBytesMatchReview(string renderer, string path)
    {
        await using var host = await ContractHost.StartAsync(true);
        using var response = await host.Client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        var reviewed = RendererReview(renderer);
        var asset = Assert.Single(reviewed[Resources]!.AsArray(), row => row![HttpPath]?.GetValue<string>() == path)!;
        var expected = asset[Digest]!.GetValue<string>();
        Assert.Equal(expected, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var resource = ReviewedAssembly(reviewed).GetManifestResourceStream(asset[Name]!.GetValue<string>());
        Assert.NotNull(resource);
        using var decoded = new GZipStream(resource, CompressionMode.Decompress);
        Assert.Equal(expected, Convert.ToHexStringLower(SHA256.HashData(decoded)));
    }

    /// <summary>Resources inside both selected binaries are enumerated, including the wrapper's two template defaults.</summary>
    [Theory]
    [InlineData(Scalar)]
    [InlineData(Swagger)]
    public void Given_SelectedRenderer_When_ListingItsEmbeddedResources_Then_OnlyReviewedResourcesArePresent(string renderer)
    {
        var reviewed = RendererReview(renderer);
        var names = reviewed[Resources]!.AsArray().Select(item => item![Name]!.GetValue<string>());
        Assert.Equal(names.Order(StringComparer.Ordinal), ReviewedAssembly(reviewed).GetManifestResourceNames().Order(StringComparer.Ordinal));
    }

    /// <summary>Resolve the assembly by its reviewed library filename, including the private NuGet package.</summary>
    private static Assembly ReviewedAssembly(JsonNode renderer) =>
        Assembly.Load(new AssemblyName(Path.GetFileNameWithoutExtension(renderer[AssemblyPath]!.GetValue<string>())));

    /// <summary>Read the renderer's selected version and resource evidence from the repository policy.</summary>
    private static JsonNode RendererReview(string renderer)
    {
        const string DirectoryName = "eng/contracts";
        const string ViewerReview = "viewer-review.json";
        const string SelectedAssessment = "selectedPackagesAssessment";
        const string Renderers = "renderers";
        var directory = Path.Combine(ContractFixtureConfiguration.RepositoryRoot(), DirectoryName);
        var policy = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, ViewerReview)))!;
        var assessment = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, policy[SelectedAssessment]!.GetValue<string>())))!;
        return assessment[Renderers]![renderer]!;
    }
}
