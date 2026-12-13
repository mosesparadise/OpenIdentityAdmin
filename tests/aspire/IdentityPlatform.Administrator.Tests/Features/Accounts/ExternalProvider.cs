using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.AuthServer.Features.Accounts.Federation;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Disposable cross-site HTTPS authorization server. Issues only synthetic, one-use, client and PKCE-bound codes.</summary>
internal sealed class ExternalProvider : IAsyncDisposable
{
    private const int RsaBits = 2048;
    private const string Signature = "signature", Expired = "expired";
    private const string InitialSubject = "subject-A";
    private const string Callback = "/account/external/callback";
    private const string ClientId = "client_id";
    private const string RedirectUri = "redirect_uri";
    private const string ResponseType = "response_type";
    private const string Code = "code";
    private const string Scope = "scope";
    private const string OpenId = "openid";
    private const string Prompt = "prompt";
    private const string Login = "login";
    private const string Method = "code_challenge_method";
    private const string Sha256 = "S256";
    private const string Challenge = "code_challenge";
    private const string Nonce = "nonce";
    private const string State = "state";
    private const string Iss = "iss";
    private const string Basic = "Basic ";
    private const string Separator = ":";
    private const string Verifier = "code_verifier";
    private const string GrantType = "grant_type";
    private const string Grant = "authorization_code";
    private const string Bearer = "Bearer";
    private const string InvalidIssuer = "issuer";
    private const string OtherIssuer = "https://other.invalid/";
    private const string InvalidAudience = "audience";
    private const string OtherClient = "other-client";
    private const string Sub = "sub";
    private const string Email = "email";
    private const string Collision = IdentityPlatform.Tests.Fixtures.RecoveryMailbox.Address;
    private const string Verified = "email_verified";
    private const string Role = "role";
    private const string Admin = "Administrator";
    private const int RandomBytes = 32;
    private const int DigestLength = 43;
    private const int LifetimeMinutes = 3;
    private const string Authorize = "/authorize", Exchange = "/token", Client = "external-tests";
    private readonly BrowserHttpsEndpoint endpoint = new(ipAddress: true);
    private readonly RSA rsa = RSA.Create(RsaBits);
    private readonly string secret = Random();
    private readonly WebApplication app;
    private Uri? callback;
    private Attempt? attempt;
    internal string Subject
    {
        get; set;
    } = InitialSubject;
    internal string? Invalid
    {
        get; set;
    }
    internal int Requests
    {
        get; private set;
    }

    /// <summary>Uses the normal Kestrel development certificate and never logs provider requests or codes.</summary>
    internal ExternalProvider()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        endpoint.Configure(builder.WebHost);
        app = builder.Build();
        app.MapGet(Authorize, Start);
        app.MapPost(Exchange, RedeemAsync);
    }

    /// <summary>Registers a loopback-only test issuer with the same production client and exact callback.</summary>
    internal void Configure(IServiceCollection services)
    {
        var local = services.Select(item => item.ImplementationInstance).OfType<FactorProtectionOptions>().Single().Issuer;
        callback = new Uri(local, Callback);
        services.AddFederation(new(local, endpoint.Address, new Uri(endpoint.Address, Authorize), new Uri(endpoint.Address, Exchange),
            Client, secret, new RsaSecurityKey(rsa.ExportParameters(false)), RandomNumberGenerator.GetBytes(RandomBytes)));
    }

    /// <summary>Starts only the controlled provider on the reserved loopback endpoint.</summary>
    internal Task StartAsync() => app.StartAsync(TestContext.Current.CancellationToken);

    /// <summary>Rejects every flow except explicit login with openid, nonce and S256.</summary>
    private IResult Start(HttpRequest request)
    {
        var query = request.Query;
        if (callback is null || query[ClientId] != Client || query[RedirectUri] != callback.AbsoluteUri ||
            query[ResponseType] != Code || query[Scope] != OpenId || query[Prompt] != Login ||
            query[Method] != Sha256 || query[Challenge].ToString().Length != DigestLength ||
            string.IsNullOrEmpty(query[Nonce]) || string.IsNullOrEmpty(query[State]))
        {
            return Results.BadRequest();
        }
        var current = new Attempt(Random(), query[Nonce].ToString(), query[Challenge].ToString());
        Interlocked.Exchange(ref attempt, current);
        return Results.Redirect(QueryHelpers.AddQueryString(callback.AbsoluteUri, new Dictionary<string, string?>
        {
            [Code] = current.Code,
            [State] = query[State],
            [Iss] = endpoint.Address.AbsoluteUri
        }));
    }

    /// <summary>Checks the single-use code, callback, client secret and verifier independently before issuing the test token.</summary>
    private async Task<IResult> RedeemAsync(HttpRequest request)
    {
        Requests++;
        var current = Interlocked.Exchange(ref attempt, null);
        var form = await request.ReadFormAsync(request.HttpContext.RequestAborted);
        var basic = Basic + Convert.ToBase64String(Encoding.ASCII.GetBytes(Client + Separator + secret));
        var digest = SHA256.HashData(Encoding.ASCII.GetBytes(form[Verifier].ToString()));
        if (current is null || form[Code] != current.Code || request.Headers.Authorization != basic ||
            form[RedirectUri] != callback?.AbsoluteUri || form[GrantType] != Grant ||
            WebEncoders.Base64UrlEncode(digest) != current.Challenge || request.Cookies.Count != 0)
        {
            return Results.BadRequest();
        }
        return Results.Json(new
        {
            access_token = Random(),
            token_type = Bearer,
            id_token = Issue(current)
        });
    }

    /// <summary>Includes a misleading email and elevated role on purpose. Only the validated subject can select a local identity.</summary>
    private string Issue(Attempt current)
    {
        using var alternate = Invalid == Signature ? RSA.Create(RsaBits) : null;
        var now = DateTime.UtcNow;
        var created = Invalid == Expired ? now.AddMinutes(-LifetimeMinutes) : now;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Invalid == InvalidIssuer ? OtherIssuer : endpoint.Address.AbsoluteUri,
            Audience = Invalid == InvalidAudience ? OtherClient : Client,
            IssuedAt = created,
            NotBefore = created,
            Expires = Invalid == Expired ? now.AddSeconds(-1) : now.AddMinutes(LifetimeMinutes),
            SigningCredentials = new(new RsaSecurityKey(alternate ?? rsa), SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                [Sub] = Subject,
                [Nonce] = Invalid == Nonce ? Random() : current.Nonce,
                [Email] = Collision,
                [Verified] = true,
                [Role] = Admin
            }
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>Generates disposable material that is never printed on failure.</summary>
    private static string Random() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(RandomBytes));

    /// <summary>Drains requests before releasing the verification key and reservations.</summary>
    public async ValueTask DisposeAsync()
    {
        await endpoint.StopAsync(app);
        await app.DisposeAsync();
        endpoint.Dispose();
        rsa.Dispose();
    }

    private sealed record Attempt(string Code, string Nonce, string Challenge);
}
