using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks indirect device polling ownership through the native authorization relationship using an actual registered device client.</summary>
internal sealed record DeletionDeviceWindows(string Owned, string Other, string OwnedAuthorization, string OtherAuthorization)
{
    private const string Route = "/device-registrations", Id = "id";
    private const string Registration = """{"clientId":"deletion-window-device","displayName":"Deletion verification display"}""";

    /// <summary>Creates a real device application, then persists independently addressable polling windows for the target and its same-mailbox neighbour.</summary>
    internal static async Task<DeletionDeviceWindows> SeedAsync(ApplicationHttpFixture test, string subject, string peer)
    {
        var token = TestContext.Current.CancellationToken;
        using var response = await test.CatalogueAsync(HttpMethod.Post, ApplicationHttpFixture.ApiCollection + Route, Registration);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var app = json.RootElement.GetProperty(Id).GetString();
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var policy = await db.Set<ApplicationPolicy>().SingleAsync(row => row.ApplicationId == app, token);
        var grants = db.Set<OpenIddictEntityFrameworkCoreAuthorization>();
        var application = await db.Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(row => row.Id == app, token);
        var target = Authorization(application, subject);
        var independent = Authorization(application, peer);
        grants.AddRange(target, independent);
        var now = test.Now.ToUnixTimeSeconds();
        var owned = DevicePollingWindow.Start(Guid.NewGuid().ToString(), policy, now);
        owned.NativeAuthorizationId = target.Id;
        var other = DevicePollingWindow.Start(Guid.NewGuid().ToString(), policy, now);
        other.NativeAuthorizationId = independent.Id;
        db.AddRange(owned, other);
        await db.SaveChangesAsync(token);
        return new(owned.Digest, other.Digest, target.Id!, independent.Id!);
    }

    /// <summary>Constructs a distinct valid permanent authorization for the registered device application and exact human subject.</summary>
    private static OpenIddictEntityFrameworkCoreAuthorization Authorization(OpenIddictEntityFrameworkCoreApplication application, string subject) =>
        new()
        {
            Id = Guid.NewGuid().ToString(),
            Application = application,
            Subject = subject,
            Status = Statuses.Valid,
            Type = AuthorizationTypes.Permanent
        };

    /// <summary>Requires the subject-owned window to be absent while the exact independent window and its still-valid grant survive.</summary>
    internal async Task RequireAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var windows = db.Set<DevicePollingWindow>();
        Assert.False(await windows.AnyAsync(row => row.Digest == Owned, token));
        Assert.Equal(OtherAuthorization, await windows.Where(row => row.Digest == Other).Select(row => row.NativeAuthorizationId).SingleAsync(token));
        var grants = db.Set<OpenIddictEntityFrameworkCoreAuthorization>();
        Assert.Equal(Statuses.Revoked, await grants.Where(row => row.Id == OwnedAuthorization).Select(row => row.Status).SingleAsync(token));
        Assert.Equal(Statuses.Valid, await grants.Where(row => row.Id == OtherAuthorization)
            .Select(row => row.Status).SingleAsync(token));
    }
}
