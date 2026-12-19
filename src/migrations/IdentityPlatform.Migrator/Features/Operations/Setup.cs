using IdentityPlatform.Migrator.Features.ConfigurationHealth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Migrator.Features.Operations;

internal static class Setup
{
    private const string OperationSetting = "Operation";
    private const string CaptureEvidence = "capture-audit-evidence", VerifyEvidence = "verify-audit-evidence";
    private const string Health = "check-configuration";
    private const string Integrity = "verify-audit-handoff";
    private const string Retention = "audit-retention-plan";
    private const string Upgrade = "upgrade";
    private const string Administrator = "initialize-administrator";
    private const string AdministratorProtocol = "initialize-administrator-protocol";
    private const string Introspection = "register-introspection-client";
    private const string BrowserRegistration = "upgrade-administrator-browser-registration";
    private const string EvidenceSection = "AuditEvidence";
    private const string InvalidOperation = "Invalid migrator operation.";
    private const string ProvisionRoles = "LocalDevelopment:ProvisionRuntimeRoles";
    private const string Disabled = "false";
    private const string RolesDenied = "Bootstrap cannot provision database roles.";

    /// <summary>Rejects unknown operations instead of silently initializing or upgrading a database.</summary>
    internal static MigratorOperation SelectedOperation(this IConfiguration configuration) => configuration[OperationSetting] switch
    {
        CaptureEvidence => MigratorOperation.CaptureEvidence,
        VerifyEvidence => MigratorOperation.VerifyEvidence,
        Integrity => MigratorOperation.Integrity,
        Health => MigratorOperation.ConfigurationHealth,
        Retention => MigratorOperation.Retention,
        null or Upgrade => MigratorOperation.Upgrade,
        Introspection => MigratorOperation.Introspection,
        Administrator => MigratorOperation.Administrator,
        AdministratorProtocol => MigratorOperation.AdministratorProtocol,
        BrowserRegistration => MigratorOperation.BrowserRegistration,
        _ => throw new ArgumentException(InvalidOperation)
    };

    /// <summary>Preserves the existing administrator bootstrap selection while recognizing the separately explicit protocol initializer.</summary>
    internal static bool IsAdministratorBootstrap(this IConfiguration configuration) => configuration.SelectedOperation() == MigratorOperation.Administrator;

    /// <summary>Use the same operation for registration and dispatch even if the underlying configuration reloads.</summary>
    internal static MigratorOperation BoundOperation(this IHostApplicationBuilder builder) =>
        builder.Properties.TryGetValue(typeof(SelectedCommand), out var selected) && selected is SelectedCommand command
            ? command.Operation : builder.Configuration.SelectedOperation();

    /// <summary>Keeps initialization logs finite and prevents either initialization operation from also changing runtime privileges.</summary>
    internal static HostApplicationBuilder AddOperationConfiguration(this HostApplicationBuilder builder)
    {
        var command = builder.Configuration.SelectedOperation();
        builder.BindHealthPage(command == MigratorOperation.ConfigurationHealth);
        if (command is not (MigratorOperation.CaptureEvidence or MigratorOperation.VerifyEvidence) &&
            builder.Configuration.GetSection(EvidenceSection).Exists())
        {
            throw new ArgumentException(InvalidOperation);
        }
        var selected = new SelectedCommand(command);
        ((IHostApplicationBuilder)builder).Properties.Add(typeof(SelectedCommand), selected);
        builder.Services.AddSingleton(selected);
        if (command != MigratorOperation.Upgrade)
        {
            if (builder.Configuration[ProvisionRoles] is not (null or Disabled))
            {
                throw new ArgumentException(RolesDenied);
            }
            // Provider/Identity exceptions may include submitted data. Only fixed command outcomes
            // are emitted for this one-shot operation, never raw provider logging.
            builder.Logging.ClearProviders();
        }
        return builder;
    }
}

/// <summary>Enumerates the mutually exclusive one-shot operations; no initialization is implied by schema upgrade.</summary>
internal enum MigratorOperation
{
    Upgrade, Administrator, AdministratorProtocol, BrowserRegistration, Introspection, Retention, Integrity, CaptureEvidence, VerifyEvidence, ConfigurationHealth
}

/// <summary>Keep the requested operation fixed even if a configuration source reloads after startup.</summary>
internal sealed record SelectedCommand(MigratorOperation Operation);
