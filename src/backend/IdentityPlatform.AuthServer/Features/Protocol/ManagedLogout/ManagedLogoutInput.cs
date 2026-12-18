using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedLogout;

/// <summary>Carry an exact RP request through issuer confirmation without copying the ID token into HTML.</summary>
internal sealed class ManagedLogoutInput
{
    private const string AntiforgeryHeader = "RequestVerificationToken";
    private const string Purpose = "IdentityPlatform.ManagedLogout.Review.v1";
    private const int MaximumHint = 4096, MaximumState = 512, ProtocolFields = 4, ProofFields = 2;
    internal const int MaximumEnvelope = 12288;
    internal const string Decision = "decision", Confirm = "confirm", Cancel = "cancel";
    private readonly string? browser;
    private readonly string? decision;
    private readonly string? origin;
    private readonly Dictionary<string, string> fields;
    private readonly Review? review;

    /// <summary>Keep the original protected browser correlation independent of the request supplied by the RP.</summary>
    private ManagedLogoutInput(string? browser, Dictionary<string, string> fields, Review? review, string? origin = null, string? decision = null)
    {
        this.origin = origin;
        this.decision = decision;
        this.browser = browser;
        this.fields = fields;
        this.review = review;
    }

    internal string? BrowserDigest => browser;
    internal bool Cancelled => decision == Cancel;

    /// <summary>A cross-site POST may lack the Lax correlation cookie. Only initiate review from the exact RP return origin.</summary>
    internal static bool TryInitiate(HttpContext http, IFormCollection post)
    {
        if (http.RequestServices?.GetService<ProtocolProfiles>() is not { Managed: true } ||
            post.Count != ProtocolFields || post.Any(pair => pair.Value.Count != 1) || http.Request.Headers.ContainsKey(AntiforgeryHeader))
        {
            return false;
        }
        var values = post.ToDictionary(pair => pair.Key, pair => pair.Value[0]!, StringComparer.Ordinal);
        if (!Allowed(values))
        {
            return false;
        }
        var origin = new Uri(values[OpenIddictConstants.Parameters.PostLogoutRedirectUri]).GetLeftPart(UriPartial.Authority);
        if (http.Request.Headers.Origin[0] != origin)
        {
            return false;
        }
        var binding = ManagedBrowser.Read(http) is { } proof ? ManagedLoginRules.Digest(proof) : null;
        http.Items.Add(typeof(ManagedLogoutInput), new ManagedLogoutInput(binding, values, null, origin));
        return true;
    }

    internal bool Confirming => review is not null;

    /// <summary>Require a single canonical value per field and a genuine managed browser before native extraction.</summary>
    internal static bool TryRead(HttpContext http, IFormCollection? post = null)
    {
        if (http.RequestServices?.GetService<ProtocolProfiles>() is not { Managed: true } || ManagedBrowser.Read(http) is not { } proof)
        {
            return false;
        }
        var browser = ManagedLoginRules.Digest(proof);
        if (post is null)
        {
            var query = http.Request.Query;
            if (query.Count != ProtocolFields || query.Any(pair => pair.Value.Count != 1))
            {
                return false;
            }
            var fields = query.ToDictionary(pair => pair.Key, pair => pair.Value[0]!, StringComparer.Ordinal);
            if (!Allowed(fields))
            {
                return false;
            }
            http.Items.Add(typeof(ManagedLogoutInput), new ManagedLogoutInput(browser, fields, null));
            return true;
        }
        return Restore(http, post, browser);
    }

    /// <summary>Admit only the issuer proofs and an explicit decision. Restore the protected values before OpenIddict validates the original hint again.</summary>
    private static bool Restore(HttpContext http, IFormCollection post, string browser)
    {
        if (http.Request.Headers.ContainsKey(AntiforgeryHeader) || post.Count != ProofFields + 1 ||
            post[Decision].ToString() is not (Confirm or Cancel) ||
            post.Any(pair => pair.Key is not (IssuerLogoutInput.Confirmation or AdministratorBrowser.Antiforgery or Decision) ||
            pair.Value.Count != 1 || string.IsNullOrEmpty(pair.Value[0])))
        {
            return false;
        }
        try
        {
            var review = JsonSerializer.Deserialize<Review>(Protector(http).Unprotect(post[IssuerLogoutInput.Confirmation][0]!));
            var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().ToUnixTimeSeconds();
            if (review is null || review.Browser != browser || now < review.Created || now >= review.Expires || !Allowed(review.Fields))
            {
                return false;
            }
            var values = post.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            values.Remove(Decision);
            foreach (var pair in review.Fields)
            {
                values.Add(pair.Key, new StringValues(pair.Value));
            }
            http.Features.Set<IFormFeature>(new FormFeature(new FormCollection(values)));
            http.Items.Add(typeof(ManagedLogoutInput), new ManagedLogoutInput(browser, review.Fields, review, http.Request.Headers.Origin[0], post[Decision][0]));
            return true;
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException) { return false; }
    }

    /// <summary>Keep opaque state bounded and exclude fixed profiles, ambiguous names and noncanonical redirect representations.</summary>
    private static bool Allowed(Dictionary<string, string> values) => values.Count == ProtocolFields &&
        ManagedDemand.Candidate(values.GetValueOrDefault(OpenIddictConstants.Parameters.ClientId)) &&
        values.GetValueOrDefault(OpenIddictConstants.Parameters.IdTokenHint) is { Length: > 0 and <= MaximumHint } &&
        ApplicationEditorRules.IsRedirect(values.GetValueOrDefault(OpenIddictConstants.Parameters.PostLogoutRedirectUri)) &&
        ApplicationEditorRules.IsText(values.GetValueOrDefault(OpenIddictConstants.Parameters.State), MaximumState);

    /// <summary>Bind both protocol requests to the original client, browser and exact unmodified protocol fields.</summary>
    internal bool Matches(HttpContext http, OpenIddictRequest request) =>
        (ManagedBrowser.Read(http) is { } proof ? ManagedLoginRules.Digest(proof) : null) == browser &&
        (origin is null ? HttpMethods.IsGet(http.Request.Method) :
            HttpMethods.IsPost(http.Request.Method) && http.Request.Headers.Origin.Count == 1 && http.Request.Headers.Origin[0] == origin) &&
        request.GetParameters().Count == ProtocolFields + (Confirming ? ProofFields : 0) &&
        fields.All(pair => (string?)request.GetParameter(pair.Key) == pair.Value);

    /// <summary>Seal the original values and current session fingerprint for this purpose alone.</summary>
    internal string Seal(HttpContext http, string binding, string expectedBrowser, long created, long expires) =>
        Protector(http).Protect(JsonSerializer.Serialize(new Review(fields, expectedBrowser, binding, created, expires)));

    /// <summary>Do not let a new registration, different session or extended deadline inherit an earlier decision.</summary>
    internal bool Reviewed(string binding, long now, long expires) =>
        review is not null && review.Binding == binding && review.Created <= now && now < review.Expires && review.Expires == expires;

    /// <summary>Resolve the same purpose from the issuer's managed key ring on both requests.</summary>
    private static IDataProtector Protector(HttpContext http) =>
        http.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    /// <summary>Encrypted confirmation payload, never emitted as plaintext.</summary>
    private sealed record Review(Dictionary<string, string> Fields, string Browser, string Binding, long Created, long Expires);
}
