using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Directories;

/// <summary>Publishes a bounded Identity directory page to the same authenticated browser generation that requested it.</summary>
internal static class DirectoryProxy
{
    private const int HttpsPort = 443;

    /// <summary>Checks the actual cookie and retained credential before and after the independently authorized API read.</summary>
    internal static Task ReadAsync<T>(HttpContext http, string path,
        Func<ApplicationProxyTransport, BrowserAccessCredential, ApplicationListQuery, CancellationToken, Task<T>> read,
        Func<T, DateTimeOffset, T> restrict, Func<int, string> title) where T : IDirectoryObservation =>
        ReadAsync(http, () => QueryAsync(http, path), read, restrict, title);

    /// <summary>Holds the same browser-generation checks across all strictly parsed directory query shapes.</summary>
    internal static Task ReadAsync<T, TQuery>(HttpContext http, Func<Task<TQuery>> parse,
        Func<ApplicationProxyTransport, BrowserAccessCredential, TQuery, CancellationToken, Task<T>> read,
        Func<T, DateTimeOffset, T> restrict, Func<int, string> title) where T : IDirectoryObservation => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        var query = await parse();
        var original = await ApplicationBrowserState.ReadAsync(http, clock) ?? throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        budget.RequireCurrent();
        if (original.Expiry(clock.GetUtcNow()) is null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var page = await read(http.RequestServices.GetRequiredService<ApplicationProxyTransport>(), original.Access, query, budget.Token);
        var current = await ApplicationBrowserState.ReadAsync(http, clock);
        if (current is null || !original.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var observed = restrict(page, Deadline(page.ExpiresAt, original.Expiry(now), current.Expiry(now), now));
        await ApplicationMutationBoundary.WriteAsync(http, observed, StatusCodes.Status200OK, budget, () =>
            observed.ExpiresAt > clock.GetUtcNow() && original.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, title);

    /// <summary>Preserves the earliest observed deadline and discards the page on missing or expired authority.</summary>
    internal static DateTimeOffset Deadline(DateTimeOffset expiry, DateTimeOffset? original, DateTimeOffset? current, DateTimeOffset now)
    {
        if (original is not { } first || current is not { } last || first <= now || last <= now || expiry <= now)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        return new[] { first, last, expiry }.Min();
    }

    /// <summary>Accepts only an exact bodyless same-origin collection GET and bounded, canonical query fields.</summary>
    internal static async Task<ApplicationListQuery> QueryAsync(HttpContext http, string path)
    {
        await RequireAsync(http, path);
        return ApplicationListQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }

    /// <summary>Checks the canonical collection target independently of its query grammar.</summary>
    internal static async Task RequireAsync(HttpContext http, string path)
    {
        var request = http.Request;
        var client = http.RequestServices.GetRequiredService<BrowserSessionDestinations>().Client;
        if (!string.Equals(request.Host.Host, client.Host, StringComparison.OrdinalIgnoreCase) || (request.Host.Port ?? HttpsPort) != client.Port ||
            request.PathBase.HasValue || request.Path.ToUriComponent() != path ||
            request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            http.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } raw && raw != path + request.QueryString.Value ||
            !ApplicationBrowserRequest.Origin(http, required: false) || !BrowserLoginRequest.Get(request) ||
            request.Headers.ContainsKey(HeaderNames.ContentEncoding) || http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true ||
            http.Features.Get<IFormFeature>() is not null || !await BrowserLoginRequest.EmptyAsync(http))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }
}
