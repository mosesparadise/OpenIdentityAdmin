using System.Globalization;
using System.Text;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Retains only finite navigation facts around one native link activation, never URLs, cookie values or error text.</summary>
internal sealed class NativeLinkObservation : IDisposable
{
    private const string SecurityHeading = "Account security";
    private const int SuccessfulResponse = 200;
    private static readonly TimeSpan NavigationTimeout = TimeSpan.FromSeconds(20);
    private readonly TaskCompletionSource targetLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private const string SessionCookie = "__Host-identity-administrator";
    private const string Href = "href";
    private const string Root = "/";
    private static readonly CompositeFormat Report = CompositeFormat.Parse("native-link requests={0} responses={1} status={2} failures={3} committed={4} dom={5} loaded={6} final-target={7}");
    private readonly IPage page;
    private readonly Uri target;
    private int requests;
    private bool requestedByGet;
    private int responses;
    private int status;
    private int failures;
    private bool committed;
    private bool dom;
    private bool loaded;

    /// <summary>Attaches synchronous scalar observers before the original single browser action.</summary>
    private NativeLinkObservation(IPage page, Uri target)
    {
        this.page = page;
        this.target = target;
        page.Request += Request;
        page.Response += Response;
        page.RequestFailed += Failed;
        page.FrameNavigated += Navigated;
        page.DOMContentLoaded += Dom;
        page.Load += Loaded;
    }

    /// <summary>Preserves the authenticated recovery-code acknowledgement's protected cookie check.</summary>
    internal static async Task FollowSecurityAsync(IPage page, Uri target, string linkName, Func<ILocator, Task> activate)
    {
        var cookies = (await page.Context.CookiesAsync([target.AbsoluteUri])).Where(cookie => cookie.Name == SessionCookie).ToArray();
        var cookiesCount = cookies.Length;
        Assert.Equal(1, cookiesCount);
        Assert.True(cookies[0].Domain == target.Host && cookies[0].Path == Root && cookies[0].HttpOnly && cookies[0].Secure);
        await FollowAsync(page, target, linkName, SecurityHeading, activate);
    }

    /// <summary>Arms the exact destination observer before a single keyboard or pointer action.</summary>
    internal static async Task FollowAsync(IPage page, Uri target, string linkName, string heading, Func<ILocator, Task> activate)
    {
        var link = page.GetByRole(AriaRole.Link, new()
        {
            Name = linkName,
            Exact = true
        });
        Assert.Equal(1, await link.CountAsync());
        Assert.True(Uri.TryCreate(new Uri(page.Url), await link.GetAttributeAsync(Href), out var destination) &&
            string.Equals(destination.AbsoluteUri, target.AbsoluteUri, StringComparison.Ordinal));
        using var navigation = new NativeLinkObservation(page, target);
        await activate(link);
        await navigation.RequirePageAsync(heading, TestContext.Current.CancellationToken);
    }

    /// <summary>Matches only the exact expected main-document navigation while retaining no request objects.</summary>
    private bool Matches(IRequest request) => request.IsNavigationRequest && request.Frame == page.MainFrame && Matches(request.Url);

    /// <summary>Compares the private runtime address without rendering it in any diagnostic.</summary>
    private bool Matches(string value) => string.Equals(value, target.AbsoluteUri, StringComparison.Ordinal);

    /// <summary>Counts the exact request.</summary>
    private void Request(object? sender, IRequest request)
    {
        if (Matches(request))
        {
            requests++;
            requestedByGet = request.Method == HttpMethod.Get.Method;
        }
    }

    /// <summary>Retains only the native status of the exact main-document response.</summary>
    private void Response(object? sender, IResponse response)
    {
        if (Matches(response.Request))
        {
            responses++;
            status = response.Status;
        }
    }

    /// <summary>Counts network failure without retaining browser error text.</summary>
    private void Failed(object? sender, IRequest request)
    {
        if (Matches(request))
        {
            failures++;
        }
    }

    /// <summary>Records whether the expected destination actually committed.</summary>
    private void Navigated(object? sender, IFrame frame)
    {
        if (frame == page.MainFrame && Matches(frame.Url))
        {
            committed = true;
        }
    }

    /// <summary>Records the expected document's DOM milestone.</summary>
    private void Dom(object? sender, IPage value)
    {
        if (Matches(value.Url))
        {
            dom = true;
        }
    }

    /// <summary>Records the expected document's original load milestone.</summary>
    private void Loaded(object? sender, IPage value)
    {
        if (Matches(value.Url))
        {
            loaded = true;
            targetLoaded.TrySetResult();
        }
    }

    /// <summary>Joins the load observation armed before activation, then verifies the actual document, response and exact location.</summary>
    private async Task RequirePageAsync(string heading, CancellationToken token)
    {
        await targetLoaded.Task.WaitAsync(NavigationTimeout, token);
        Assert.Equal(1, requests);
        Assert.True(requestedByGet);
        Assert.Equal(1, responses);
        Assert.Equal(SuccessfulResponse, status);
        Assert.Equal(0, failures);
        Assert.True(committed && dom && loaded && Matches(page.Url));
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = heading,
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Detaches before reporting scalar facts; a diagnostic sink cannot replace the original test failure.</summary>
    public void Dispose()
    {
        page.Request -= Request;
        page.Response -= Response;
        page.RequestFailed -= Failed;
        page.FrameNavigated -= Navigated;
        page.DOMContentLoaded -= Dom;
        page.Load -= Loaded;
        try
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Format(CultureInfo.InvariantCulture, Report,
                requests, responses, status, failures, committed, dom, loaded, Matches(page.Url)));
        }
        catch (Exception) { /* Preserve the original browser outcome. */ }
    }
}
