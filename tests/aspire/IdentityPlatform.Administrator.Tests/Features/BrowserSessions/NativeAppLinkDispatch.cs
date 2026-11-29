using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Administrator.Tests.Features.BrowserSessions;

/// <summary>Models OS delivery of one external app link from the real issuer result, keeping the code off external networks.</summary>
internal sealed class NativeAppLinkDispatch(Uri issuer)
{
    private const string InvalidRedirect = "The native authorization redirect did not match its response contract.";
    private const string Authorize = "/connect/authorize";
    private readonly TaskCompletionSource<string> delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<string> Delivery => delivered.Task;

    /// <summary>Consumes only the actual authorization redirect after consent. Local issuer redirects continue through the browser.</summary>
    internal void Dispatch(HttpContext http)
    {
        var locations = http.Response.Headers.Location;
        if (http.Request.Path != Authorize || !HttpMethods.IsGet(http.Request.Method) || locations.Count == 0)
        {
            return;
        }
        var location = locations.ToString();
        if (Uri.TryCreate(issuer, location, out var link) && link.GetLeftPart(UriPartial.Authority) == issuer.GetLeftPart(UriPartial.Authority))
        {
            return;
        }
        var valid = locations.Count == 1 && http.Response.StatusCode == StatusCodes.Status302Found &&
            http.Response.GetTypedHeaders().CacheControl?.NoStore == true;
        http.Response.Headers.Remove(HeaderNames.Location);
        http.Response.ContentLength = null;
        http.Response.StatusCode = StatusCodes.Status204NoContent;
        if (!valid)
        {
            delivered.TrySetException(new InvalidOperationException(InvalidRedirect));
            return;
        }
        Assert.True(delivered.TrySetResult(location));
    }
}
