using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Reads one page from the configured management API with a server-held credential and strict projection bounds.</summary>
internal static class RoleDirectoryTransport
{
    private static readonly UpperInvariantLookupNormalizer Names = new();

    /// <summary>Accepts only validated public role pages from the fixed API route.</summary>
    internal static Task<RolePage> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token) =>
        DirectoryTransport.SendAsync(client, target, RoleDirectoryRules.ApiPath, access, query, Parse, token);

    /// <summary>Requires the requested page, unique finite roles and a normalized literal role name prefix.</summary>
    internal static RolePage Parse(byte[] bytes, ApplicationListQuery query)
    {
        var page = ApplicationJson.Parse<RolePage>(bytes);
        var prefix = Names.NormalizeName(query.Search);
        if (page.Page != query.Page || page.PageSize != query.PageSize || page.ExpiresAt.Offset != TimeSpan.Zero ||
            page.Items is null || page.Items.Count > query.PageSize || page.HasMore && page.Items.Count != query.PageSize ||
            page.Items.Any(item => item is null || !RoleDirectoryRules.IsValid(item) || !Names.NormalizeName(item.Name).StartsWith(prefix, StringComparison.Ordinal)) ||
            page.Items.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != page.Items.Count)
        {
            throw new InvalidDataException();
        }
        return page;
    }
}
