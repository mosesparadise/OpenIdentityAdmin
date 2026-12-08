using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.GovernedRoleWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks the original human session and native access-token binding independently of current cookie identity and submitted form fields.</summary>
internal static class GovernedRoleSourceEvidence
{
    private const string RoleApi = "/api/v1/roles/", Permission = "permission", Other = "audit.read", Bearer = "Bearer", Media = "application/json";

    /// <summary>Using the proper form requires the exact admitted session and a still-valid original access-token entry.</summary>
    internal static async Task RequireOriginalAsync(ApplicationHttpFixture test)
    {
        var actor = test.Environment.Issuer.Account;
        var role = await GrantState.RoleIdAsync(actor, GrantCases.Auditor);
        var revision = await GovernedRoleEvidence.RevisionAsync(test);
        var tag = await ReadAsync(test, role, true, true);
        var handle = await PrepareAsync(test, role, false, tag, false);
        var form = await FormAsync(test, handle);
        await RejectOtherSessionAsync(test, handle);
        var code = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(actor.Journey);
        var altered = new Dictionary<string, string>(form, StringComparer.Ordinal) { [Permission] = Other };
        using var changed = await SubmitAsync(test, altered, code);
        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Id == test.AccessEntryId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, OpenIddictConstants.Statuses.Revoked), TestContext.Current.CancellationToken));
        using var denied = await SubmitAsync(test, form, code);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await GovernedRoleEvidence.RequireStateAsync(test, role, revision, true, []);
    }

    /// <summary>Authenticates the same named operator again with a separate cookie jar; the new session cannot open another session's intent.</summary>
    private static async Task RejectOtherSessionAsync(ApplicationHttpFixture test, string handle)
    {
        var cookies = new CookieContainer();
        var environment = test.Environment;
        var actor = environment.Issuer.Account;
        using var browser = ApplicationHttpFixture.Client(environment.Profile.ClientUri, cookies);
        using var issuer = ApplicationHttpFixture.Client(environment.Profile.Issuer, cookies);
        await ApplicationHttpFixture.SignInBrowserAsync(environment, browser, issuer, actor.Journey.Lease.Username, actor.Password,
            () => IssuerContinuationProviderFixture.PrepareStableCodeAsync(actor.Journey));
        using var denied = await issuer.GetAsync(QueryHelpers.AddQueryString(ConfirmPath, Intent, handle), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    /// <summary>Uses an actually issued machine token and a real reviewed ETag to check that the management API still requires the human profile.</summary>
    internal static async Task RequireMachineAsync(ApplicationHttpFixture test, string access)
    {
        var role = await GrantState.RoleIdAsync(test.Environment.Issuer.Account, GrantCases.Auditor);
        var path = RoleApi + Uri.EscapeDataString(role) + Suffix;
        using var read = await test.DirectGetAsync(path, credential: access);
        await UserDirectoryHttpTests.RequireProblemAsync(read, HttpStatusCode.Unauthorized);
        using var request = new HttpRequestMessage(HttpMethod.Put, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { permission = Grant, add = false }), Encoding.UTF8, Media)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access);
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(await ReadAsync(test, role, true, true)));
        using var denied = await test.Api.SendAsync(request, TestContext.Current.CancellationToken);
        await UserDirectoryHttpTests.RequireProblemAsync(denied, HttpStatusCode.Unauthorized);
    }
}
