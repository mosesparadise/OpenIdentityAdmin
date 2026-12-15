using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Exercises the versioned key routes using the administrator's actual bearer and checks the safe details projection against stored approval.</summary>
internal static class ApplicationKeyHttpEvidence
{
    private const int DifferentRevision = 2;
    private const string Separator = "/";
    private const string WildcardTag = "*";
    private const string EncryptionUse = "enc";
    private const string Machine = ApplicationHttpFixture.ApiCollection + "/machine-key-registrations";
    private const string Web = ApplicationHttpFixture.ApiCollection + "/web-key-registrations";
    private const string Replacement = "/key-replacements";
    private const string Display = "HTTP signing client";
    private const string MachineId = "http-machine-key";
    private const string WebId = "http-web-key";
    private const string Callback = "https://portal.example.test/callback";

    /// <summary>Rejects missing or unknown nested fields, swapped web and machine shapes, and an otherwise valid public key marked for encryption.</summary>
    internal static async Task RequireInvalidRegistrationsAsync(ApplicationHttpFixture test)
    {
        using var material = new NativeAssertionMaterial();
        var key = KeyedApplicationTest.PublicKey(material);
        var expiry = test.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var machine = new ApplicationKeyMachineCreate(new(MachineId, Display, expiry), key);
        var web = new ApplicationKeyWebCreate(new(WebId, Display, [Callback], expiry), key);
        foreach (var (path, input) in new (string, object)[]
        {
            (Machine, machine with { Application = null! }), (Machine, machine with { PublicKey = null! }), (Machine, web),
            (Web, web with { Application = null! }), (Web, web with { PublicKey = null! }), (Web, machine),
            (Web, web with { PublicKey = key with { Use = EncryptionUse } }),
            (Machine, WithUnknownApplicationField(machine)), (Web, WithUnknownApplicationField(web))
        })
        {
            using var denied = await test.CatalogueAsync(HttpMethod.Post, path, JsonSerializer.Serialize(input, JsonSerializerOptions.Web));
            await ApplicationHttpTests.ProblemAsync(denied, HttpStatusCode.BadRequest);
        }
    }

    /// <summary>Adds one unrecognized member to an otherwise valid nested application while preserving its public key.</summary>
    private static JsonNode WithUnknownApplicationField<T>(T input)
    {
        const string Application = "application";
        const string Unrecognized = "unrecognized";
        var body = JsonSerializer.SerializeToNode(input, JsonSerializerOptions.Web)!;
        body[Application]![Unrecognized] = true;
        return body;
    }

    /// <summary>Creates an actual keyed client, requires a strong current ETag for rotation, and rejects a later mismatch in its retained approval.</summary>
    internal static async Task RequireVersionAndDetailsAsync(ApplicationHttpFixture test)
    {
        using var initial = new NativeAssertionMaterial();
        using var next = new NativeAssertionMaterial();
        var expiry = test.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var input = new ApplicationKeyWebCreate(new(WebId, Display, [Callback], expiry), KeyedApplicationTest.PublicKey(initial));
        using var created = await test.CatalogueAsync(HttpMethod.Post, Web, JsonSerializer.Serialize(input, JsonSerializerOptions.Web));
        var details = await ApplicationDetailsHttpTests.ReadAsync(created, HttpStatusCode.Created);
        Assert.Equal(ApplicationEditorRules.WebKeyProfile, details.Profile);
        Assert.Equal(Callback, Assert.Single(details.RedirectUris));
        Assert.NotNull(details.Credential);
        var path = ApplicationHttpFixture.ApiCollection + Separator + Uri.EscapeDataString(details.Id);
        var version = ApplicationVersion.Create(details.Id, 1);
        Assert.Equal(version, created.Headers.ETag?.Tag);
        var replacement = new ApplicationKeyReplacement(KeyedApplicationTest.PublicKey(next), expiry, true);
        await RequireVersionAsync(test, path + Replacement, replacement, details.Id, version);
        using var current = await test.DirectGetAsync(path);
        var read = await ApplicationDetailsHttpTests.ReadAsync(current);
        Assert.Equal(version, current.Headers.ETag?.Tag);
        Assert.Equal((details.Id, details.ClientId, details.Profile, details.Credential), (read.Id, read.ClientId, read.Profile, read.Credential));
        Assert.Equal(details.RedirectUris, read.RedirectUris);
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await ConsentPolicyEvidence.RequireAsync(database, details.Id, TestContext.Current.CancellationToken);
        Assert.Equal(1, await database.Set<ApplicationKeyApproval>().Where(row => row.ApplicationId == details.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Fingerprint, next.Policy.Key.Fingerprint), TestContext.Current.CancellationToken));
        using var drifted = await test.DirectGetAsync(path);
        await ApplicationHttpTests.ProblemAsync(drifted, HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>Distinguishes a missing, malformed and stale version from a canonical request carrying an invalid replacement body.</summary>
    private static async Task RequireVersionAsync(ApplicationHttpFixture test, string path, ApplicationKeyReplacement replacement, string id, string version)
    {
        foreach (var (tag, input, expected) in new (string?, ApplicationKeyReplacement, HttpStatusCode)[]
        {
            (null, replacement, HttpStatusCode.PreconditionRequired),
            (WildcardTag, replacement, HttpStatusCode.PreconditionFailed),
            (ApplicationVersion.Create(id, DifferentRevision), replacement, HttpStatusCode.PreconditionFailed),
            (version, replacement with { PublicKey = null! }, HttpStatusCode.BadRequest),
            (version, replacement with { Confirm = false }, HttpStatusCode.BadRequest)
        })
        {
            using var denied = await test.CatalogueAsync(HttpMethod.Post, path, JsonSerializer.Serialize(input, JsonSerializerOptions.Web), tag);
            await ApplicationHttpTests.ProblemAsync(denied, expected);
        }
    }
}
