using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Limits native client state to the configured issuer's two exact browser endpoints.</summary>
internal static class FederationBoundary
{
    private const string Error = "error", Description = "error_description", ErrorUri = "error_uri";
    private const string Code = "code";
    private const string Issuer = "iss";
    private const string SessionState = "session_state";
    private const string State = "state";
    private const int MaximumParameter = 2048;
    /// <summary>Rejects foreign hosts, aliases, ambiguous response parameters and unsupported response methods before authentication.</summary>
    internal static bool Admit(HttpContext context)
    {
        var request = context.Request;
        if (context.RequestServices.GetService<FederationProfile>() is not { } profile ||
            !request.Path.StartsWithSegments(FederationProfile.Start))
        {
            return true;
        }
        var callback = request.Path.Value == FederationProfile.Callback;
        if (!request.IsHttps || request.Host.Value != profile.Local.Authority || request.PathBase.HasValue ||
            !string.Equals(request.Path.Value, request.HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget.Split('?')[0], StringComparison.Ordinal) ||
            !(callback ? ValidResponse(request, profile) : ValidStart(request)))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return false;
        }
        context.RequestServices.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Federation);
        return true;
    }

    /// <summary>Restricts the optional settings selector to the exact password-free entry page.</summary>
    private static bool ValidStart(HttpRequest request) => request.Path.Value == FederationProfile.Start &&
        (HttpMethods.IsGet(request.Method) && request.QueryString.Value == FederationProfile.Management ||
            !request.QueryString.HasValue && (HttpMethods.IsGet(request.Method) || HttpMethods.IsPost(request.Method)));

    /// <summary>Allows only exclusive code or error responses. OpenIddict validates correlation, state and the backchannel token response.</summary>
    private static bool ValidResponse(HttpRequest request, FederationProfile profile)
    {
        var query = request.Query;
        return HttpMethods.IsGet(request.Method) && query.Keys.All(key => key is Code or State or Issuer or SessionState or Error or Description or ErrorUri) &&
            query.All(pair => pair.Value.Count == 1 && pair.Value[0] is { Length: > 0 and <= MaximumParameter }) &&
            query.ContainsKey(Code) != query.ContainsKey(Error) && query.ContainsKey(State) &&
            (query.ContainsKey(Error) || !query.ContainsKey(Description) && !query.ContainsKey(ErrorUri)) &&
            query[Issuer].ToString() == profile.Issuer.AbsoluteUri;
    }

    /// <summary>Reclaims a bounded batch of expired client state on new attempts. Never prune server grants or live state.</summary>
    internal static async Task<bool> CapacityAsync(PlatformDbContext db, CancellationToken token)
    {
        const int Batch = 64, Maximum = 4096;
        var cutoff = DateTime.UtcNow;
        var states = db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row =>
            row.Type == OpenIddictConstants.TokenTypeIdentifiers.Private.StateToken && row.Application == null &&
            row.Authorization == null && row.Subject == null);
        await states.Where(row => row.ExpirationDate < cutoff).OrderBy(row => row.ExpirationDate).Take(Batch).ExecuteDeleteAsync(token);
        return !await states.OrderBy(row => row.Id).Skip(Maximum - 1).AnyAsync(token);
    }
}
