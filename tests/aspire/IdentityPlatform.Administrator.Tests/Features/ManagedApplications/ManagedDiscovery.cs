using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using OpenIddict.Server;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Independent metadata expectations for the managed graph, including private-key administrator clients.</summary>
internal static class ManagedDiscovery
{
    private const string Forward = "Forwarded", Host = "X-Forwarded-Host", Proto = "X-Forwarded-Proto", Address = "X-Forwarded-For";
    private const string Fake = "foreign.invalid", Scheme = "http", Peer = "192.0.2.7", Combined = "for=192.0.2.7;host=foreign.invalid;proto=http";
    private const string Issuer = "issuer", Basic = "client_secret_basic", Key = "private_key_jwt", None = "none", Algorithm = "RS256";
    private const string Code = "authorization_code", Machine = "client_credentials", Device = "urn:ietf:params:oauth:grant-type:device_code";
    private const string Refresh = "refresh_token", Identity = "openid", Admin = "identity.admin", Offline = "offline_access";
    private const string ParMethods = "pushed_authorization_request_endpoint_auth_methods_supported";
    private const string TokenMethods = "token_endpoint_auth_methods_supported";
    private const string DeviceMethods = "device_authorization_endpoint_auth_methods_supported";
    private const string DeviceEndpoint = "device_authorization_endpoint";
    private const string Grants = "grant_types_supported", Scopes = "scopes_supported", Claims = "claims_supported";
    private const string Keys = "keys", Use = "use", Signing = "sig", Type = "kty", Rsa = "RSA";
    private const string KeyId = "kid", Modulus = "n", Exponent = "e";
    private const string DirectorySetting = "IDENTITY_CONFIG_OP_DIRECTORY", Solution = "IdentityPlatform.slnx";
    private const string Script = "scripts/config_op.py", Python = "python3";
    private const string ExpectedCommit = "IDENTITY_CONFIG_OP_COMMIT", ReceiptSuffix = ".json";
    private const string EvidenceFormat = "IdentityConfigOp {0} {1} {2} {3} {4} {5}", VersionSeparator = "+";
    private const int DeadlineSeconds = 210;
    private static readonly string[] Private = ["d", "p", "q", "dp", "dq", "qi", "oth", "k"];
    private static readonly string[] Supported = ["aud", "exp", "iat", "iss", "sub", "auth_time", "nonce", "at_hash", "sid", "amr", "email", "email_verified"];
    private static readonly Dictionary<string, string> Endpoints = new()
    {
        ["authorization_endpoint"] = "/connect/authorize",
        ["token_endpoint"] = "/connect/token",
        ["introspection_endpoint"] = "/connect/introspect",
        ["revocation_endpoint"] = "/connect/revoke",
        ["end_session_endpoint"] = "/connect/end-session",
        ["userinfo_endpoint"] = "/connect/userinfo",
        [DeviceEndpoint] = "/connect/device",
        ["pushed_authorization_request_endpoint"] = "/connect/par",
        ["jwks_uri"] = "/connect/jwks"
    };
    private static readonly Dictionary<string, string[]> Capabilities = new()
    {
        ["response_types_supported"] = ["code"],
        ["response_modes_supported"] = ["query"],
        ["subject_types_supported"] = ["public"],
        ["code_challenge_methods_supported"] = ["S256"],
        ["id_token_signing_alg_values_supported"] = [Algorithm],
        [TokenMethods] = [Basic, Key, None],
        ["token_endpoint_auth_signing_alg_values_supported"] = [Algorithm],
        ["introspection_endpoint_auth_methods_supported"] = [Basic],
        [DeviceMethods] = [None],
        [ParMethods] = [Key, Basic],
        ["pushed_authorization_request_endpoint_auth_signing_alg_values_supported"] = [Algorithm],
        ["revocation_endpoint_auth_methods_supported"] = [Key, Basic, None],
        ["revocation_endpoint_auth_signing_alg_values_supported"] = [Algorithm]
    };
    private const string EndpointSuffix = "_endpoint", Jwks = "jwks_uri", Media = "application/json";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Supply the common untrusted forwarding families on a real, direct TLS connection.</summary>
    internal static HttpRequestMessage Forwarded(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(Forward, Combined);
        request.Headers.Add(Host, Fake);
        request.Headers.Add(Proto, Scheme);
        request.Headers.Add(Address, Peer);
        return request;
    }

    /// <summary>Compare every endpoint and supported array including duplicate fields and array entries.</summary>
    internal static async Task VerifyAsync(HttpClient client, string path, bool refresh)
    {
        using var request = Forwarded(path);
        using var response = await client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Media, response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        var root = document.RootElement;
        var fields = root.EnumerateObject().Select(field => field.Name).ToArray();
        Assert.Distinct(fields);
        Assert.Equal(client.BaseAddress!.AbsoluteUri, root.GetProperty(Issuer).GetString());
        Assert.Equal(Endpoints.Keys.Order(StringComparer.Ordinal),
            fields.Where(name => name.EndsWith(EndpointSuffix, StringComparison.Ordinal) || name == Jwks).Order(StringComparer.Ordinal));
        foreach (var (name, endpoint) in Endpoints)
        {
            Assert.Equal(new Uri(client.BaseAddress, endpoint).AbsoluteUri, root.GetProperty(name).GetString());
        }
        foreach (var (name, values) in Capabilities)
        {
            RequireValues(root, name, values);
        }
        RequireValues(root, Claims, Supported);
        RequireValues(root, Grants, refresh ? [Code, Machine, Device, Refresh] : [Code, Machine, Device]);
        RequireValues(root, Scopes, refresh ? [Identity, Admin, Offline] : [Identity, Admin]);
    }

    /// <summary>A pilot sharing the administrator issuer can use Basic at the token endpoint but has no PAR or device permission.</summary>
    internal static async Task VerifyCombinedAsync(HttpClient client, string path)
    {
        using var document = JsonDocument.Parse(await client.GetStringAsync(path, Token));
        var root = document.RootElement;
        RequireValues(root, ParMethods, [Key]);
        RequireValues(root, TokenMethods, [Basic, Key]);
        Assert.False(root.TryGetProperty(DeviceEndpoint, out _));
        Assert.False(root.TryGetProperty(DeviceMethods, out _));
    }

    /// <summary>Require exact ordinal membership without hiding repeated values.</summary>
    private static void RequireValues(JsonElement root, string name, string[] values) =>
        Assert.Equal(values.Order(StringComparer.Ordinal), root.GetProperty(name).EnumerateArray().Select(item => item.GetString()).Order(StringComparer.Ordinal));

    /// <summary>Require public signing material and forbid any private RSA or symmetric field.</summary>
    internal static async Task VerifyKeysAsync(HttpClient client, string path)
    {
        using var request = Forwarded(path);
        using var response = await client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Distinct(document.RootElement.EnumerateObject().Select(field => field.Name));
        var keys = document.RootElement.GetProperty(Keys).EnumerateArray().ToArray();
        Assert.Distinct(keys.Select(key => key.GetProperty(KeyId).GetString()));
        Assert.NotEmpty(keys);
        foreach (var key in keys)
        {
            Assert.Distinct(key.EnumerateObject().Select(field => field.Name));
            foreach (var member in new[] { KeyId, Modulus, Exponent })
            {
                Assert.False(string.IsNullOrWhiteSpace(key.GetProperty(member).GetString()));
            }
            Assert.Equal(Signing, key.GetProperty(Use).GetString());
            Assert.Equal(Rsa, key.GetProperty(Type).GetString());
            Assert.All(Private, field => Assert.False(key.TryGetProperty(field, out _)));
        }
    }

    /// <summary>On the isolated conformance runner only, hold the disposable TLS issuer open during the pinned plan.</summary>
    internal static async Task RunConfigPlanAsync(HttpClient client, string provider)
    {
        if (Environment.GetEnvironmentVariable(DirectorySetting) is not { } directory)
        {
            return;
        }
        var commit = Environment.GetEnvironmentVariable(ExpectedCommit);
        Assert.False(string.IsNullOrWhiteSpace(commit));
        var version = typeof(IssuerCredentials).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        Assert.NotNull(version);
        Assert.EndsWith(VersionSeparator + commit, version.InformationalVersion, StringComparison.Ordinal);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, Solution)))
        {
            root = root.Parent ?? throw new InvalidOperationException();
        }
        var start = new ProcessStartInfo(Python) { UseShellExecute = false, WorkingDirectory = root.FullName };
        start.ArgumentList.Add(Script);
        start.ArgumentList.Add(provider);
        start.ArgumentList.Add(client.BaseAddress!.AbsoluteUri);
        using var process = Process.Start(start) ?? throw new InvalidOperationException();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        try
        {
            await process.WaitForExitAsync(deadline.Token);
            Assert.Equal(0, process.ExitCode);
            var receipt = await File.ReadAllBytesAsync(Path.Combine(directory, provider + ReceiptSuffix), deadline.Token);
            var digest = Convert.ToHexStringLower(SHA256.HashData(receipt));
            var server = typeof(OpenIddictServerOptions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            Assert.NotNull(server);
            TestContext.Current.TestOutputHelper?.WriteLine(EvidenceFormat, provider, commit, digest,
                version.InformationalVersion.Split(VersionSeparator)[0], Environment.Version,
                server.InformationalVersion.Split(VersionSeparator)[0]);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }
}
