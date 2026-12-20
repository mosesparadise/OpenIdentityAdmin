using System.Data.Common;
using System.Text.Json;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using Checker = IdentityPlatform.Migrator.Features.ConfigurationHealth.Setup;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercise native registration projections, exact catalogue joins and the operator process on migrated engines.</summary>
public sealed class ConfigurationHealthTests
{
    private const string Canary = "private-canary", Platform = "Platform", Command = "check-configuration";
    private const string Page = "ConfigurationHealth__Page", Invalid = "01", Reserved = "IDENTITYPLATFORM-Pilot";
    private const string Failure = "Configuration health check failed. Check Platform read access, migration history and registration data.";
    private const string Rejected = "Invalid migration configuration. Check operation, provider and required connections.";
    private const string Name = "orders.read", Resource = "orders-api", Display = "Orders", Owner = "Operations", Consent = "Read orders";
    private const string Wrong = "orders.Read", Missing = "unavailable", Alias = "orders-Api";
    private const string Permission = OpenIddictConstants.Permissions.Prefixes.Scope;
    private const string Unsafe = "http://private-canary.example/callback", Safe = "https://client.example/callback";
    private const string Excess = """{"tkn_lft:act":"01:00:00"}""";
    private const long Now = 1700000000, Future = 4102444800;
    private const int InvalidOption = 2, EmptyPage = 2;
    private const string ScopeIssue = "InvalidScopeReference";
    private static readonly string[] AllRules = ["UnsafeRedirect", "MissingPkce", "ExpiredCredential", "ExcessiveTokenLifetime", ScopeIssue];
    private static readonly Clock Time = new();

    /// <summary>Verify fresh reports, no writes or raw metadata, independent pages and a failed read without partial results.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ConfigurationDrift_When_CheckingPlatform_Then_OnlyCurrentManagedFindingsAreReported(string provider)
    {
        var probe = new ProjectionProbe();
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, prior: true, configure: services =>
            services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(probe)));
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var command = new HandoffCommand(provider, db.Database.GetConnectionString()!, Canary, Guid.NewGuid());
        var prior = await db.Database.GetAppliedMigrationsAsync(token);
        Assert.Empty(await command.RunAsync(Platform, Command, 1, token, Failure));
        Assert.Equal(prior, await db.Database.GetAppliedMigrationsAsync(token));
        await fixture.MigrateAsync(null);
        var (app, policy) = Register(db);
        var (_, retired) = Register(db);
        await db.SaveChangesAsync(token);
        policy.Enabled = retired.Enabled = false;
        retired.Retired = true;
        await db.SaveChangesAsync(token);
        await RequireReportAsync(fixture, provider, command, policy.ApplicationId);
        Assert.True(probe.Observed);
        await RequireResolutionAsync(fixture, db, app, policy);
        var original = app.ClientId;
        app.ClientId = Reserved;
        await db.SaveChangesAsync(token);
        Assert.Empty(await command.RunAsync(Platform, Command, 1, token, Failure));
        app.ClientId = original;
        await RequirePagesAsync(fixture, db, app);
        Assert.Empty(await command.RunAsync(Platform, Command, InvalidOption, token, Rejected, new()
        {
            [Page] = Invalid
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Checker.CheckAsync(fixture.Services, 0, Time, new CancellationToken(true)));
    }

    /// <summary>The real process must produce the exact allowlisted shape and leave the Platform store unchanged.</summary>
    private static async Task RequireReportAsync(ManagedSchemaFixture fixture, string provider, HandoffCommand command, string id)
    {
        var before = await fixture.SnapshotAsync(provider);
        var report = await Checker.CheckAsync(fixture.Services, 0, Time, fixture.Token);
        Assert.Equal(Now, report.ObservedAt);
        Assert.Equal(1, report.Examined);
        Assert.False(report.HasMore);
        Assert.Equal(0, report.Page);
        var finding = Assert.Single(report.Findings);
        Assert.Equal(id, finding.ApplicationId);
        Assert.Equal(AllRules, finding.Rules);
        var text = await command.RunAsync(Platform, Command, 0, fixture.Token);
        var actual = JsonSerializer.Deserialize<ConfigurationReport>(text, JsonSerializerOptions.Web)!;
        Assert.True(text.Trim() == JsonSerializer.Serialize(report with
        {
            ObservedAt = actual.ObservedAt
        }, JsonSerializerOptions.Web));
        var after = await fixture.SnapshotAsync(provider);
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Keys, key => Assert.True(before[key].SequenceEqual(after[key])));
    }

    /// <summary>Only an exact enabled chain clears the last finding. Recheck after each individual dependency change.</summary>
    private static async Task RequireResolutionAsync(ManagedSchemaFixture fixture, PlatformDbContext db,
        OpenIddictEntityFrameworkCoreApplication app, ApplicationPolicy policy)
    {
        app.RedirectUris = Json(Safe);
        app.Requirements = Json(OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange);
        app.Permissions = Json(Permission + Name);
        app.Settings = null;
        policy.CredentialExpiresAt = Future;
        var audience = new ApiAudience { Id = Key(), Resource = Resource, DisplayName = Display, Owner = Owner };
        var scope = new OpenIddictEntityFrameworkCoreScope { Id = Key(), Name = Name, DisplayName = Display, Resources = Json(Resource) };
        var binding = new ScopePolicy { ScopeId = scope.Id, Kind = CatalogueRules.Api, ConsentText = Consent, Disclosure = CatalogueRules.None };
        db.AddRange(audience, scope, binding);
        await RequireScopeAsync(fixture, db, true);
        binding.Enabled = false;
        await RequireScopeAsync(fixture, db, false);
        binding.Enabled = true;
        audience.Enabled = false;
        await RequireScopeAsync(fixture, db, false);
        audience.Enabled = true;
        scope.Resources = Json(Alias);
        await RequireScopeAsync(fixture, db, false);
        scope.Resources = Json(Resource);
        app.Permissions = Json(Permission + Wrong);
        await RequireScopeAsync(fixture, db, false);
        app.Permissions = Json(Permission + Name);
        await RequireScopeAsync(fixture, db, true);
    }

    /// <summary>Always open a separate reader against committed data.</summary>
    private static async Task RequireScopeAsync(ManagedSchemaFixture fixture, PlatformDbContext db, bool eligible)
    {
        await db.SaveChangesAsync(fixture.Token);
        var report = await Checker.CheckAsync(fixture.Services, 0, Time, fixture.Token);
        if (eligible)
        {
            Assert.Empty(report.Findings);
            return;
        }
        Assert.Equal([ScopeIssue], Assert.Single(report.Findings).Rules);
    }

    /// <summary>One lookahead gives disjoint pages over a stable set, with no retired or duplicate row.</summary>
    private static async Task RequirePagesAsync(ManagedSchemaFixture fixture, PlatformDbContext db, OpenIddictEntityFrameworkCoreApplication app)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal) { app.Id! };
        app.Requirements = null;
        for (var index = 0; index < ConfigurationReport.PageSize; index++)
        {
            ids.Add(Register(db).Policy.ApplicationId);
        }
        await db.SaveChangesAsync(fixture.Token);
        var first = await Checker.CheckAsync(fixture.Services, 0, Time, fixture.Token);
        var last = await Checker.CheckAsync(fixture.Services, 1, Time, fixture.Token);
        Assert.Equal(ConfigurationReport.PageSize, first.Examined);
        Assert.True(first.HasMore);
        Assert.Equal(1, last.Examined);
        Assert.False(last.HasMore);
        Assert.All(first.Findings.Concat(last.Findings), item => Assert.True(ids.Remove(item.ApplicationId)));
        Assert.Empty(ids);
        var empty = await Checker.CheckAsync(fixture.Services, EmptyPage, Time, fixture.Token);
        Assert.Equal(0, empty.Examined);
        Assert.False(empty.HasMore);
    }

    /// <summary>Seed independent violations without generating a working credential.</summary>
    internal static (OpenIddictEntityFrameworkCoreApplication App, ApplicationPolicy Policy) Register(PlatformDbContext db)
    {
        var id = Key();
        var app = new OpenIddictEntityFrameworkCoreApplication
        {
            Id = id,
            ClientId = Key(),
            ClientSecret = Canary,
            DisplayName = Canary,
            RedirectUris = Json(Unsafe),
            Settings = Excess,
            Permissions = Json(Permission + Missing)
        };
        var policy = new ApplicationPolicy
        {
            ApplicationId = id,
            Revision = 1,
            CredentialRevision = 1,
            CredentialIssuedAt = Now - 1,
            CredentialExpiresAt = Now,
            ObservedAt = Now
        };
        db.AddRange(app, policy);
        return (app, policy);
    }

    /// <summary>Match native generated IDs.</summary>
    private static string Key() => Guid.NewGuid().ToString();

    /// <summary>Use the native one-element array shape.</summary>
    private static string Json(string value) => JsonSerializer.Serialize(new[] { value });

    /// <summary>Inspect application SELECTs without recording SQL or values. Seed writes run outside the probe.</summary>
    private sealed class ProjectionProbe : DbCommandInterceptor
    {
        private const string Applications = "OpenIddictApplications", Select = "SELECT";
        private const string Secret = "ClientSecret", Keys = "JsonWebKeySet", Properties = "Properties";
        internal bool Observed
        {
            get; private set;
        }

        /// <summary>Require a real transaction and no credential or arbitrary property materialization.</summary>
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith(Select, StringComparison.OrdinalIgnoreCase) &&
                command.CommandText.Contains(Applications, StringComparison.Ordinal))
            {
                Assert.NotNull(command.Transaction);
                Assert.DoesNotContain(Secret, command.CommandText, StringComparison.Ordinal);
                Assert.DoesNotContain(Keys, command.CommandText, StringComparison.Ordinal);
                Assert.DoesNotContain(Properties, command.CommandText, StringComparison.Ordinal);
                Observed = true;
            }
            return ValueTask.FromResult(result);
        }
    }

    private sealed class Clock : TimeProvider
    {
        /// <summary>Exercise equality at the exact expiration second.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }
}
