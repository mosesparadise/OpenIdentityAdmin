using System.Net;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Reads native and same-origin versioned contracts under a single real cookie and bearer while their reader's stored grants change.</summary>
[Collection("administrator-bootstrap")]
public sealed class ProtectedDocumentHttpTests(BootstrapFixture fixture)
{
    private const string ApiDocument = "/openapi/v1.json";
    private const string BrowserDocument = "/openapi/bff-v1.json";
    private const string InternalExpiry = "X-Documentation-Expires";
    private const string MediaType = "application/json";
    private const string Servers = "servers", ServerUrl = "url";
    private const string AuditRead = "audit.read", AuditSchema = "AuditPage";
    private const string Read = "applications.read";
    private const string Write = "applications.write";
    private const string Credentials = "applications.credentials";
    private const string Offline = "applications.offline", Access = "/{id}/access-policy";
    private const string Preapprove = "applications.preapprove", Consent = "/{id}/consent-policy", ConsentSchema = "ConsentChange";

    private const string DeleteGrant = "users.delete", Deletion = "/deletion", DeletionJob = "/deletion-job", Resume = "/resume", Delete = "delete";
    private const string UnlockGrant = "users.unlock", UnlockSuffix = "/unlock";
    private const string DisableGrant = "users.disable", DisableSuffix = "/disable";
    private const string UserRead = "users.read", UserWrite = "users.write";
    private const string ApiUsers = "/api/v1/users", BrowserUsers = "/bff/api/v1/users";
    private const string Removal = "/removals";
    private const string Membership = "/{id}/roles";
    private const string UserProfile = "/{id}", UserProof = "/antiforgery/token";

    private static readonly string[] OrdinaryRegistrations = ["/browser-registrations", "/native-registrations", "/machine-registrations", "/device-registrations"];
    private const string MachineKeyRegistration = "/machine-key-registrations";
    private const string WebKeyRegistration = "/web-key-registrations";
    private const string KeyReplacement = "/{id}/key-replacements";
    private const string SecretReplacement = "/{id}/secret-replacements";
    private const string Antiforgery = "/antiforgery";
    private const string Paths = "paths", Components = "components", Schemas = "schemas", Security = "securitySchemes";
    private const string Get = "get", Post = "post", Put = "put";
    private const string DeviceSchema = "ApplicationDeviceCreate", MachineKeySchema = "ApplicationKeyMachineCreate", WebKeySchema = "ApplicationKeyWebCreate";
    private const string PublicKeySchema = "ApplicationPublicKey", BrowserScheme = "BrowserSession", ApiScheme = "AdminBearer";

    /// <summary>Checks real authentication, independent write and credential prerequisites, scheme and schema pruning, and loss of source authority.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AuthenticatedReader_When_PersistedPermissionsChange_Then_EachVersionedDocumentReflectsOnlyCurrentGrants(string provider)
    {
        var probe = new SessionAuditProbe();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, protectedDocuments: true, configureClient: probe.Configure);
        var token = TestContext.Current.CancellationToken;
        await RequireAnonymousDenialAsync(test);
        string[][] permissions = [[AuditRead], [GrantRead], [GrantRead, Revoke], [SessionRead], [Revoke], [Read], [Write], [Preapprove], [Offline], [Preapprove, Offline], [Credentials], [Write, Credentials], [UserRead], [UserWrite], [DisableGrant], [UnlockGrant], [DeleteGrant], [RoleDirectoryContractJourney.RoleRead], [UserRead, RoleDirectoryContractJourney.RoleWrite], [], [Read]];
        foreach (var allowed in permissions)
        {
            await SetGrantsAsync(test, allowed);
            if (allowed.Contains(AuditRead))
            {
                await AuditContractJourney.VerifyAsync(test, provider);
            }
            else if (allowed.SequenceEqual([GrantRead]))
            {
                await AuditContractJourney.DeniedAsync(test, HttpStatusCode.Forbidden);
            }
            await AccessAsync(test, allowed);
            await RoleDirectoryContractJourney.VerifyAsync(test, allowed);
            using var direct = await test.DirectGetAsync(ApiDocument);
            var api = await RequireAsync(direct, ApplicationHttpFixture.ApiCollection, allowed, browser: false);
            using var proxied = await test.Browser.GetAsync(ApiDocument, token);
            Assert.False(proxied.Headers.Contains(InternalExpiry));
            var sameOrigin = await RequireAsync(proxied, ApplicationHttpFixture.ApiCollection, allowed, browser: false);
            RequireServer(api, test.Api.BaseAddress!, test.Api.BaseAddress!);
            RequireServer(sameOrigin, test.Browser.BaseAddress!, test.Api.BaseAddress!);
            api.Remove(Servers);
            sameOrigin.Remove(Servers);
            Assert.True(JsonNode.DeepEquals(api, sameOrigin));
            using var local = await test.Browser.GetAsync(BrowserDocument, token);
            Assert.False(local.Headers.Contains(InternalExpiry));
            var browserDocument = await RequireAsync(local, ApplicationHttpFixture.Collection, allowed, browser: true);
            RequireServer(browserDocument, test.Browser.BaseAddress!, test.Browser.BaseAddress!);
        }

        await probe.RequireRevocationAsync(() => SetGrantsAsync(test, [AuditRead]), () => SetGrantsAsync(test, []), test);
        await RequireRevokedAsync(test);
    }

    /// <summary>After revocation neither the cookie nor bearer can read even the authority document.</summary>
    private static async Task RequireRevokedAsync(ApplicationHttpFixture test)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await database.Set<AdministratorSession>().Where(row => row.PublicId == test.SourceSession)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Revoked, true), token));
        await AuditContractJourney.DeniedAsync(test, HttpStatusCode.Unauthorized);
        using var closed = await test.DirectGetAsync(ApiDocument);
        Assert.Equal(HttpStatusCode.Unauthorized, closed.StatusCode);
        foreach (var path in new[] { ApiDocument, BrowserDocument })
        {
            using var denied = await test.Browser.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
    }

    /// <summary>Anonymous requests have no protected documents or journal access.</summary>
    private static async Task RequireAnonymousDenialAsync(ApplicationHttpFixture test)
    {
        var token = TestContext.Current.CancellationToken;
        using var anonymous = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = test.Browser.BaseAddress };
        using (var denied = await test.DirectGetAsync(ApiDocument, authenticated: false))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        foreach (var path in new[] { ApiDocument, BrowserDocument, AuditContractJourney.Browser })
        {
            using var denied = await anonymous.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        using var audit = await test.DirectGetAsync(AuditContractJourney.Api, authenticated: false);
        Assert.Equal(HttpStatusCode.Unauthorized, audit.StatusCode);
    }

    private const string GrantRead = "grants.read", SessionRead = "sessions.read", Revoke = "grants.revoke";
    private const string BrowserPrefix = "/bff/api/v1", ApiPrefix = "/api/v1", EndGrant = "/{id}/revoke";
    private const string Subject = "/subject-revocations", Grants = "/authorizations", Tokens = "/tokens", Sessions = "/sessions", Invalid = "?pageSize=101";
    private const string Items = "items", Authorization = "authorizationId", Client = "client";

    /// <summary>Require separate live directory capabilities and no session identifiers on either transport.</summary>
    private static async Task AccessAsync(ApplicationHttpFixture test, string[] allowed)
    {
        if (!allowed.Any(value => value is GrantRead or SessionRead or Revoke))
        {
            return;
        }
        var token = TestContext.Current.CancellationToken;
        foreach (var route in new[] { Grants, Tokens, Sessions })
        {
            var expected = allowed.Contains(route == Sessions ? SessionRead : GrantRead) ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            using var direct = await test.DirectGetAsync(ApiPrefix + route);
            using var browser = await test.Browser.GetAsync(BrowserPrefix + route, token);
            foreach (var response in new[] { direct, browser })
            {
                Assert.Equal(expected, response.StatusCode);
                if (expected != HttpStatusCode.OK)
                {
                    continue;
                }
                Assert.True(response.Headers.CacheControl?.NoStore);
                var body = JsonNode.Parse(await response.Content.ReadAsByteArrayAsync(token))!;
                var entries = body[Items]!.AsArray();
                if (route != Sessions)
                {
                    Assert.Empty(entries);
                    continue;
                }
                Assert.NotEmpty(entries);
                Assert.All(entries, row =>
                {
                    Assert.Null(row![Authorization]);
                    Assert.Null(row[Client]);
                    Assert.DoesNotContain(test.SourceSession, row.ToJsonString(), StringComparison.Ordinal);
                });
            }
            using var invalid = await test.Browser.GetAsync(BrowserPrefix + route + Invalid, token);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    /// <summary>Resolves the document's only advertised server as an HTTP client at the actual reading origin would.</summary>
    private static void RequireServer(JsonObject document, Uri readingOrigin, Uri expected)
    {
        var server = Assert.Single(document[Servers]!.AsArray())!.AsObject();
        Assert.Equal(expected, new Uri(readingOrigin, server[ServerUrl]!.GetValue<string>()));
    }

    /// <summary>Alters only the signed-in platform administrator's existing role in this test's isolated relational database.</summary>
    internal static async Task SetGrantsAsync(ApplicationHttpFixture test, string[] allowed)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var subject = await database.Set<AdministratorSession>().Where(row => row.PublicId == test.SourceSession).Select(row => row.UserId).SingleAsync(token);
        var role = await database.UserRoles.Where(row => row.UserId == subject).Select(row => row.RoleId).SingleAsync(token);
        var grants = database.RoleClaims.Where(row => row.RoleId == role && row.ClaimType == AdministratorPermissions.ClaimType);
        await grants.ExecuteDeleteAsync(token);
        database.RoleClaims.AddRange(allowed.Select(value => new IdentityRoleClaim<string>
        {
            RoleId = role,
            ClaimType = AdministratorPermissions.ClaimType,
            ClaimValue = value
        }));
        await database.SaveChangesAsync(token);
    }

    /// <summary>Checks that directory reads and private editor operations follow independent grants on each served contract.</summary>
    private static void RequireUserOperations(JsonObject paths, string[] allowed, bool browser)
    {
        var prefix = browser ? BrowserPrefix : ApiPrefix;
        Assert.Equal(allowed.Contains(GrantRead), paths[prefix + Subject]?[Get] is not null);
        Assert.Equal(allowed.Contains(GrantRead) && allowed.Contains(Revoke), paths[prefix + Subject]?[Post] is not null);
        Assert.Equal(allowed.Contains(GrantRead), paths[prefix + Grants]?[Get] is not null);
        Assert.Equal(allowed.Contains(GrantRead), paths[prefix + Tokens]?[Get] is not null);
        Assert.Equal(allowed.Contains(SessionRead), paths[prefix + Sessions]?[Get] is not null);
        Assert.Equal(allowed.Contains(Revoke), paths[prefix + Grants + EndGrant]?[Post] is not null);
        Assert.Equal(browser && allowed.Contains(Revoke), paths[prefix + Grants + UserProof]?[Get] is not null);
        var roles = browser ? RoleDirectoryContractJourney.BrowserPath : RoleDirectoryContractJourney.ApiPath;
        var roleWrite = allowed.Contains(RoleDirectoryContractJourney.RoleWrite);
        Assert.Equal(allowed.Contains(RoleDirectoryContractJourney.RoleRead), paths[roles]?[Get] is not null);
        Assert.Equal(roleWrite, paths[roles]?[Post] is not null);
        Assert.Equal(roleWrite && browser, paths[roles + UserProof]?[Get] is not null);
        var users = browser ? BrowserUsers : ApiUsers;
        var deletion = allowed.Contains(DeleteGrant);
        Assert.Equal(deletion, paths[users + UserProfile]?[Delete] is not null);
        Assert.Equal(deletion, paths[users + UserProfile + Deletion]?[Get] is not null);
        Assert.Equal(deletion, paths[users + UserProfile + DeletionJob]?[Get] is not null);
        Assert.Equal(deletion, paths[users + UserProfile + DeletionJob + Resume]?[Post] is not null);
        Assert.Equal(browser && deletion, paths[users + Deletion + UserProof]?[Get] is not null);
        var write = allowed.Contains(UserWrite);
        var unlock = allowed.Contains(UnlockGrant);
        Assert.Equal(unlock, paths[users + UserProfile + UnlockSuffix]?[Get] is not null);
        Assert.Equal(unlock, paths[users + UserProfile + UnlockSuffix]?[Post] is not null);
        Assert.Equal(unlock && browser, paths[users + UnlockSuffix + UserProof]?[Get] is not null);
        var disable = allowed.Contains(DisableGrant);
        Assert.Equal(disable, paths[users + UserProfile + DisableSuffix]?[Get] is not null);
        Assert.Equal(disable, paths[users + UserProfile + DisableSuffix]?[Post] is not null);
        Assert.Equal(disable && browser, paths[users + DisableSuffix + UserProof]?[Get] is not null);
        Assert.Equal(allowed.Contains(UserRead), paths[users]?[Get] is not null);
        Assert.Equal(write, paths[users]?[Post] is not null);
        Assert.Equal(write, paths[users + UserProfile]?[Get] is not null);
        Assert.Equal(write, paths[users + UserProfile]?[Put] is not null);
        Assert.Equal(write, paths[users + Membership]?[Get] is not null);
        Assert.Equal(write, paths[users + Membership]?[Post] is not null);
        Assert.Equal(write, paths[users + Membership + Removal]?[Post] is not null);
        Assert.Equal(browser && write, paths[users + UserProof]?[Get] is not null);
    }

    /// <summary>Checks visible operations and reachable types for the concrete method and provider, including both halves of each keyed registration.</summary>
    private static async Task<JsonObject> RequireAsync(HttpResponseMessage response, string collection, string[] allowed, bool browser)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(MediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        using var content = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        var document = (await JsonNode.ParseAsync(content, cancellationToken: TestContext.Current.CancellationToken))!.AsObject();
        var paths = document[Paths]!.AsObject();
        RequireUserOperations(paths, allowed, browser);
        Assert.Equal(allowed.Contains(AuditRead), paths[browser ? AuditContractJourney.Browser : AuditContractJourney.Api]?[Get] is not null);
        Assert.Equal(allowed.Contains(AuditRead), document[Components]?[Schemas]?[AuditSchema] is not null);
        const string sessionAccess = "SessionAuditAccess";
        Assert.Equal(!browser && allowed.Contains(AuditRead), paths[SessionAuditJourney.Access]?[Get] is not null);
        Assert.Equal(!browser && allowed.Contains(AuditRead), document[Components]?[Schemas]?[sessionAccess] is not null);
        foreach (var method in new[] { Get, Post, Put })
        {
            Assert.Equal(allowed.Contains(Preapprove), paths[collection + Consent]?[method] is not null);
            Assert.Equal(allowed.Contains(Preapprove) && allowed.Contains(Offline), paths[collection + Access]?[method] is not null);
        }
        Assert.Equal(allowed.Contains(Preapprove), document[Components]?[Schemas]?[ConsentSchema] is not null);
        var read = allowed.Contains(Read);
        var write = allowed.Contains(Write);
        var credentials = allowed.Contains(Credentials);
        Assert.Equal(read, paths[collection]?[Get] is not null);
        Assert.Equal(write, paths[collection]?[Post] is not null);
        foreach (var registration in OrdinaryRegistrations)
        {
            Assert.Equal(write, paths[collection + registration]?[Post] is not null);
        }
        Assert.Equal(write && credentials, paths[collection + MachineKeyRegistration]?[Post] is not null);
        Assert.Equal(write && credentials, paths[collection + WebKeyRegistration]?[Post] is not null);
        Assert.Equal(credentials, paths[collection + KeyReplacement]?[Post] is not null);
        Assert.Equal(credentials, paths[collection + SecretReplacement]?[Post] is not null);
        Assert.Null(paths[collection + Antiforgery]);
        var components = document[Components]!.AsObject();
        Assert.Equal(write, components[Schemas]?[DeviceSchema] is not null);
        Assert.Equal(write && credentials, components[Schemas]?[MachineKeySchema] is not null);
        Assert.Equal(write && credentials, components[Schemas]?[WebKeySchema] is not null);
        Assert.Equal(credentials, components[Schemas]?[PublicKeySchema] is not null);
        Assert.Equal(paths.Count > 0, components[Security]?[browser ? BrowserScheme : ApiScheme] is not null);
        if (allowed.Length == 0)
        {
            Assert.Empty(paths);
        }
        return document;
    }
}
