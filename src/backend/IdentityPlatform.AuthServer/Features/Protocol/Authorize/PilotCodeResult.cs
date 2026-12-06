using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace IdentityPlatform.AuthServer.Features.Protocol.Authorize;

/// <summary>Serializes final authorization-code creation with account disablement on the issuer's native transaction.</summary>
internal sealed class PilotCodeResult(LocalIdentitySession observed) : IResult
{
    /// <summary>Rechecks the committed session under the pilot gate before allowing OpenIddict to generate the authorization and code.</summary>
    public async Task ExecuteAsync(HttpContext http)
    {
        var database = http.RequestServices.GetRequiredService<PlatformDbContext>();
        var token = http.RequestAborted;
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        await PilotProtocolGate.AcquireAsync(database, token);
        var eligibility = http.RequestServices.GetRequiredService<PilotEligibility>();
        var session = await eligibility.SessionAsync(observed.Id, observed.UserId, token);
        if (session is null || session.SecurityStamp != observed.SecurityStamp)
        {
            await ProtocolError.Create(OpenIddictConstants.Errors.AccessDenied).ExecuteAsync(http);
            return;
        }
        await Results.SignIn(PilotEligibility.Principal(session), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme).ExecuteAsync(http);
        await transaction.CommitAsync(token);
    }
}
