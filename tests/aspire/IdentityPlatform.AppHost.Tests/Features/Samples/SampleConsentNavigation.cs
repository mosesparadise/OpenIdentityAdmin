using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AppHost.Tests.Features.Samples;

/// <summary>Classifies document traffic during the sample consent redirect without recording URLs or protocol data.</summary>
internal sealed class SampleConsentNavigation
{
    private const string Callback = SampleBrowserJourney.Address + "callback";
    private const string HomeRequired = "The sample callback completed without returning to the sample home.";
    private const string HomeResponseRequired = "The sample home required its own successful document response.";
    private const string ConsentPath = "/account/application/sign-in";
    private const string AuthorizePath = "/connect/authorize";
    private static readonly Uri Consent = new(SampleCloneJourney.Issuer, ConsentPath);
    private static readonly Uri Authorize = new(SampleCloneJourney.Issuer, AuthorizePath);
    private static readonly CompositeFormat Summary = CompositeFormat.Parse(
        " Sample navigation requested={0}, failed={1}, page={2}, consent={3}, authorize={4}, callback={5}, home={6}, parsed={7}, loaded={8}, callbackFields={9}.");
    private volatile Route requested;
    private volatile Route failed;
    private readonly int[] statuses = new int[Enum.GetValues<Route>().Length];
    private volatile CallbackFields callbackFields;
    private volatile bool homeParsed;
    private volatile bool homeLoaded;

    /// <summary>Observes the existing one-click, exact-destination operation and detaches all listeners even on a timeout.</summary>
    internal static Task SubmitAsync(IPage page, ILocator allow, string destination) => ObserveAsync(page, async evidence =>
    {
        await LocalDemoNavigation.SubmitAsync(page, allow, address => address == destination || evidence.IsCallbackDocument(address));
        Assert.True(page.Url == destination, HomeRequired);
        Assert.Equal((int)HttpStatusCode.Found, evidence.Status(Route.Callback));
        Assert.Equal(CallbackFields.Code | CallbackFields.State, evidence.callbackFields);
    });

    /// <summary>Requires the true sample home document after one direct navigation, including when replaying a former run's cookies.</summary>
    internal static Task OpenHomeAsync(IPage page) => ObserveAsync(page, async _ =>
    {
        var response = await page.GotoAsync(SampleBrowserJourney.Address);
        Assert.NotNull(response);
        Assert.True(response.Url == SampleBrowserJourney.Address && page.Url == SampleBrowserJourney.Address, HomeResponseRequired);
        Assert.Equal((int)HttpStatusCode.OK, response.Status);
    });

    /// <summary>Records only known routes, document events and statuses for the single operation instead of recording browser messages or cookies.</summary>
    private static async Task ObserveAsync(IPage page, Func<SampleConsentNavigation, Task> operation)
    {
        var evidence = new SampleConsentNavigation();
        page.Request += evidence.Requested;
        page.Response += evidence.Responded;
        page.RequestFailed += evidence.Failed;
        page.DOMContentLoaded += evidence.Parsed;
        page.Load += evidence.Loaded;
        try
        {
            await operation(evidence);
        }
        catch (Exception error)
        {
            error.Data[typeof(SampleConsentNavigation)] = evidence.Capture(page.Url);
            throw;
        }
        finally
        {
            page.Request -= evidence.Requested;
            page.Response -= evidence.Responded;
            page.RequestFailed -= evidence.Failed;
            page.DOMContentLoaded -= evidence.Parsed;
            page.Load -= evidence.Loaded;
        }
    }

    /// <summary>A terminal callback document signals denial. A redirect response must continue to the sample home.</summary>
    private bool IsCallbackDocument(string address)
    {
        var status = Status(Route.Callback);
        return Classify(address) == Route.Callback && (status >= (int)HttpStatusCode.BadRequest ||
            status >= (int)HttpStatusCode.OK && status < (int)HttpStatusCode.MultipleChoices);
    }

    /// <summary>Formats only the private typed snapshot attached to a sample navigation failure, ignoring other exception data.</summary>
    internal static string Describe(Exception error) => error.Data[typeof(SampleConsentNavigation)] is Snapshot s
        ? string.Format(CultureInfo.InvariantCulture, Summary, s.Requested, s.Failed, s.Page, s.Consent, s.Authorize, s.Callback, s.Home, s.Parsed, s.Loaded, s.Fields)
        : string.Empty;

    /// <summary>Freezes only the navigation state and HTTP statuses of the four expected routes.</summary>
    private Snapshot Capture(string address) => new(requested, failed, Classify(address),
        Status(Route.Consent), Status(Route.Authorize), Status(Route.Callback), Status(Route.Home), homeParsed, homeLoaded, callbackFields);

    /// <summary>Reads zero for an unobserved route or its most recent native HTTP response status.</summary>
    private int Status(Route route) => Volatile.Read(ref statuses[(int)route]);

    /// <summary>Reduces a navigation address to a known origin and route, discarding query, fragment and unknown paths.</summary>
    internal static Route Classify(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return Route.Other;
        }
        var path = uri.GetLeftPart(UriPartial.Path);
        return path switch
        {
            SampleBrowserJourney.Address => Route.Home,
            Callback => Route.Callback,
            _ when path == Consent.AbsoluteUri => Route.Consent,
            _ when path == Authorize.AbsoluteUri => Route.Authorize,
            _ => Route.Other
        };
    }

    /// <summary>Recognizes only the native parameter names. Unknown names and every value stay outside the snapshot.</summary>
    internal static CallbackFields ReadCallbackFields(string address)
    {
        var fields = CallbackFields.None;
        foreach (var parameter in new QueryStringEnumerable(new Uri(address).Query))
        {
            var field = parameter.DecodeName().Span switch
            {
                OpenIddictConstants.Parameters.Code => CallbackFields.Code,
                OpenIddictConstants.Parameters.Error => CallbackFields.Error,
                OpenIddictConstants.Parameters.State => CallbackFields.State,
                _ => CallbackFields.None
            };
            if ((fields & field) != CallbackFields.None)
            {
                fields |= CallbackFields.Repeated;
            }
            fields |= field;
        }
        return fields;
    }

    /// <summary>Ignores navigations whose frame the browser has not exposed yet.</summary>
    private static bool IsMainNavigation(object? sender, IRequest request)
    {
        if (!request.IsNavigationRequest || sender is not IPage page)
        {
            return false;
        }
        try
        {
            return request.Frame == page.MainFrame;
        }
        catch (PlaywrightException) { return false; }
    }

    /// <summary>Records the latest document request without retaining the request object.</summary>
    private void Requested(object? sender, IRequest request)
    {
        if (IsMainNavigation(sender, request))
        {
            requested = Classify(request.Url);
            if (requested == Route.Callback)
            {
                callbackFields = ReadCallbackFields(request.Url);
            }
        }
    }

    /// <summary>Pairs the status with the originating document route, including redirects.</summary>
    private void Responded(object? sender, IResponse response)
    {
        if (IsMainNavigation(sender, response.Request))
        {
            Volatile.Write(ref statuses[(int)Classify(response.Url)], response.Status);
        }
    }

    /// <summary>Records the failed document route without reading the browser's failure text.</summary>
    private void Failed(object? sender, IRequest request)
    {
        if (IsMainNavigation(sender, request))
        {
            failed = Classify(request.Url);
        }
    }

    /// <summary>Records DOM readiness only for the sample home document.</summary>
    private void Parsed(object? sender, IPage page) => homeParsed |= Classify(page.Url) == Route.Home;

    /// <summary>Records completion of the home document load under the existing navigation deadline.</summary>
    private void Loaded(object? sender, IPage page) => homeLoaded |= Classify(page.Url) == Route.Home;

    internal enum Route
    {
        None, Consent, Authorize, Callback, Home, Other
    }

    [Flags]
    internal enum CallbackFields
    {
        None = 0, Code = 1, Error = 2, State = 4, Repeated = 8
    }

    private sealed record Snapshot(Route Requested, Route Failed, Route Page, int Consent, int Authorize, int Callback, int Home, bool Parsed, bool Loaded, CallbackFields Fields);
}
