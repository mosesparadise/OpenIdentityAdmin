using System.Net;
using System.Net.Http.Headers;
using IdentityPlatform.Admin.Bff.Features.Access;
using IdentityPlatform.Admin.Bff.Features.ApplicationGrants;
using IdentityPlatform.Admin.Bff.Features.Audit;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Catalogue;
using IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Admin.Bff.Features.Documentation;
using IdentityPlatform.Admin.Bff.Features.KeyInventory;
using IdentityPlatform.Admin.Bff.Features.Roles;
using IdentityPlatform.Admin.Bff.Features.Users;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Core.Features.KeyInventory;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Sends one bounded request to the fixed HTTPS API with only the protected session's credential.</summary>
internal sealed class ApplicationProxyTransport : IDisposable
{
    /// <summary>Read a complete inventory only from the fixed management origin.</summary>
    internal Task<InventoryReport> ReadInventoryAsync(BrowserAccessCredential access, TimeProvider clock, CancellationToken token) =>
        DirectoryTransport.FetchAsync(client, new Uri(target, Inventory.ApiPath), access,
            bytes => InventoryTransport.Parse(bytes, clock.GetUtcNow()), token);

    /// <summary>Send one confirmed evaluation to the configured resource.</summary>
    internal Task<EvaluationReceipt> EvaluateAsync(BrowserAccessCredential access, EvaluationRequest command, CancellationToken token) =>
        DashboardTransport.EvaluateAsync(client, target, access, command, token);

    /// <summary>Read a validated application health page from the fixed management origin.</summary>
    internal Task<DashboardPage> ReadHealthAsync(BrowserAccessCredential access, DashboardQuery query, CancellationToken token) =>
        DirectoryTransport.FetchAsync(client, new UriBuilder(new Uri(target, DashboardRules.ApiPath)) { Query = query.Query }.Uri,
            access, bytes => DashboardTransport.Parse(bytes, query), token);

    /// <summary>Request one authenticated platform audit page at the fixed management origin.</summary>
    internal Task<AuditPage> ReadAuditAsync(BrowserAccessCredential access, AuditQuery query, CancellationToken token) =>
        AuditTransport.ReadAsync(client, target, access, query, token);

    /// <summary>Check the same bearer against the fixed live audit authority endpoint.</summary>
    internal Task<SessionAuditAccess> ReadSessionAuditAccessAsync(BrowserAccessCredential access, CancellationToken token) =>
        DirectoryTransport.FetchAsync(client, new Uri(target, SessionAuditRules.Path), access, ApplicationJson.Parse<SessionAuditAccess>, token);

    /// <summary>Reads one bounded access projection using the fixed API origin.</summary>
    internal Task<AccessPage> ReadAccessAsync(BrowserAccessCredential access, string route, AccessQuery query, CancellationToken token) =>
        AccessTransport.ReadAsync(client, target, access, route, query, token);

    /// <summary>Submits one confirmed withdrawal without retries.</summary>
    internal Task<RevokedAccess> RevokeAccessAsync(BrowserAccessCredential access, string id, RevokeAccess input, CancellationToken token) =>
        AccessTransport.SendAsync(client, target, access, id, input, token);

    /// <summary>Read the latest subject decision set or a particular job.</summary>
    internal Task<SubjectReview> SubjectAsync(BrowserAccessCredential access, SubjectQuery query, CancellationToken token) =>
        SubjectTransport.ReadAsync(client, target, access, query, token);

    /// <summary>Submit a single reviewed subject command.</summary>
    internal Task<SubjectReview> SubjectAsync(BrowserAccessCredential access, Guid key, SubjectRevocation input, CancellationToken token) =>
        SubjectTransport.SubmitAsync(client, target, access, key, input, token);

    private const string VersionRoot = "/api/v1";

    private const string RootPath = "/";
    private const string InvalidDestination = "Invalid management API destination.";
    private const string ApiPath = "/api/v1/applications";
    private const string JsonType = "application/json";
    private const string Bearer = "Bearer";
    private const int HeaderKilobytes = 16;
    private readonly Uri target;
    private readonly HttpClient client;

    /// <summary>Rejects noncanonical destinations and owns a redirect-free, cookie-free transport with no automatic retries.</summary>
    internal ApplicationProxyTransport(Uri origin)
    {
        if (!origin.IsAbsoluteUri || origin.Scheme != Uri.UriSchemeHttps || origin.UserInfo.Length != 0 || origin.Query.Length != 0 ||
            origin.Fragment.Length != 0 || origin.AbsolutePath != RootPath)
        {
            throw new ArgumentException(InvalidDestination);
        }
        target = new(origin, ApiPath);
        client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, MaxResponseHeadersLength = HeaderKilobytes })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    /// <summary>Injects only a retained credential and finite encoded query, then projects the bounded response without forwarding headers.</summary>
    internal async Task<(int Status, ApplicationPage? Page)> ReadAsync(BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token, bool retired = false)
    {
        var uri = ListUri(retired ? new Uri(target, VersionRoot + ApplicationRetirementRules.ListPath) : target, query);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return ((int)response.StatusCode, null);
        }
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != JsonType ||
            response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes)
        {
            return (StatusCodes.Status503ServiceUnavailable, null);
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        var page = ApplicationJson.Parse<ApplicationPage>(bytes);
        return IsValid(page, query) ? (StatusCodes.Status200OK, page) : (StatusCodes.Status503ServiceUnavailable, null);
    }

    /// <summary>Requires the requested page and exact finite safe records, without trusting upstream schema annotations.</summary>
    private static bool IsValid(ApplicationPage? page, ApplicationListQuery query) => page is not null && page.Page == query.Page &&
        page.PageSize == query.PageSize && page.Items is not null && page.Items.Count <= query.PageSize &&
        (!page.HasNextPage || page.Items.Count == query.PageSize) && page.Items.All(item => item is not null && ApplicationProjection.IsValid(item)) &&
        page.Items.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() == page.Items.Count;

    /// <summary>Encodes the same validated search and paging grammar for fixed management collection endpoints.</summary>
    internal static string ListUri(Uri collection, ApplicationListQuery query) => QueryHelpers.AddQueryString(collection.AbsoluteUri,
        new Dictionary<string, string?>
        {
            [ApplicationListQuery.SearchParameter] = query.Search,
            [ApplicationListQuery.PageParameter] = query.Page.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [ApplicationListQuery.SizeParameter] = query.PageSize.ToString(System.Globalization.CultureInfo.InvariantCulture)
        });

    /// <summary>Passes the existing redirect-free transport and fixed API origin to the read-only directory.</summary>
    internal Task<UserPage> ReadUsersAsync(BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token) =>
        UserDirectoryTransport.SendAsync(client, target, access, query, token);

    /// <summary>Passes the existing redirect-free transport and fixed API origin to the read-only directory.</summary>
    internal Task<RolePage> ReadRolesAsync(BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token) =>
        RoleDirectoryTransport.SendAsync(client, target, access, query, token);

    /// <summary>Sends a bounded profile action through the configured fixed HTTPS origin and server-held credential.</summary>
    internal Task<UserProfileResponse> UserProfileAsync(BrowserAccessCredential access, UserProfileRequest input, CancellationToken token) =>
        UserProfileTransport.SendAsync(client, target, access, input, token);

    /// <summary>Reads or changes membership once at the selected canonical account endpoint.</summary>
    internal async Task<(UserRoleMemberships Details, string Tag)> MembershipAsync(string path, BrowserAccessCredential access,
        string id, RoleAssignment? assignment, string? version, bool remove, CancellationToken token)
    {
        using var request = AccountTransport.Request(assignment is null ? HttpMethod.Get : HttpMethod.Post, target, path, access, assignment, version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest ||
            assignment is not null && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        var (details, tag) = await AccountTransport.ReadAsync<UserRoleMemberships>(response, HttpStatusCode.OK, token);
        if (!details.IsValid(id) || details.ExpiresAt.Offset != TimeSpan.Zero ||
            assignment is not null && (tag == version || details.Roles.Any(role => role.Id == assignment.RoleId) == remove))
        {
            throw new InvalidDataException();
        }
        return (details, tag);
    }

    /// <summary>Sends one reviewed account operation and validates its bound response and action-specific version.</summary>
    internal async Task<(TDetails Details, string Tag)> AccountActionAsync<TInput, TDetails>(string path, BrowserAccessCredential access,
        TInput? input, string? version, Func<TDetails, bool> valid, CancellationToken token) where TInput : class where TDetails : class
    {
        using var request = AccountTransport.Request(input is null ? HttpMethod.Get : HttpMethod.Post, target, path, access, input, version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest ||
            input is not null && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        var (details, tag) = await AccountTransport.ReadAsync<TDetails>(response, HttpStatusCode.OK, token);
        var invalidVersion = input is RequestUserRecovery ? tag != version : input is not null && tag == version;
        if (!valid(details) || invalidVersion)
        {
            throw new InvalidDataException();
        }
        return (details, tag);
    }

    /// <summary>Submits a single custom-role creation to the configured management API.</summary>
    internal Task<CreatedRole> CreateRoleAsync(BrowserAccessCredential access, RoleCreation input, CancellationToken token) =>
        RoleCreationTransport.SendAsync(client, target, access, input, token);

    /// <summary>Shares the fixed redirect-free owner with independently governed role permission review and preparation.</summary>
    internal Task<RolePermissionResult> RolePermissionsAsync(BrowserAccessCredential access, RolePermissionRequest input, CancellationToken token) =>
        RolePermissionTransport.SendAsync(client, target, access, input, token);

    /// <summary>Sends one canonical deletion operation through the fixed cookie-free and redirect-free API transport.</summary>
    internal Task<UserDeletionResult> UserDeletionAsync(BrowserAccessCredential access, UserDeletionRequest input, CancellationToken token) =>
        UserDeletionTransport.SendAsync(client, target, access, input, token);

    private const string IfMatchHeader = "If-Match";

    /// <summary>Forwards only code-owned method/path/media, current server bearer and canonical precondition; neither cookies nor retries are enabled.</summary>
    internal async Task<ApplicationProxyResult> WriteAsync(BrowserAccessCredential access, ApplicationMutationRequest mutation, CancellationToken token)
    {
        if (mutation.Action == ApplicationProxyAction.Retire)
        {
            throw new InvalidDataException();
        }
        using var request = new HttpRequestMessage(mutation.Method, new Uri(target, mutation.Path));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        if (mutation.Version is { } version)
        {
            request.Headers.TryAddWithoutValidation(IfMatchHeader, version);
        }
        request.Content = new ReadOnlyMemoryContent(mutation.Body);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonType);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or
            HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            return new((int)response.StatusCode, null, null, null);
        }
        var expected = ApplicationMutationRequest.IsRegistration(mutation.Action) || mutation.Action == ApplicationProxyAction.Clone ? HttpStatusCode.Created : HttpStatusCode.OK;
        if (response.StatusCode != expected || response.Content.Headers.ContentType?.MediaType != JsonType || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes || response.Headers.ETag?.ToString() is not { } tag || !ApplicationVersion.IsCanonical(tag))
        {
            return new(StatusCodes.Status503ServiceUnavailable, null, null, null);
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        return ApplicationProxyResult.Parse(bytes, tag, mutation, (int)expected);
    }

    /// <summary>Reads one encoded resource from the fixed API and discards every upstream header except a validated aggregate version.</summary>
    internal async Task<ApplicationProxyResult> DetailsAsync(BrowserAccessCredential access, string id, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(target.AbsoluteUri + RootPath + Uri.EscapeDataString(id)));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            return new((int)response.StatusCode, null, null, null);
        }
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != JsonType ||
            response.Content.Headers.ContentEncoding.Count != 0 || response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes)
        {
            return new(StatusCodes.Status503ServiceUnavailable, null, null, null);
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        return ApplicationProxyResult.ParseDetails(bytes, id, response.Headers.ETag?.ToString());
    }

    /// <summary>Reads documentation authority only through the fixed HTTPS origin and server-held bearer.</summary>
    internal Task<DocumentationResult> DocumentAsync(BrowserAccessCredential access, CancellationToken token) =>
        DocumentationTransport.ReadAsync(client, target, access, token);

    /// <summary>Shares the fixed redirect-free transport owner with the finite catalogue feature, never a caller-selected destination.</summary>
    internal Task<CatalogueProxyResult> CatalogueAsync(BrowserAccessCredential access, CatalogueProxyRequest input, CancellationToken token) =>
        CatalogueTransport.SendAsync(client, target, access, input, token);

    /// <summary>Shares the fixed transport owner with the explicit scope-assignment subresource; no caller supplies a destination.</summary>
    internal Task<ApplicationScopesResult> ScopesAsync(BrowserAccessCredential access, string id, ApplicationMutationRequest? mutation, CancellationToken token) =>
        ApplicationScopesTransport.SendAsync(client, target, access, id, mutation, token);

    /// <summary>Restrict policy review and confirmation to the same application service.</summary>
    internal Task<ConsentResult> ConsentAsync(BrowserAccessCredential access, string id, ApplicationMutationRequest? mutation, bool accessPolicy, CancellationToken token) =>
        ConsentTransport.SendAsync(client, target, access, id, mutation, accessPolicy, token);

    /// <summary>Sends the distinct terminal admission through the same fixed redirect-free owner with its own exact acceptance contract.</summary>
    internal Task<ApplicationRetirementProxyResult> RetireAsync(BrowserAccessCredential access, ApplicationMutationRequest input, CancellationToken token) =>
        ApplicationRetirementTransport.SendAsync(client, target, access, input, token);

    /// <summary>Disposes pooled transport when the owning host stops; response/request owners are joined by each awaited read.</summary>
    public void Dispose() => client.Dispose();

    /// <summary>Sends a closed parsed grant operation once, validating finite status, framing and response identity without forwarding arbitrary headers.</summary>
    internal async Task<GrantProxyResult> GrantsAsync(BrowserAccessCredential access, GrantProxyRequest input, CancellationToken token)
    {
        using var request = new HttpRequestMessage(input.Mutation ? HttpMethod.Post : HttpMethod.Get, new Uri(target, input.Path));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        if (input.Mutation)
        {
            request.Headers.TryAddWithoutValidation(IfMatchHeader, input.Version);
            request.Headers.TryAddWithoutValidation(GrantRevocationRules.KeyHeader, input.Key);
            request.Content = new ReadOnlyMemoryContent(input.Body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonType);
        }
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound ||
            input.Mutation && response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            return new((int)response.StatusCode);
        }
        if (response.StatusCode != (input.Mutation ? HttpStatusCode.Accepted : HttpStatusCode.OK) || response.Content.Headers.ContentType?.MediaType != JsonType ||
            response.Content.Headers.ContentEncoding.Count != 0 || response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes)
        {
            return new(StatusCodes.Status503ServiceUnavailable);
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        if (response.Content.Headers.ContentLength is { } length && bytes.Length != length)
        {
            throw new InvalidDataException();
        }
        return GrantProxyResult.Parse(bytes, input, response.Headers.ETag?.ToString(), response.Headers.Location?.OriginalString);
    }
}
