using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Api.Features.ConfigurationHealth;

/// <summary>Accept a single conditional, confirmed application evaluation with no caller-selected rule logic.</summary>
internal static class EvaluationEndpoint
{
    /// <summary>Authenticate and return only a bounded acknowledgement after the atomic operation completes.</summary>
    internal static Task EvaluateAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var command = await InputAsync(http, id);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var expiry = await EvaluationOperation.ExecuteAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(),
            identity, command, http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
        await ApplicationHttpBoundary.PublishAsync(http, new EvaluationReceipt(id, expiry), StatusCodes.Status200OK, null, budget,
            () => expiry > clock.GetUtcNow());
    });

    /// <summary>Parse exact path, strong precondition and strict JSON before acquiring data access.</summary>
    private static async Task<EvaluationRequest> InputAsync(HttpContext http, string id)
    {
        if (!DashboardRules.Identifier(id))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        try
        {
            var (body, tag) = await ApplicationMutationInput.ReadAsync(http, EvaluationRequest.Path(id, false), HttpMethods.Post, true,
                raw => EvaluationRequest.Parse(id, raw) is not null);
            EvaluationRequest.RequireConfirmation(body);
            return EvaluationRequest.Parse(id, tag)!;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }
}
