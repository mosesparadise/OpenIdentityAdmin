using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Observes each real document fetched by one rendered viewer, including an API document prefetched before a user changes the selector.</summary>
internal sealed class ViewerDocumentResponses : IDisposable
{
    private const int ActionSeconds = 15;
    private readonly IPage page;
    private readonly Uri browser;
    private readonly Uri api;
    private readonly TaskCompletionSource<IResponse> browserResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<IResponse> apiResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Subscribes before browser navigation, without intercepting, replaying or initiating any network request.</summary>
    internal ViewerDocumentResponses(IPage page, Uri browser, Uri api)
    {
        this.page = page;
        this.browser = browser;
        this.api = api;
        page.Response += Observe;
    }

    /// <summary>Retains only the two exact same-origin GET responses from the actual main-frame viewer.</summary>
    private void Observe(object? sender, IResponse response)
    {
        if (!HttpMethods.IsGet(response.Request.Method) || response.Frame != page.MainFrame)
        {
            return;
        }
        if (response.Url == browser.AbsoluteUri)
        {
            browserResponse.TrySetResult(response);
        }
        if (response.Url == api.AbsoluteUri)
        {
            apiResponse.TrySetResult(response);
        }
    }

    /// <summary>Requires the complete successful response actually consumed by the selected renderer.</summary>
    internal async Task<JsonDocument> ReadAsync(bool local)
    {
        var source = local ? browserResponse : apiResponse;
        var response = await source.Task.WaitAsync(TimeSpan.FromSeconds(ActionSeconds), TestContext.Current.CancellationToken);
        Assert.Equal(StatusCodes.Status200OK, response.Status);
        return JsonDocument.Parse(await response.BodyAsync());
    }

    /// <summary>Releases the listener when this viewer navigation ends.</summary>
    public void Dispose() => page.Response -= Observe;
}
