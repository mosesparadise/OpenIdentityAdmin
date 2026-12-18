using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Composition;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Planner = IdentityPlatform.Migrator.Features.AuditRetention.Setup;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Ensure the explicit dry run stays separate from migrations and uses only a validated policy.</summary>
public sealed class AuditRetentionConfigurationTests
{
    private const string Days = "AuditRetention:Days", Command = "audit-retention-plan", Operation = "Operation";
    private const string Provider = "Database:Provider", Postgres = "PostgreSql", Provision = "LocalDevelopment:ProvisionRuntimeRoles";
    private const string Platform = "ConnectionStrings:platform", Sessions = "ConnectionStrings:adminsessions";
    private const string Connection = "Host=localhost;Database=unused", Invalid = "private-canary";
    private static readonly string[] Dependencies =
    [
        "ApplicationCloneAuditDetail.AuditId", "ApplicationConsentAudit.AuditId", "ApplicationGrantApproval.AuditId",
        "ApplicationGrantAudit.AuditId", "ApplicationKeyAuditDetail.AuditId", "ApplicationLifecycleAuditDetail.AuditId",
        "ApplicationRetirement.AuditId", "CatalogueDeletion.AdmissionAuditId", "CatalogueDeletion.CompletionAuditId",
        "RolePermissionAuditDetail.AuditId", "SubjectGrantApproval.AuditId"
    ];

    /// <summary>Use the proposed audit period only for an absent option and honor both supported boundaries.</summary>
    [Theory]
    [InlineData(null, 365)]
    [InlineData("1", 1)]
    [InlineData("36500", 36500)]
    public void Given_ValidPeriod_When_Planning_Then_ThePolicyIsExplicit(string? value, int expected)
    {
        var config = new ConfigurationManager();
        if (value is not null)
        {
            config[Days] = value;
        }
        Assert.Equal(expected, Planner.ReadDays(config));
    }

    /// <summary>Reject ambiguous, unsafe or unbounded values without disclosing configuration material.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData(" 30")]
    [InlineData("36501")]
    [InlineData("2147483648")]
    [InlineData(Invalid)]
    public void Given_InvalidPeriod_When_Parsed_Then_NoFallbackIsUsed(string raw)
    {
        var config = new ConfigurationManager { [Days] = raw };
        var exception = Assert.Throws<ArgumentException>(() => Planner.ReadDays(config));
        Assert.DoesNotContain(Invalid, exception.Message);
    }

    /// <summary>Prevent the existing default upgrade command from replacing a selected dry run on reload.</summary>
    [Fact]
    public async Task Given_SelectionChanges_When_Executing_Then_TheReadOnlyOperationIsPinned()
    {
        var builder = Create();
        builder.AddConfigurations().ConfigureServices();
        using var host = builder.Build();
        builder.Configuration[Operation] = null;
        builder.Configuration[Days] = Invalid;
        Assert.Equal(MigratorOperation.Retention, host.Services.GetRequiredService<SelectedCommand>().Operation);
        Assert.Equal(1, await host.RunApplicationAsync());
    }

    /// <summary>The planner must require both stores and must never initialize runtime roles.</summary>
    [Fact]
    public void Given_ProvisioningOrMissingSessions_When_Planning_Then_CompositionRefuses()
    {
        var builder = Create();
        builder.Configuration[Provision] = bool.TrueString;
        Assert.Throws<ArgumentException>(() => builder.AddConfigurations());
        var missing = Create();
        missing.Configuration[Sessions] = null;
        Assert.ThrowsAny<ArgumentException>(() => missing.AddConfigurations().ConfigureServices());
    }

    /// <summary>New relationships must trigger a review of retention holds, including relationships that would silently cascade.</summary>
    [Theory]
    [InlineData("PostgreSql", "Host=localhost;Database=unused")]
    [InlineData("SqlServer", "Server=localhost;Database=unused;Integrated Security=true;Encrypt=true")]
    public async Task Given_AuditModels_When_DependenciesChange_Then_TheReviewedInventoryMustMatch(string provider, string connection)
    {
        var builder = Create();
        builder.Configuration[Provider] = provider;
        builder.Configuration[Platform] = builder.Configuration[Sessions] = connection;
        builder.AddConfigurations().ConfigureServices();
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var audit = platform.Model.FindEntityType(typeof(SecurityAuditIntent))!;
        var actual = audit.GetReferencingForeignKeys().SelectMany(key => key.Properties.Select(property =>
            key.DeclaringEntityType.ClrType.Name + Separator + property.Name));
        Assert.Equal(Dependencies.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
        Assert.Empty(sessions.Model.FindEntityType(typeof(AdminSessionAudit))!.GetReferencingForeignKeys());
        Assert.Empty(sessions.Model.FindEntityType(typeof(Infrastructure.Features.Sessions.Browser.BrowserSessionAudit))!.GetReferencingForeignKeys());
    }

    private const string Separator = ".";

    /// <summary>Use isolated configuration and an unused local database for command validation.</summary>
    private static HostApplicationBuilder Create()
    {
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration[Operation] = Command;
        builder.Configuration[Provider] = Postgres;
        builder.Configuration[Platform] = Connection;
        builder.Configuration[Sessions] = Connection;
        return builder;
    }
}
