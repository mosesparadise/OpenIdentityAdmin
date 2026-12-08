using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Core.Features.Roles;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.AuthServer.Features.Accounts.RolePermissions;

/// <summary>Accepts only the issuer's canonical review navigation and its two distinct native form shapes.</summary>
internal static class RolePermissionRequest
{
    internal const string Path = "/account/administrator/roles/permissions/confirm";
    private const string QueryPrefix = "?Intent=";
    private const string Action = "Action";
    private const string Review = "Review";
    private const string Confirm = "Confirm";
    private const string Cancel = "Cancel";
    private const string TokenHeader = "RequestVerificationToken";
    private const string FetchSite = "Sec-Fetch-Site";
    private const string SameOrigin = "same-origin";

    /// <summary>Reads only a literal single lowercase handle on a bodyless HTTPS navigation.</summary>
    internal static async Task<string?> ReadAsync(HttpContext http)
    {
        var request = http.Request;
        var handle = request.Query[BrowserAccountProfile.Intent];
        return HttpMethods.IsGet(request.Method) && handle is [var value] && RolePermissionRules.IsHandle(value) &&
            Exact(http, Path + QueryPrefix + value) && request.QueryString.Value == QueryPrefix + value &&
            request.ContentLength is null or 0 && !request.Headers.ContainsKey(HeaderNames.TransferEncoding) &&
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody != true &&
            await request.Body.ReadAsync(new byte[1], http.RequestAborted) == 0 ? value : null;
    }

    /// <summary>Separates cancellation from password and six-digit authenticator verification after native antiforgery validation.</summary>
    internal static async Task<RolePermissionForm?> FormAsync(HttpContext http, BrowserAccountProfile profile)
    {
        if (!Exact(http, Path) || http.Request.QueryString.HasValue || http.Request.Headers.ContainsKey(TokenHeader) ||
            http.Request.Headers.TryGetValue(FetchSite, out var site) && (site.Count != 1 || site[0] != SameOrigin))
        {
            return null;
        }
        var form = await BrowserAccountRequest.FormAsync(http, profile, BrowserAccountProfile.Intent, Review, Action);
        if (form is not null)
        {
            return RolePermissionRules.IsHandle(form[BrowserAccountProfile.Intent][0]) && form[Action][0] == Cancel
                ? new(form[BrowserAccountProfile.Intent][0]!, form[Review][0]!, null, null) : null;
        }
        form = await BrowserAccountRequest.FormAsync(http, profile, BrowserAccountProfile.Intent, Review, Action, AdministratorBrowser.Password, AdministratorBrowser.Code);
        if (form is null || form[Action][0] != Confirm || !RolePermissionRules.IsHandle(form[BrowserAccountProfile.Intent][0]) ||
            form[AdministratorBrowser.Password][0] is not { Length: <= AdministratorBrowser.PasswordLength } password ||
            form[AdministratorBrowser.Code][0] is not { Length: AdministratorPolicy.CodeDigits } code || !code.All(char.IsAsciiDigit))
        {
            return null;
        }
        return new(form[BrowserAccountProfile.Intent][0]!, form[Review][0]!, password, code);
    }

    /// <summary>Rejects bearer credentials, encoded or aliased targets and compressed request bodies before admission.</summary>
    private static bool Exact(HttpContext http, string target) => http.Request.IsHttps && !http.Request.PathBase.HasValue &&
        http.Request.Path.Value == Path && !http.Request.Headers.ContainsKey(HeaderNames.Authorization) &&
        !http.Request.Headers.ContainsKey(HeaderNames.ContentEncoding) &&
        (http.Features.Get<IHttpRequestFeature>()?.RawTarget is not { Length: > 0 } raw || raw == target);

}

/// <summary>Holds only the exact validated issuer form during this request. Cancellation has no credential fields.</summary>
internal sealed class RolePermissionForm(string handle, string review, string? password, string? code)
{
    internal string Handle => handle;
    internal string Review => review;
    internal string? Password => password;
    internal string? Code => code;
}
