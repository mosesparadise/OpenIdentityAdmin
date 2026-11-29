using System.Text.Json;
using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features.LocalDemo;

/// <summary>Checks protected documentation through the ordinary disposable hosts and the genuinely signed-in browser.</summary>
internal static class LocalDemoDocumentation
{
    private const string Client = "https://bff.dev.localhost:17444";
    private const string Api = "https://api.dev.localhost:17445";
    private const string AdminDocument = "/openapi/v1.json";
    private const string BrowserDocument = "/openapi/bff-v1.json";
    private const string AdminApplications = "/api/v1/applications";
    private const string BrowserApplications = "/bff/api/v1/applications";
    private const string Paths = "paths";
    private const string Get = "get";
    private const string ContentType = "content-type";
    private const string Json = "application/json";
    private const string Html = "text/html";
    private const string CacheControl = "cache-control";
    private const string NoStore = "no-store";
    private const string BrowserList = "List applications through the current browser session";
    private const int Success = 200;
    private const int Unauthorized = 401;
    private static readonly string[] Viewers = ["/docs/scalar/", "/docs/swagger/index.html"];

    /// <summary>Requires real route activation, two distinct filtered contracts and both rendered readers within the original case deadline.</summary>
    internal static async Task RequireAsync(IPage page, CancellationToken token)
    {
        var anonymous = await page.GotoAsync(Api + AdminDocument).WaitAsync(token);
        Assert.Equal(Unauthorized, anonymous!.Status);
        await RequireDocumentAsync(page, AdminDocument, AdminApplications, BrowserApplications, token);
        await RequireDocumentAsync(page, BrowserDocument, BrowserApplications, AdminApplications, token);
        foreach (var path in Viewers)
        {
            var response = await page.GotoAsync(Client + path).WaitAsync(token);
            Assert.Equal(Success, response!.Status);
            Assert.StartsWith(Html, response.Headers[ContentType], StringComparison.Ordinal);
            Assert.Equal(NoStore, response.Headers[CacheControl]);
            await page.GetByText(BrowserList, new()
            {
                Exact = true
            }).First.WaitForAsync().WaitAsync(token);
        }
    }

    /// <summary>Checks an actual application read operation and rejects cross-surface paths instead of accepting any successful JSON body.</summary>
    private static async Task RequireDocumentAsync(IPage page, string path, string visible, string absent, CancellationToken token)
    {
        var response = await page.GotoAsync(Client + path).WaitAsync(token);
        Assert.Equal(Success, response!.Status);
        Assert.StartsWith(Json, response.Headers[ContentType], StringComparison.Ordinal);
        Assert.Equal(NoStore, response.Headers[CacheControl]);
        using var document = JsonDocument.Parse(await response.TextAsync().WaitAsync(token));
        var paths = document.RootElement.GetProperty(Paths);
        Assert.Equal(JsonValueKind.Object, paths.GetProperty(visible).GetProperty(Get).ValueKind);
        Assert.False(paths.TryGetProperty(absent, out _));
    }
}
