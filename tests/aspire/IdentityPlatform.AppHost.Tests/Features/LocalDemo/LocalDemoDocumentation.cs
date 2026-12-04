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
    private const string Scalar = "/docs/scalar/";
    private const string BrowserSource = "Browser BFF v1";
    private const string ContractLabel = "Contract";
    private const string BrowserVersion = "bff-v1";
    private const string ContentType = "content-type";
    private const string Json = "application/json";
    private const string Html = "text/html";
    private const string CacheControl = "cache-control";
    private const string NoStore = "no-store";
    private const int Success = 200;
    private const int Unauthorized = 401;
    private const string Workspace = Client + "/";
    private static readonly (string Name, string Path)[] Viewers = [("Scalar", Scalar), ("Swagger UI", "/docs/swagger/index.html")];

    /// <summary>Requires real route activation, two distinct filtered contracts and both rendered readers within the original case deadline.</summary>
    internal static async Task RequireAsync(IPage page, CancellationToken token)
    {
        var anonymous = await page.GotoAsync(Api + AdminDocument).WaitAsync(token);
        Assert.Equal(Unauthorized, anonymous!.Status);
        await RequireDocumentAsync(page, AdminDocument, AdminApplications, BrowserApplications, token);
        await RequireDocumentAsync(page, BrowserDocument, BrowserApplications, AdminApplications, token);
        foreach (var (name, path) in Viewers)
        {
            await RequireViewerAsync(page, name, path, token);
        }
    }

    /// <summary>Opens each viewer from the signed-in workspace and observes its own document request and source control.</summary>
    private static async Task RequireViewerAsync(IPage page, string name, string path, CancellationToken token)
    {
        var workspace = await page.GotoAsync(Workspace).WaitAsync(token);
        Assert.Equal(Success, workspace?.Status);
        var link = page.GetByRole(AriaRole.Link, new()
        {
            Name = name,
            Exact = true
        });
        var document = await page.RunAndWaitForResponseAsync(async () =>
        {
            var response = await page.RunAndWaitForResponseAsync(() => link.ClickAsync(),
                response => response.Url == Client + path && response.Request.IsNavigationRequest).WaitAsync(token);
            Assert.Equal(Success, response.Status);
            Assert.StartsWith(Html, response.Headers[ContentType], StringComparison.Ordinal);
            Assert.Equal(NoStore, response.Headers[CacheControl]);
        }, response => response.Url == Client + BrowserDocument && response.Frame == page.MainFrame).WaitAsync(token);
        Assert.Equal(Success, document.Status);
        if (path == Scalar)
        {
            await page.GetByRole(AriaRole.Button, new()
            {
                Name = BrowserSource,
                Exact = true
            }).WaitForAsync().WaitAsync(token);
        }
        else
        {
            var selector = page.GetByLabel(ContractLabel, new()
            {
                Exact = true
            });
            await Assertions.Expect(selector).ToHaveValueAsync(BrowserVersion).WaitAsync(token);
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
