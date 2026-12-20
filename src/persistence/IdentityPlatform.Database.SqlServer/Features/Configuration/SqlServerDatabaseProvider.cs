using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Database.SqlServer;

/// <summary>Registers the existing SqlServer implementation without changing its schemas or migration identities.</summary>
/// <example><code>var providers = new DatabaseProviders(new SqlServerDatabaseProvider());
/// services.AddIdentityPersistence(providers.Select(configuredProvider), runtimeConnection);</code></example>
public sealed class SqlServerDatabaseProvider : IRelationalDatabaseProvider
{
    public const string Identifier = "SqlServer";
    private const string EfName = "Microsoft.EntityFrameworkCore.SqlServer";
    private const string DesignConnection = "Server=localhost;Database=design_time_only;Integrated Security=true";
    private const string MigrationAssembly = "IdentityPlatform.Migrations.SqlServer";
    private const int CommandSeconds = 30;
    private static readonly IReadOnlyList<string> PlatformMigrations = Array.AsReadOnly<string>(["20261010012848_InitialPlatform", "20261010134320_FirstPartyLogin", "20261011131926_BrowserInteractionBudget", "20261012110314_AdministratorBootstrap", "20261012180753_AdministratorFactors", "20261012204848_AdministratorJourneys", "20261012231226_AdministratorRecovery", "20261013132412_AdministratorAuthority", "20261017224016_AdministratorProtocol", "20261023223639_AdministratorIssuerContinuation", "20261026114108_BrowserAuditCorrelation", "20261030100520_ManagedApplications", "20261105000920_ApplicationLifecycle", "20261105154811_ApplicationGrantRevocation", "20261107140026_PilotProtocolGate", "20261107191542_ScopeAudienceCatalogue", "20261114000931_ManagedScopePolicy", "20261114231822_ApplicationCloning", "20261115014331_ApplicationRetirement", "20261121010800_ManagedClientProfiles", "20261127234607_ManagedBrowserOrigins", "20261128003647_ManagedDevicePollingAndClientKeys", "20261128100437_ManagedDeviceHumanInteraction", "20261128214726_ManagedKeyAuditRevision", "20261206193224_OrdinaryAccountRecovery", "20261208202151_GovernedRolePermissions", "20261210114334_ControlledAccountDeletion", "20261210221316_OrdinaryIssuerSession", "20261212032251_OptionalPublicRegistration", "20261212183226_SelfServiceReset", "20261213010713_AdministratorPasskeys", "20261214131759_RememberedConsent", "20261215074031_ConsentPreapprovalPermission", "20261215115221_ExplicitApplicationConsent", "20261215145039_ConsentAdministration", "20261215194730_ConsentSuspension", "20261216102858_OfflineAccessAuthority", "20261216123550_OfflineGrants", "20261217080022_SubjectRevocation", "20261218074747_AuditInvestigation", "20261218133748_AuditDelivery", "20261219230936_ConfigurationFindings"]);
    private static readonly IReadOnlyList<string> SessionMigrations = Array.AsReadOnly<string>(["20261010011939_InitialSessions", "20261015123934_ProtectedSessionTickets", "20261017224019_AdministratorClientStateBudget", "20261024000342_BrowserSessionCoordination", "20261026114131_BrowserAuditCorrelation", "20261218115459_SessionAuditInvestigation", "20261218133802_AuditDelivery"]);
    public string Id => Identifier;
    public string EfProviderName => EfName;
    public string DesignTimeConnection => DesignConnection;
    public IDatabaseModelDialect Model { get; } = new SqlServerModelDialect();
    public IDatabaseConnectionPolicy Connections { get; } = new SqlServerConnectionPolicy();
    public ILocalDatabaseProvisioner LocalProvisioning { get; } = new SqlServerLocalProvisioner();

    /// <summary>Uses existing history/assembly identities and command bounds without execution retries.</summary>
    /// <example><code>options.UseDatabaseProvider(provider, connection, DatabaseStore.Platform);</code></example>
    public void Configure(DbContextOptionsBuilder options, string connection, DatabaseStore store)
    {
        ArgumentNullException.ThrowIfNull(options);
        Connections.Validate(connection);
        options.UseSqlServer(connection, database => database.MigrationsAssembly(MigrationAssembly)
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
