using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;

/// <summary>Use the existing application-purpose browser proof and one fixed downstream evaluation command.</summary>
internal static class EvaluationEndpoint
{
    /// <summary>Check the target and confirmation before acquiring a server credential. Never repeat an ambiguous write.</summary>
    internal static Task EvaluateAsync(HttpContext http, string id) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!DashboardRules.Identifier(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        IdentityWriteRequest.RequireTarget(http, HttpMethod.Post, EvaluationRequest.Path(id, true));
        var tags = http.Request.Headers.IfMatch;
        if (tags.Count != 1 || EvaluationRequest.Parse(id, tags[0]) is not { } command)
        {
            throw new ApplicationProxyRejected(tags.Count == 0 ? StatusCodes.Status428PreconditionRequired : StatusCodes.Status412PreconditionFailed);
        }
        await IdentityWriteRequest.BodyAsync<EvaluationConfirmation>(http, input => input.Confirmed);
        await IdentityBrowserProof.SendAsync(http, budget, clock, BrowserMutationPurpose.Applications,
            (transport, access, token) => transport.EvaluateAsync(access, command, token),
            (receipt, expiry) => receipt with { ExpiresAt = expiry }, StatusCodes.Status200OK);
    });
}
