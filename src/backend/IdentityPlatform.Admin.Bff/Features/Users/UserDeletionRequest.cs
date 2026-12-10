using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http.Features;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Admits one canonical deletion observation or bodyless conditional command without accepting arbitrary job destinations.</summary>
internal sealed record UserDeletionRequest(string Id, UserDeletionAction Action, string? Version)
{
    private const string Separator = "/", Idempotency = "Idempotency-Key";
    internal bool Write => Action is UserDeletionAction.Delete or UserDeletionAction.Resume;
    internal HttpMethod Method => Action == UserDeletionAction.Delete ? HttpMethod.Delete : Action == UserDeletionAction.Resume ? HttpMethod.Post : HttpMethod.Get;
    internal string ApiPath => UserDirectoryRules.ApiPath + Suffix;
    private string Suffix => Separator + Uri.EscapeDataString(Id) + (Action switch
    {
        UserDeletionAction.Review => AccountDeletionRules.ReviewSuffix,
        UserDeletionAction.Status => AccountDeletionRules.JobSuffix,
        UserDeletionAction.Resume => AccountDeletionRules.JobSuffix + AccountDeletionRules.ResumeSuffix,
        UserDeletionAction.Delete => string.Empty,
        _ => throw new InvalidDataException()
    });

    /// <summary>Checks the route-selected method, original raw path and strong precondition before reading any server-held credential.</summary>
    internal static async Task<UserDeletionRequest> ReadAsync(HttpContext http, string id, UserDeletionAction action)
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var input = new UserDeletionRequest(id, action, null);
        IdentityWriteRequest.RequireTarget(http, input.Method, UserDirectoryRules.BrowserPath + input.Suffix);
        var version = UserProfileRequest.ReadVersion(http.Request, input.Write);
        await EmptyAsync(http, input.Write);
        return input with
        {
            Version = version
        };
    }

    /// <summary>Rejects framing, JSON/form payloads, unsupported replay headers and missing or duplicate mutation proofs.</summary>
    private static async Task EmptyAsync(HttpContext http, bool write)
    {
        var request = http.Request;
        if (request.Headers.ContainsKey(Idempotency) || request.ContentType is not null || request.ContentLength is not (null or 0) ||
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true || !await BrowserLoginRequest.EmptyAsync(http))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var proof = request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader];
        if (write ? proof is not { Count: 1 } || proof[0] is not { Length: > 0 and <= BrowserRequestPolicy.ValueLength } : proof.Count != 0)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Issues proof only on the fixed bodyless deletion-purpose route without accepting a conditional or replay header.</summary>
    internal static Task ProofAsync(HttpContext http)
    {
        IdentityWriteRequest.RequireTarget(http, HttpMethod.Get, UserDirectoryRules.BrowserPath + AccountDeletionRules.ReviewSuffix + UserProfileRequest.Antiforgery);
        UserProfileRequest.ReadVersion(http.Request, required: false);
        return EmptyAsync(http, write: false);
    }
}

/// <summary>Fixes the permitted role of each deletion route before any user input is parsed.</summary>
internal enum UserDeletionAction
{
    Review, Delete, Status, Resume
}
