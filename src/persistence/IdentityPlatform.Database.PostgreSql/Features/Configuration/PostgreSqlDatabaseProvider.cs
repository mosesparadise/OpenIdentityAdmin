using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Database.PostgreSql;

/// <summary>Registers the existing PostgreSql implementation without changing its schemas or migration identities.</summary>
/// <example><code>var providers = new DatabaseProviders(new PostgreSqlDatabaseProvider());
/// services.AddIdentityPersistence(providers.Select(configuredProvider), runtimeConnection);</code></example>
public sealed class PostgreSqlDatabaseProvider : IRelationalDatabaseProvider
{
    public const string Identifier = "PostgreSql";
    private const string EfName = "Npgsql.EntityFrameworkCore.PostgreSQL";
    private const string DesignConnection = "Host=localhost;Database=design_time_only";
    private const string MigrationAssembly = "IdentityPlatform.Migrations.PostgreSql";
    private const int CommandSeconds = 30;
    private static readonly IReadOnlyList<string> PlatformMigrations = Array.AsReadOnly<string>(["20261010012841_InitialPlatform", "20261010134307_FirstPartyLogin", "20261011131900_BrowserInteractionBudget", "20261012110309_AdministratorBootstrap", "20261012180735_AdministratorFactors", "20261012204719_AdministratorJourneys", "20261012231221_AdministratorRecovery", "20261013132308_AdministratorAuthority", "20261017224010_AdministratorProtocol", "20261023223630_AdministratorIssuerContinuation", "20261026113929_BrowserAuditCorrelation", "20261030100418_ManagedApplications", "20261105000917_ApplicationLifecycle", "20261105154538_ApplicationGrantRevocation", "20261107135812_PilotProtocolGate", "20261107191539_ScopeAudienceCatalogue", "20261114000928_ManagedScopePolicy", "20261114231736_ApplicationCloning", "20261115013945_ApplicationRetirement", "20261121010753_ManagedClientProfiles", "20261127234604_ManagedBrowserOrigins", "20261128003643_ManagedDevicePollingAndClientKeys", "20261128100434_ManagedDeviceHumanInteraction", "20261128214721_ManagedKeyAuditRevision", "20261206193220_OrdinaryAccountRecovery", "20261208202147_GovernedRolePermissions", "20261210114329_ControlledAccountDeletion", "20261210221312_OrdinaryIssuerSession", "20261212032248_OptionalPublicRegistration", "20261212183221_SelfServiceReset", "20261213010708_AdministratorPasskeys", "20261214131734_RememberedConsent", "20261215074026_ConsentPreapprovalPermission", "20261215115215_ExplicitApplicationConsent", "20261215145033_ConsentAdministration", "20261215194725_ConsentSuspension", "20261216102854_OfflineAccessAuthority", "20261216123544_OfflineGrants", "20261217080017_SubjectRevocation", "20261218074727_AuditInvestigation", "20261218133716_AuditDelivery", "20261219230931_ConfigurationFindings"]);
    private static readonly IReadOnlyList<string> SessionMigrations = Array.AsReadOnly<string>(["20261010011921_InitialSessions", "20261015123931_ProtectedSessionTickets", "20261017224013_AdministratorClientStateBudget", "20261024000243_BrowserSessionCoordination", "20261026113952_BrowserAuditCorrelation", "20261218115441_SessionAuditInvestigation", "20261218133732_AuditDelivery"]);
    public string Id => Identifier;
    public string EfProviderName => EfName;
    public string DesignTimeConnection => DesignConnection;
    public IDatabaseModelDialect Model { get; } = new PostgreSqlModelDialect();
    public IDatabaseConnectionPolicy Connections { get; } = new PostgreSqlConnectionPolicy();
    public ILocalDatabaseProvisioner LocalProvisioning { get; } = new PostgreSqlLocalProvisioner();

    /// <summary>Uses existing history/assembly identities and command bounds without execution retries.</summary>
    /// <example><code>options.UseDatabaseProvider(provider, connection, DatabaseStore.Platform);</code></example>
    public void Configure(DbContextOptionsBuilder options, string connection, DatabaseStore store)
    {
        ArgumentNullException.ThrowIfNull(options);
        Connections.Validate(connection);
        options.UseNpgsql(connection, database => database.MigrationsAssembly(MigrationAssembly)
            .MigrationsHistoryTable(DatabaseStores.History(store), DatabaseStores.Schema(store))
            .CommandTimeout(CommandSeconds));
    }

    /// <summary>Returns the immutable exact ordered compatibility catalog without loading migrations.</summary>
    /// <example><code>var expected = provider.Migrations(DatabaseStore.Platform);</code></example>
    public IReadOnlyList<string> Migrations(DatabaseStore store) => store switch
    {
        DatabaseStore.Platform => PlatformMigrations,
        DatabaseStore.Sessions => SessionMigrations,
        _ => throw new ArgumentOutOfRangeException(nameof(store))
    };
}
