using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Migrator.Features.Introspection;

/// <summary>Explicit one-shot provisioning from bounded, redirected secret input. Never log input or provider exceptions.</summary>
internal static class Setup
{
    private const int DeadlineSeconds = 30;
    private const string Success = "Introspection registration saved.";
    private const string Failed = "Introspection registration failed.";

    /// <summary>Require current schema and explicit redirected input before any manager operation.</summary>
    internal static async Task<int> RegisterIntrospectionAsync(this IHost host, IRelationalDatabaseProvider provider)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(DeadlineSeconds));
        try
        {
            if (!Console.IsInputRedirected)
            {
                throw new InvalidDataException();
            }
            using var stream = Console.OpenStandardInput();
            var input = await RegistrationInput.ReadAsync(stream, deadline.Token);
            var health = await new SchemaReadinessCheck<PlatformDbContext>(host.Services, SchemaCatalog.Platform(provider))
                .CheckHealthAsync(new HealthCheckContext(), deadline.Token);
            if (health.Status != HealthStatus.Healthy)
            {
                throw new InvalidOperationException();
            }
            await RegistrationWriter.RunAsync(host.Services, input, deadline.Token);
            Console.WriteLine(Success);
            return 0;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Console.Error.WriteLine(Failed);
            return 1;
        }
    }
}

/// <summary>Accept one operator intent with an exact optimistic revision and a canonical random 256-bit secret.</summary>
internal sealed class RegistrationInput
{
    private const int MaximumBytes = 4096, SecretBytes = 32, ActorLength = 64;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };
    public required string Resource
    {
        get; init;
    }
    public required string AudienceId
    {
        get; init;
    }
    public required long ExpectedRevision
    {
        get; init;
    }
    public required long ExpiresAt
    {
        get; init;
    }
    public required string Secret
    {
        get; init;
    }
    public required string OperatorReference
    {
        get; init;
    }
    public required Guid OperationId
    {
        get; init;
    }

    /// <summary>Bound input independently of stream length and clear the raw credential buffer.</summary>
    internal static async Task<RegistrationInput> ReadAsync(Stream stream, CancellationToken token)
    {
        var bytes = new byte[MaximumBytes + 1];
        try
        {
            var size = await stream.ReadAtLeastAsync(bytes, bytes.Length, false, token);
            return size <= MaximumBytes && JsonSerializer.Deserialize<RegistrationInput>(bytes.AsSpan(0, size), Options) is { } input
                ? input : throw new InvalidDataException();
        }
        catch (JsonException) { throw new InvalidDataException(); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    /// <summary>Accept revision zero only for creation. Zero expiry explicitly disables an existing registration.</summary>
    internal void Validate(long now)
    {
        Span<byte> buffer = stackalloc byte[SecretBytes];
        if (!CatalogueRules.IsIdentifier(AudienceId) || !CatalogueRules.IsResource(Resource) || !ApplicationEditorRules.IsClientId(Resource) ||
            ExpectedRevision < 0 || OperationId == Guid.Empty || OperatorReference is not { Length: > 0 and <= ActorLength } ||
            !OperatorReference.All(value => char.IsAsciiLetterOrDigit(value) || value is '.' or '_' or '-') ||
            (ExpiresAt <= now && !(ExpiresAt == 0 && ExpectedRevision > 0)) || ExpiresAt > DateTimeOffset.MaxValue.ToUnixTimeSeconds() ||
            string.IsNullOrEmpty(Secret) || !Convert.TryFromBase64String(Secret, buffer, out var size) || size != SecretBytes || Convert.ToBase64String(buffer) != Secret)
        {
            throw new InvalidDataException();
        }
    }
}
