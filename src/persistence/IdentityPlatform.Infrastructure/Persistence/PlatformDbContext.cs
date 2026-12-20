using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Persistence;

/// <summary>Owns native identity/protocol persistence and transactionally related product state.</summary>
/// <example><code>await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);</code></example>
public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options)
    : IdentityDbContext<PlatformUser>(ProviderOptions.RequireStore(options, DatabaseStore.Platform))
{
    /// <summary>Composes native library mappings with explicit bounded feature models and ordinal protocol identifiers.</summary>
    /// <example><code>services.AddIdentityPersistence(provider, runtimeConnection); // Builds these mappings through EF.</code></example>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        const string PlatformSchema = "platform";
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(PlatformSchema);
        RecoveryModel.Configure(builder);
        AuditDispatch.Configure(builder, DatabaseStore.Platform, ProviderOptions.Provider(options).Model);
        IdentityPlatform.Infrastructure.Features.Registration.RegistrationRequest.Configure(builder);
        OrdinarySignInWindow.Configure(builder);
        AccountDeletionJob.Configure(builder, ProviderOptions.Provider(options).Model.SessionOrdinalCollation);
        RolePermissionIntent.Configure(builder);
        CatalogueModel.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationPolicyModel.Configure(builder, ProviderOptions.Provider(options).Model);
        ConfigurationJob.Configure(builder, ProviderOptions.Provider(options).Model);
        ConfigurationIssue.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationConsentPolicy.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationOfflinePolicy.Configure(builder, ProviderOptions.Provider(options).Model);
        DevicePollingWindow.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationAssertionUse.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationKeyAuditDetail.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationKeyApproval.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationBrowserOrigin.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationLifecycleAuditModel.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationCloneAuditModel.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationGrantModel.Configure(builder, ProviderOptions.Provider(options).Model);
        SubjectGrantJob.Configure(builder, ProviderOptions.Provider(options).Model);
        ApplicationRetirementModel.Configure(builder, ProviderOptions.Provider(options).Model);
        ManagedLoginModel.Configure(builder, ProviderOptions.Provider(options).Model);
        IssuerContinuationModel.Configure(builder, ProviderOptions.Provider(options).Model);
        LoginModelConfiguration.Configure(builder, ProviderOptions.Provider(options).Model);
        PilotProtocolGate.Configure(builder, ProviderOptions.Provider(options).Model);
        AdministratorModelConfiguration.Configure(builder, ProviderOptions.Provider(options).Model);
        FactorModelConfiguration.Configure(builder, ProviderOptions.Provider(options).Model);
        AdministratorProtocolModel.ConfigurePlatform(builder, ProviderOptions.Provider(options).Model);

        if (ProviderOptions.Provider(options).Model.IdentityOrdinalCollation is { } ordinal)
        {
            builder.Entity<OpenIddictEntityFrameworkCoreApplication>()
                .Property(application => application.ClientId).UseCollation(ordinal);
            builder.Entity<OpenIddictEntityFrameworkCoreScope>()
                .Property(scope => scope.Name).UseCollation(ordinal);
        }
    }
}
