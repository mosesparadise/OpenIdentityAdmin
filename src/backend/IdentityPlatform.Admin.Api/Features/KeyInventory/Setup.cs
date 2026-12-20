using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.KeyInventory;
using IdentityPlatform.Infrastructure.Features.Protection;

namespace IdentityPlatform.Admin.Api.Features.KeyInventory;

/// <summary>Read a public issuer report only within a live management authorization.</summary>
internal static class Setup
{
    private const string Operation = "GetKeyInventory", Summary = "Inspect issuer certificates, configured roles and expiry alerts";
    private const string Invalid = "Invalid inventory request.", SignIn = "Sign in required.";
    private const string Forbidden = "Inventory access denied.", Unavailable = "Issuer inventory unavailable.";

    /// <summary>Expose only the versioned read, with no client-supplied issuer or storage selection.</summary>
    internal static IEndpointRouteBuilder MapKeyInventory(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(Inventory.Route, (Func<HttpContext, Task>)ReadAsync)
            .WithName(Operation).WithSummary(Summary).Produces<InventoryReport>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }

    /// <summary>Reject all input before acquiring authority. Keep unavailable, stale and malformed reports indistinguishable.</summary>
    internal static Task ReadAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, Inventory.ApiPath, collection: false);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        var report = await ApiDirectoryRead.ProjectAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            profile, clock, ApiReadResource.KeyInventory, (services, _, expiry, token) =>
            {
                token.ThrowIfCancellationRequested();
                var directory = services.GetRequiredService<IConfiguration>()[InventoryFile.Setting];
                return Task.FromResult(InventoryFile.Read(directory, profile.Issuer, clock.GetUtcNow().ToUnixTimeSeconds(), expiry));
            }, budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, report, StatusCodes.Status200OK, null, budget, () => report.ExpiresAt > clock.GetUtcNow());
    }, status => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    });
}
