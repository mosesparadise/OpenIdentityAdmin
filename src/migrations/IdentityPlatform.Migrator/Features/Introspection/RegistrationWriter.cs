using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Migrator.Features.Introspection;

/// <summary>Create or rotate only the isolated registration for the exact current audience, with atomic security audit.</summary>
internal static class RegistrationWriter
{
    private const string Event = "introspection-registration", Actor = "deployment-operator", Target = "api-audience";
    private const string Created = "created", Replaced = "rotated", Disabled = "disabled";

    /// <summary>Serialize with catalogue and application operations and return only after cleanup.</summary>
    internal static async Task RunAsync(IServiceProvider services, RegistrationInput input, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(services.GetRequiredService<TimeProvider>(), token);
        try
        {
            await request.RunAsync(services.GetRequiredService<IServiceScopeFactory>(), async (scope, current) =>
            {
                scope.Services.GetService<ProtocolStorageSelection>()?.Select(ProtocolStorageMode.Owned);
                await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
                await ManagedRegistration.LockAsync(scope, current);
                input.Validate(scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds());
                var audience = await CatalogueAudience.ReadAsync(scope, input.AudienceId, current);
                if (audience.Resource != input.Resource || !audience.Enabled && input.ExpectedRevision == 0)
                {
                    throw new InvalidDataException();
                }
                await WriteAsync(scope, audience, input, current);
                await transaction.CommitAsync(current);
                return true;
            });
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Refuse adoption and stale writes, then reload the actual credential, binding and audit before commit.</summary>
    private static async Task WriteAsync(ProtocolStorageScope scope, CatalogueAudience audience, RegistrationInput input, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        var revision = checked(input.ExpectedRevision + 1);
        var descriptor = IntrospectionClient.Describe(audience, revision, input.ExpiresAt, input.Secret);
        object app;
        if (input.ExpectedRevision == 0)
        {
            await ApplicationMutationWriter.RequireNewIdentityAsync(manager, input.Resource, token);
            app = await manager.CreateAsync(descriptor, token);
        }
        else
        {
            var existing = await IntrospectionClient.ReadAsync(scope, input.Resource, token, provisioning: true);
            if (existing is null || existing.AudienceId != audience.Id || existing.Revision != input.ExpectedRevision)
            {
                throw new InvalidDataException();
            }
            app = await manager.FindByIdAsync(existing.ApplicationId, token) ?? throw new InvalidDataException();
            if (await manager.ValidateClientSecretAsync(app, input.Secret, token))
            {
                throw new InvalidDataException();
            }
            await manager.UpdateAsync(app, descriptor, token);
        }
        await AuditAsync(scope, input, token);
        var id = await manager.GetIdAsync(app, token) ?? throw new InvalidDataException();
        if (await IntrospectionClient.ReadAsync(scope, input.Resource, token, provisioning: true) != new IntrospectionClient(id, input.Resource, audience.Id, revision, input.ExpiresAt) ||
            !await manager.ValidateClientSecretAsync(app, input.Secret, token))
        {
            throw new InvalidDataException();
        }
        input.Validate(scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds());
    }

    /// <summary>Use finite audit labels without client credentials or caller-supplied protocol material.</summary>
    private static async Task AuditAsync(ProtocolStorageScope scope, RegistrationInput input, CancellationToken token)
    {
        var outcome = input.ExpectedRevision == 0 ? Created : input.ExpiresAt == 0 ? Disabled : Replaced;
        await scope.Owner.RunAsync(async current =>
        {
            var database = scope.Owner.Database;
            var rows = database.Set<SecurityAuditIntent>().AsNoTracking();
            if (await rows.AnyAsync(row => row.CorrelationId == input.OperationId, current))
            {
                throw new InvalidDataException();
            }
            var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
            database.Add(new SecurityAuditIntent
            {
                Event = Event,
                ActorType = Actor,
                ActorId = input.OperatorReference,
                TargetType = Target,
                TargetId = input.AudienceId,
                Outcome = outcome,
                CorrelationId = input.OperationId,
                OccurredAt = now
            });
            await database.SaveChangesAsync(current);
            var saved = await rows.SingleAsync(row => row.CorrelationId == input.OperationId, current);
            if (saved.Event != Event || saved.ActorType != Actor || saved.ActorId != input.OperatorReference || saved.TargetType != Target ||
                saved.TargetId != input.AudienceId || saved.Outcome != outcome || saved.OccurredAt != now)
            {
                throw new InvalidDataException();
            }
        }, token, write: true);
    }
}
