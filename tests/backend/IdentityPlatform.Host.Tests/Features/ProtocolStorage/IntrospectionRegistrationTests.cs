using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Migrator.Features.Introspection;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Host.Tests.Features.ProtocolStorage;

/// <summary>Check the explicit operator boundary without involving a live database or real credentials.</summary>
public sealed class IntrospectionRegistrationTests
{
    private const string Operation = "Operation", Command = "register-introspection-client";
    private const string Resource = "orders-api", Actor = "test-operator", Audience = "catalogue-id";
    private const string Duplicate = "\"expectedRevision\":0,", Foreign = "\"unknown\":false,";
    private const int Length = 32, MaximumBytes = 4096;
    private const long Now = 1800000000;

    /// <summary>Selection is explicit and expiry equality cannot create a usable registration.</summary>
    [Fact]
    public async Task Given_OperatorRegistration_When_DeadlineIsReached_Then_InputIsRejected()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [Operation] = Command }).Build();
        Assert.Equal(MigratorOperation.Introspection, configuration.SelectedOperation());
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Document()));
        var input = await RegistrationInput.ReadAsync(stream, TestContext.Current.CancellationToken);
        input.Validate(Now - 1);
        Assert.Throws<InvalidDataException>(() => input.Validate(Now));
    }

    /// <summary>Duplicate or unexpected fields, invalid UTF-8 and unbounded inputs cannot escape as raw parser diagnostics.</summary>
    [Fact]
    public async Task Given_AmbiguousOperatorInput_When_Read_Then_NoCredentialOrNestedDiagnosticEscapes()
    {
        var input = Document();
        foreach (var bytes in new byte[][]
        {
            Encoding.UTF8.GetBytes(input.Insert(1, Duplicate)), Encoding.UTF8.GetBytes(input.Insert(1, Foreign)),
            [byte.MaxValue], new byte[MaximumBytes + 1]
        })
        {
            using var stream = new MemoryStream(bytes);
            var failure = await Assert.ThrowsAsync<InvalidDataException>(() => RegistrationInput.ReadAsync(stream, TestContext.Current.CancellationToken));
            Assert.Null(failure.InnerException);
            Assert.Equal(new InvalidDataException().Message, failure.Message);
        }
    }

    /// <summary>Use synthetic independent field names and random test material for every invocation.</summary>
    private static string Document() => JsonSerializer.Serialize(new
    {
        resource = Resource,
        audienceId = Audience,
        operatorReference = Actor,
        operationId = Guid.NewGuid(),
        expectedRevision = 0,
        expiresAt = Now,
        secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(Length))
    });
}
