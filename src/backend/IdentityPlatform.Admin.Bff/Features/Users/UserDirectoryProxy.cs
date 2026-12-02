using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Publishes a finite user directory page to the same authenticated browser generation that requested it.</summary>
internal static class UserDirectoryProxy
{
    private const int HttpsPort = 443;
    private const string Invalid = "Invalid user directory query.";
    private const string SignIn = "Sign in to view users.";
    private const string Forbidden = "User directory access is forbidden.";
    private const string Unavailable = "The user directory is unavailable.";

    /// <summary>Checks the actual cookie and retained credential before and after the independently authorized API read.</summary>
    internal static Task HandleAsync(HttpContext http) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        var query = await QueryAsync(http);
        var original = await ApplicationBrowserState.ReadAsync(http, clock) ?? throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        budget.RequireCurrent();
        if (original.Expiry(clock.GetUtcNow()) is null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var page = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().ReadUsersAsync(original.Access, query, budget.Token);
        var current = await ApplicationBrowserState.ReadAsync(http, clock);
        if (current is null || !original.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var observed = Narrow(page, original.Expiry(now), current.Expiry(now), now);
        await ApplicationMutationBoundary.WriteAsync(http, observed, StatusCodes.Status200OK, budget, () =>
            observed.ExpiresAt > clock.GetUtcNow() && original.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, Title);

    /// <summary>Preserves the earliest observed deadline and discards the page on missing or expired authority.</summary>
    internal static UserPage Narrow(UserPage page, DateTimeOffset? original, DateTimeOffset? current, DateTimeOffset now)
    {
        if (original is not { } first || current is not { } last || first <= now || last <= now || page.ExpiresAt <= now)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        return page with
        {
            ExpiresAt = new[] { first, last, page.ExpiresAt }.Min()
        };
    }

    /// <summary>Accepts only an exact bodyless same-origin collection GET and bounded, canonical query fields.</summary>
    internal static async Task<ApplicationListQuery> QueryAsync(HttpContext http)
    {
        var request = http.Request;
        var client = http.RequestServices.GetRequiredService<BrowserSessionDestinations>().Client;
        if (!string.Equals(request.Host.Host, client.Host, StringComparison.OrdinalIgnoreCase) || (request.Host.Port ?? HttpsPort) != client.Port ||
            request.PathBase.HasValue || request.Path.ToUriComponent() != UserDirectoryRules.BrowserPath ||
            request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            http.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } raw && raw != UserDirectoryRules.BrowserPath + request.QueryString.Value ||
            !ApplicationBrowserRequest.Origin(http, required: false) || !BrowserLoginRequest.Get(request) ||
            request.Headers.ContainsKey(HeaderNames.ContentEncoding) || http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true ||
            http.Features.Get<IFormFeature>() is not null || !await BrowserLoginRequest.EmptyAsync(http))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        return ApplicationListQuery.Parse(request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }

    /// <summary>Maps finite failure statuses to fixed messages without exposing a query, username or upstream body.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
