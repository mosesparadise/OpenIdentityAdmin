using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Maintains independent native account candidates and reads committed admission, audit and OpenIddict evidence.</summary>
internal static class OrdinarySessionCandidates
{
    private const string Password = OrdinarySessionAdmissionTests.Password, Started = "OrdinarySessionStarted";
    private const string CandidateCreation = "The native fixture did not create the requested candidate.";
    private const string RoleName = "ordinary-account-role", Authority = "users.read";

    /// <summary>Creates a real Identity password and confirmed local test mailbox as a precondition for ordinary credential and reset tests.</summary>
    internal static async Task<string> SeedAsync(BrowserHttpsFixture host, string name, string? fixedId = null, bool hasPassword = true)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var user = new PlatformUser { UserName = name, Email = RecoveryMailbox.Address, EmailConfirmed = true, LockoutEnabled = true };
        if (fixedId is not null)
        {
            user.Id = fixedId;
        }
        var result = hasPassword ? await manager.CreateAsync(user, Password) : await manager.CreateAsync(user);
        Assert.True(result.Succeeded, CandidateCreation);
        return user.Id;
    }

    /// <summary>Counts all stored ordinary rows and only committed successful admission events for the selected subject.</summary>
    internal static async Task RequireCountsAsync(BrowserHttpsFixture host, string id, int rows, int starts)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(rows, await db.Set<LocalIdentitySession>().CountAsync(row => row.UserId == id && row.Id.StartsWith(OrdinarySessionPolicy.Prefix), token));
        Assert.Equal(starts, await db.Set<SecurityAuditIntent>().CountAsync(row => row.ActorId == id && row.TargetId == id && row.Event == Started, token));
    }

    /// <summary>Checks stored native account class, credential and lockout restrictions by invoking the production issuer service with real passwords.</summary>
    internal static async Task RequireProtectedAsync(BrowserHttpsFixture host)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<OrdinarySessionService>();
        var token = TestContext.Current.CancellationToken;
        var lease = host.Issuer.Account.Journey.Lease;
        var bootstrap = await db.Set<AdministratorBootstrapReceipt>().AsNoTracking().Select(row => row.UserId).SingleAsync(token);
        var pilot = await db.Set<PilotManifest>().AsNoTracking().SingleAsync(token);
        await RequireDeniedAsync(host, service, bootstrap, lease.Username, lease.Password);
        await RequireDeniedAsync(host, service, pilot.UserId, pilot.UserName, lease.Password);
        const string Machine = "ordinary-machine", Empty = "ordinary-no-password", Enrollment = "ordinary-enrolling", Closed = "ordinary-closed";
        var machine = await SeedAsync(host, Machine, MachineClientRules.Subject(Machine));
        await RequireDeniedAsync(host, service, machine, Machine, Password);
        var empty = await SeedAsync(host, Empty, hasPassword: false);
        await RequireDeniedAsync(host, service, empty, Empty, Password, hasPassword: false);
        var enrollment = await SeedAsync(host, Enrollment);
        var closed = await SeedAsync(host, Closed);
        db.Add(new AdministratorEnrollment { UserId = enrollment });
        db.Add(new ClosedAccountSubject { SubjectId = closed });
        await db.SaveChangesAsync(token);
        const string Specialist = "ordinary-specialist";
        var specialist = await SeedAsync(host, Specialist);
        var role = await db.Roles.Where(row => row.Name == GrantCases.Identity).Select(row => row.Id).SingleAsync(token);
        db.Add(new IdentityUserRole<string> { UserId = specialist, RoleId = role });
        await db.SaveChangesAsync(token);
        await RequireDeniedAsync(host, service, specialist, Specialist, Password);
        await RequireDeniedAsync(host, service, enrollment, Enrollment, Password);
        await RequireDeniedAsync(host, service, closed, Closed, Password);
        await RequireNativeStateAsync(host, db, service, token);
        await RequireRoleAsync(host, db, service, token);
    }

    /// <summary>Changes one native eligibility fact at a time and proves that restoring the eligible state admits the same credential.</summary>
    private static async Task RequireNativeStateAsync(BrowserHttpsFixture host, PlatformDbContext db, OrdinarySessionService service, CancellationToken token)
    {
        const string Name = "ordinary-eligibility";
        var id = await SeedAsync(host, Name);
        var row = db.Users.Where(user => user.Id == id);
        await row.ExecuteUpdateAsync(set => set.SetProperty(user => user.LockoutEnabled, false), token);
        await RequireDeniedAsync(host, service, id, Name, Password);
        await row.ExecuteUpdateAsync(set => set.SetProperty(user => user.LockoutEnabled, true).SetProperty(user => user.TwoFactorEnabled, true), token);
        await RequireDeniedAsync(host, service, id, Name, Password);
        var until = host.Issuer.Account.Journey.Clock.GetUtcNow().AddMinutes(1);
        await row.ExecuteUpdateAsync(set => set.SetProperty(user => user.TwoFactorEnabled, false).SetProperty(user => user.LockoutEnd, until), token);
        await RequireDeniedAsync(host, service, id, Name, Password);
        await row.ExecuteUpdateAsync(set => set.SetProperty(user => user.LockoutEnd, (DateTimeOffset?)null), token);
        Assert.True(await service.SignInAsync(Name, Password, null, token) is not null);
    }

    /// <summary>Contrasts an ordinary custom-role member with the same member after the role acquires one native permission.</summary>
    private static async Task RequireRoleAsync(BrowserHttpsFixture host, PlatformDbContext db, OrdinarySessionService service, CancellationToken token)
    {
        const string Name = "ordinary-role-member";
        var id = await SeedAsync(host, Name);
        var role = new IdentityRole { Name = RoleName, NormalizedName = RoleName.ToUpperInvariant() };
        db.Add(role);
        db.Add(new IdentityUserRole<string> { UserId = id, RoleId = role.Id });
        await db.SaveChangesAsync(token);
        var original = await service.SignInAsync(Name, Password, null, token);
        Assert.True(original is not null && await service.GetUsernameAsync(original, token) == Name);
        db.Add(new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = AdministratorPermissions.ClaimType, ClaimValue = Authority });
        await db.SaveChangesAsync(token);
        Assert.True(await service.SignInAsync(Name, Password, null, token) is null);
        Assert.True(await service.GetUsernameAsync(original, token) is null);
        await RequireCountsAsync(host, id, 1, 1);
    }

    /// <summary>Requires denial without a new row or successful audit; assertion output cannot contain an accidental credential.</summary>
    private static async Task RequireDeniedAsync(BrowserHttpsFixture host, OrdinarySessionService service, string id, string name, string password, bool hasPassword = true)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Users.AsNoTracking().SingleAsync(row => row.Id == id, TestContext.Current.CancellationToken);
        Assert.True(user.UserName == name);
        if (hasPassword)
        {
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<PlatformUser>>();
            Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash!, password));
        }
        else
        {
            Assert.True(user.PasswordHash is null);
        }
        Assert.True(await service.SignInAsync(name, password, null, TestContext.Current.CancellationToken) is null);
        await RequireCountsAsync(host, id, 0, 0);
    }

    /// <summary>Creates valid unrelated and same-subject grants plus their native refresh entries before admission and sign-out.</summary>
    internal static async Task<Dictionary<string, (string Grant, string Subject)>> CreateGrantsAsync(BrowserHttpsFixture host, string id)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Dictionary<string, (string Grant, string Subject)> ids = [];
        foreach (var subject in new[] { id, host.Issuer.Account.ActorId })
        {
            var grant = new OpenIddictEntityFrameworkCoreAuthorization
            {
                Id = Guid.NewGuid().ToString(),
                Subject = subject,
                Status = Statuses.Valid,
                Type = AuthorizationTypes.Permanent
            };
            var token = new OpenIddictEntityFrameworkCoreToken
            {
                Id = Guid.NewGuid().ToString(),
                Subject = subject,
                Status = Statuses.Valid,
                Type = TokenTypeIdentifiers.RefreshToken,
                Authorization = grant
            };
            db.AddRange(grant, token);
            ids.Add(token.Id, (grant.Id, subject));
        }
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ids;
    }

    /// <summary>Re-reads the previously selected linked refresh entries and their authorizations through an independent database context.</summary>
    internal static async Task RequireGrantsAsync(BrowserHttpsFixture host, Dictionary<string, (string Grant, string Subject)> expected, string? revokedSubject = null)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var ids = expected.Keys.ToArray();
        var rows = await db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking().Where(row => ids.Contains(row.Id!))
            .Select(row => new { row.Id, row.Subject, row.Status, GrantId = row.Authorization!.Id, GrantSubject = row.Authorization.Subject, GrantStatus = row.Authorization.Status })
            .ToArrayAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ids.Length, rows.Length);
        Assert.All(rows, row =>
        {
            var original = expected[row.Id!];
            Assert.Equal((original.Grant, original.Subject, original.Subject), (row.GrantId, row.GrantSubject, row.Subject));
            var status = original.Subject == revokedSubject ? Statuses.Revoked : Statuses.Valid;
            Assert.Equal(status, row.Status);
            Assert.Equal(status, row.GrantStatus);
        });
    }
}
