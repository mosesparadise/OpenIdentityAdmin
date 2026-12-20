using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.Admin.Bff.Features.KeyInventory;

/// <summary>Read a public issuer report only within a live management authorization.</summary>
internal static class Setup
{
    private const string Operation = "GetBrowserKeyInventory", Summary = "Inspect issuer certificates, configured roles and expiry alerts";
    private const string Invalid = "Invalid inventory request.", SignIn = "Sign in required.";
    private const string Forbidden = "Inventory access denied.", Unavailable = "Issuer inventory unavailable.";

    /// <summary>Expose only the versioned read, with no client-supplied issuer or storage selection.</summary>
    internal static IEndpointRouteBuilder MapKeyInventoryProxy(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(Inventory.Route, (Func<HttpContext, Task>)ReadAsync)
            .WithName(Operation).WithSummary(Summary).Produces<InventoryReport>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }

    /// <summary>Keep same-origin admission, the fixed API destination and both generation checks under one budget.</summary>
    internal static Task ReadAsync(HttpContext http) => DirectoryProxy.ReadAsync<InventoryReport, TimeProvider>(http, async () =>
    {
        await DirectoryProxy.RequireAsync(http, Inventory.BrowserPath);
        if (http.Request.QueryString.HasValue)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        return http.RequestServices.GetRequiredService<TimeProvider>();
    }, (transport, access, clock, token) => transport.ReadInventoryAsync(access, clock, token),
        (report, expiry) => report with { ExpiresAt = expiry }, status => status switch
        {
            StatusCodes.Status400BadRequest => Invalid,
            StatusCodes.Status401Unauthorized => SignIn,
            StatusCodes.Status403Forbidden => Forbidden,
            _ => Unavailable
        });
}
