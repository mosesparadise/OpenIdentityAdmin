using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Reads one page from the configured management API with a server-held credential and strict projection bounds.</summary>
internal static class UserDirectoryTransport
{
    private static readonly UpperInvariantLookupNormalizer Names = new();

    /// <summary>Accepts only validated public user pages from the fixed API route.</summary>
    internal static Task<UserPage> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token) =>
        DirectoryTransport.SendAsync(client, target, UserDirectoryRules.ApiPath, access, query, Parse, token);

    /// <summary>Requires the requested page, unique finite accounts and a normalized literal username prefix.</summary>
    internal static UserPage Parse(byte[] bytes, ApplicationListQuery query)
    {
        var page = ApplicationJson.Parse<UserPage>(bytes);
        var prefix = Names.NormalizeName(query.Search);
        if (page.Page != query.Page || page.PageSize != query.PageSize || page.ExpiresAt.Offset != TimeSpan.Zero ||
            page.Items is null || page.Items.Count > query.PageSize || page.HasMore && page.Items.Count != query.PageSize ||
            page.Items.Any(item => item is null || !UserDirectoryRules.IsValid(item) || !Names.NormalizeName(item.UserName).StartsWith(prefix, StringComparison.Ordinal)) ||
            page.Items.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != page.Items.Count)
        {
            throw new InvalidDataException();
        }
        return page;
    }
}
