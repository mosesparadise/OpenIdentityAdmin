using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Composition;
using IdentityPlatform.Migrator.Features.AuditIntegrity;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Use an independent SHA-256 fixture and OpenSSL signature. Only public verification data is retained.</summary>
public sealed class AuditEvidenceTests
{
    private const string Operation = "Operation", Verify = "verify-audit-evidence", Capture = "capture-audit-evidence";
    private const string Snapshot = "AuditEvidence:Snapshot", Record = "AuditEvidence:Record", Spki = "AuditEvidence:PublicKey";
    private const string Signature = "AuditEvidence:Signature", Page = "AuditIntegrity:Page", Journal = "AuditIntegrity:Journal";
    private const string DirectorySetting = "AuditIntegrity:Directory", Platform = "Platform", Provider = "Database:Provider";
    private const string PlatformConnection = "ConnectionStrings:platform", Unused = "Host=localhost;Database=unused";
    private const string Postgres = "PostgreSql", DirectoryPath = "/unused", Document = "abc";
    private const string SnapshotId = "11111111-1111-1111-1111-111111111111", Id = "22222222-2222-2222-2222-222222222222";
    private const string Revision = "33333333-3333-3333-3333-333333333333";
    private const string Expected = "audit-evidence-v1|11111111-1111-1111-1111-111111111111|PostgreSql|Platform|1|9671DB088A4D302F7ED6A3A01EA9917C125D60DCCF7280874248B20DA3E58329";
    private const string Custodian = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEXTZh4LC7Kic9T+flcgjwX+9sAPpWYedNskj78UraBIL/Q4EGG2V9ms5r/Tcajpaa/xjW8zQaSF32JTYbDeez0A==";
    private const string Proof = "MEUCICOumjmE8flpMOhr8N0yislH7nPGtrYwUAxrYWo0E38hAiEAkB6GtXRR+C4O5+RRYwVGmR+7ZForaLE0I990m4QIgaA=";
    private const int Attempts = 2;
    private const string Terminator = "\n";
    private const long Delivered = 1700000000;

    /// <summary>Detect framing, timestamp, provider, newline or signature format drift independently of the capture implementation.</summary>
    [Fact]
    public void Given_OpenSslFixture_When_Verified_Then_TheSignedLineMatchesExactly()
    {
        using var digest = new EvidenceDigest();
        var snapshot = Guid.Parse(SnapshotId);
        Assert.Throws<ArgumentOutOfRangeException>(() => digest.Finish(snapshot, Postgres, AuditJournal.Platform));
        var receipt = new AuditDispatch
        {
            Journal = AuditJournal.Platform,
            EventId = Guid.Parse(Id),
            Revision = Guid.Parse(Revision),
            Attempts = Attempts,
            DeliveredAt = Delivered
        };
        digest.Append(receipt, Encoding.ASCII.GetBytes(Document));
        Assert.Equal(Expected, digest.Finish(snapshot, Postgres, AuditJournal.Platform));
        var builder = Create();
        builder.AddConfigurations().ConfigureServices();
        using var host = builder.Build();
        builder.Configuration[Operation] = Capture;
        builder.Configuration[Record] = null;
        Assert.Equal(MigratorOperation.VerifyEvidence, host.Services.GetRequiredService<SelectedCommand>().Operation);
        Assert.Equal(new EvidenceRequest(snapshot, Expected), host.Services.GetRequiredService<IntegrityRequest>().Evidence);
        Assert.NotNull(host.Services.GetService<PlatformDbContext>());
    }

    /// <summary>Invalid evidence, page selection and attempted role provisioning must fail during composition.</summary>
    [Theory]
    [InlineData(Record, null)]
    [InlineData(Record, "edited")]
    [InlineData(Record, Expected + Terminator)]
    [InlineData(Signature, null)]
    [InlineData(Signature, "invalid")]
    [InlineData(Spki, null)]
    [InlineData(Spki, "YWJj")]
    [InlineData(Snapshot, null)]
    [InlineData(Snapshot, "00000000-0000-0000-0000-000000000000")]
    [InlineData(Page, "0")]
    [InlineData(Operation, Capture)]
    [InlineData(Operation, "verify-audit-handoff")]
    [InlineData("LocalDevelopment:ProvisionRuntimeRoles", "true")]
    public void Given_InvalidEvidence_When_Binding_Then_NoInspectionIsPossible(string setting, string? value)
    {
        var builder = Create();
        builder.Configuration[setting] = value;
        Reject(builder);
    }

    /// <summary>Even a valid signature on the same document cannot change the approved curve or key encoding.</summary>
    [Fact]
    public void Given_UnapprovedSigner_When_CheckingEvidence_Then_ThePublicKeyIsRejected()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var builder = Create();
        builder.Configuration[Spki] = Convert.ToBase64String(other.ExportSubjectPublicKeyInfo());
        builder.Configuration[Signature] = Convert.ToBase64String(other.SignData(Encoding.ASCII.GetBytes(Expected + Terminator),
            HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
        Reject(builder);
        var trailing = Create();
        trailing.Configuration[Spki] = Convert.ToBase64String([.. Convert.FromBase64String(Custodian), 0]);
        Reject(trailing);
    }

    /// <summary>A reload between configuration and service registration must never turn verification into success without proof.</summary>
    [Fact]
    public void Given_CommandReload_When_SignatureDisappears_Then_VerificationCannotBecomeCapture()
    {
        var builder = Create();
        builder.AddConfigurations();
        builder.Configuration[Operation] = Capture;
        builder.Configuration[Spki] = null;
        builder.Configuration[Signature] = null;
        builder.Configuration[Record] = null;
        Assert.ThrowsAny<ArgumentException>(() => builder.ConfigureServices());
    }

    /// <summary>Do not interpret a missing operation with evidence settings as permission to upgrade.</summary>
    [Fact]
    public void Given_EvidenceSettings_When_OperationIsOmitted_Then_DefaultUpgradeIsBlocked()
    {
        var builder = Create();
        builder.Configuration[Operation] = null;
        Assert.ThrowsAny<ArgumentException>(() => builder.AddConfigurations());
    }

    /// <summary>Oversized proof inputs must be rejected before decoding or opening a connection.</summary>
    [Fact]
    public void Given_ExcessiveInput_When_SignatureIsPadded_Then_TheCommandFailsClosed()
    {
        const int Excessive = 257;
        var builder = Create();
        builder.Configuration[Signature] = Proof.PadRight(Excessive);
        Reject(builder);
    }

    /// <summary>Require safe configuration failure before opening a connection.</summary>
    private static void Reject(HostApplicationBuilder builder)
    {
        var error = Assert.ThrowsAny<ArgumentException>(() => builder.AddConfigurations().ConfigureServices());
        Assert.DoesNotContain(Expected, error.Message);
    }

    /// <summary>Use synthetic configuration with a single store and no environment overrides.</summary>
    private static HostApplicationBuilder Create()
    {
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration[Operation] = Verify;
        builder.Configuration[Provider] = Postgres;
        builder.Configuration[PlatformConnection] = Unused;
        builder.Configuration[DirectorySetting] = DirectoryPath;
        builder.Configuration[Journal] = Platform;
        builder.Configuration[Snapshot] = SnapshotId;
        builder.Configuration[Record] = Expected;
        builder.Configuration[Signature] = Proof;
        builder.Configuration[Spki] = Custodian;
        return builder;
    }
}
