using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Reads native Identity and audit rows from a new context after each completed HTTP transaction.</summary>
internal static class AccountEditorEvidence
{
    internal const string Created = "UserCreated";
    internal const string Updated = "UserProfileUpdated";
    private const string AccountType = "User";
    private const string Successful = "Accepted";

    /// <summary>Observes native normalizations, confirmation, stamp and credential absence for the specific stable subject.</summary>
    internal static async Task<PlatformUser> ReadAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var user = await db.Users.AsNoTracking().SingleAsync(row => row.Id == id, token);
        Assert.Null(user.PasswordHash);
        Assert.False(user.TwoFactorEnabled);
        Assert.False(await db.Set<AdministratorEnrollment>().AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.Set<AdministratorAuthentication>().AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserRoles.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserTokens.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserLogins.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserClaims.AnyAsync(row => row.UserId == id, token));
        Assert.Equal(user.UserName!.ToUpperInvariant(), user.NormalizedUserName);
        Assert.Equal(user.Email?.ToUpperInvariant(), user.NormalizedEmail);
        Assert.False(string.IsNullOrEmpty(user.SecurityStamp));
        Assert.False(string.IsNullOrEmpty(user.ConcurrencyStamp));
        return user;
    }

    /// <summary>Sets an independently confirmed test address as a precondition for the edit and reads the resulting public validator again.</summary>
    internal static async Task ConfirmAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.Users.Where(row => row.Id == id)
            .ExecuteUpdateAsync(change => change.SetProperty(row => row.EmailConfirmed, true), TestContext.Current.CancellationToken));
    }

    /// <summary>Checks the exact finite audit event set using the authenticated actor ID and stable target ID independently of HTTP output.</summary>
    internal static async Task RequireAuditsAsync(ApplicationHttpFixture test, string id, params string[] events)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var actor = test.Environment.Issuer.Account.ActorId;
        var rows = await db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.TargetId == id).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(events.Order(StringComparer.Ordinal), rows.Select(row => row.Event).Order(StringComparer.Ordinal));
        Assert.All(rows, row =>
        {
            Assert.Equal(actor, row.ActorId);
            Assert.Equal(AccountType, row.ActorType);
            Assert.Equal(AccountType, row.TargetType);
            Assert.Equal(Successful, row.Outcome);
            Assert.NotEqual(Guid.Empty, row.CorrelationId);
        });
        Assert.Equal(rows.Count, rows.Select(row => row.CorrelationId).Distinct().Count());
    }

    /// <summary>Makes the ordinary account a reserved-role member without creating administrator enrollment material.</summary>
    internal static async Task AddReservedRoleAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var role = await db.Roles.SingleAsync(row => row.Name == GrantCases.Identity, token);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role.Id });
        await db.SaveChangesAsync(token);
    }
}

/// <summary>Fails only the selected account audit save inside the real provider transaction, after fixture creation has completed.</summary>
internal sealed class AccountEditorAuditFault : SaveChangesInterceptor
{
    private const string Failure = "Synthetic account audit write failure.";
    internal bool DropSuspension
    {
        get; set;
    }
    internal string? ArmedEvent
    {
        get; set;
    }
    internal string? ArmedOutcome
    {
        get; set;
    }
    internal int Fired
    {
        get; private set;
    }

    /// <summary>Requires a tracked audit for the armed operation before simulating audit persistence failure.</summary>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (ArmedEvent is not null && eventData.Context!.ChangeTracker.Entries<SecurityAuditIntent>()
            .Any(entry => entry.State == EntityState.Added && entry.Entity.Event == ArmedEvent &&
                (ArmedOutcome is null || entry.Entity.Outcome == ArmedOutcome)))
        {
            Fired++;
            if (DropSuspension)
            {
                var marker = Assert.Single(eventData.Context.ChangeTracker.Entries<ConsentSuspension>());
                marker.State = EntityState.Deleted;
                return ValueTask.FromResult(result);
            }
            throw new InvalidOperationException(Failure);
        }
        return ValueTask.FromResult(result);
    }
}
