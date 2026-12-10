using System.Data;
using System.Data.Common;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Runs the operator's parameterized read-only recovery query against isolated native restore states.</summary>
internal static class AccountDeletionRestoreEvidence
{
    private const string Subject = "restore-former-Subject", Match = "match", Resource = "AccountDeletionRestore";
    private const string MissingClosure = "missing-closure", ActiveProfile = "active-profile", CompletionRegressed = "completion-regressed";
    private const string RemainingProfile = "remaining-profile", RemainingToken = "remaining-token";
    private const string SubjectParameter = "subject", PhaseParameter = "completed", Marker = "__ORDINAL__";
    private const string PgOrdinal = "\"C\"", SqlOrdinal = "Latin1_General_100_BIN2";

    /// <summary>Checks missing closure, re-enabled profiles, rollback of a known completion, completion and independent pruning.</summary>
    internal static async Task RequireAsync(PlatformDbContext db, CancellationToken token)
    {
        await db.Database.OpenConnectionAsync(token);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            using var resource = typeof(AccountDeletionRestoreEvidence).Assembly.GetManifestResourceStream(Resource) ?? throw new InvalidDataException();
            using var reader = new StreamReader(resource);
            command.CommandText = (await reader.ReadToEndAsync(token)).Replace(Marker, db.Database.IsNpgsql() ? PgOrdinal : SqlOrdinal, StringComparison.Ordinal);
            Parameter(command, SubjectParameter, DbType.String).Value = Subject;
            Parameter(command, PhaseParameter, DbType.Int32);
            await RequirePhasesAsync(db, command, token);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Emulates a stale backup or later checkpoint using synthetic subjects. The operator command stays SELECT-only.</summary>
    private static async Task RequirePhasesAsync(PlatformDbContext db, DbCommand command, CancellationToken token)
    {
        var user = new PlatformUser { Id = Subject };
        var job = new AccountDeletionJob { SubjectId = Subject, Id = Guid.NewGuid() };
        db.Users.Add(user);
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, false, MissingClosure, token);
        db.AddRange(new ClosedAccountSubject { SubjectId = Subject }, job);
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, false, ActiveProfile, token);
        user.IsEnabled = false;
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, false, Match, token);
        await OutcomeAsync(command, true, CompletionRegressed, token);
        job.State = AccountDeletionState.InterventionRequired;
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, false, Match, token);
        job.State = AccountDeletionState.Completed;
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, true, RemainingProfile, token);
        db.Users.Remove(user);
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, true, Match, token);
        db.Remove(job);
        db.Users.Add(new PlatformUser { Id = Subject.ToUpperInvariant() });
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, false, Match, token);
        await RequireAccessAsync(db, command, token);
    }

    /// <summary>A usable grant from the retired account still fails the comparison even after its job receipt is pruned.</summary>
    private static async Task RequireAccessAsync(PlatformDbContext db, DbCommand command, CancellationToken token)
    {
        var credential = new OpenIddictEntityFrameworkCoreToken { Subject = Subject, Status = Statuses.Valid, Type = TokenTypeHints.AccessToken };
        db.Add(credential);
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, true, RemainingToken, token);
        credential.Status = Statuses.Revoked;
        await db.SaveChangesAsync(token);
        await OutcomeAsync(command, true, Match, token);
    }

    /// <summary>Binds values as provider parameters with no checkpoint material in command text.</summary>
    private static DbParameter Parameter(DbCommand command, string name, DbType type)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = type;
        command.Parameters.Add(parameter);
        return parameter;
    }

    /// <summary>Uses a durable external phase, never inferring the expected state from the database under test.</summary>
    private static async Task OutcomeAsync(DbCommand command, bool completed, string expected, CancellationToken token)
    {
        command.Parameters[PhaseParameter].Value = completed ? 1 : 0;
        Assert.Equal(expected, await command.ExecuteScalarAsync(token));
    }
}
