using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Keep a synthetic custodian outside both stores and outside the Migrator process.</summary>
public sealed class AuditEvidenceTests
{
    private const string Browser = "Browser", Capture = "capture-audit-evidence", Verify = "verify-audit-evidence";
    private const string Snapshot = "AuditEvidence__Snapshot", Record = "AuditEvidence__Record", Signature = "AuditEvidence__Signature";
    private const string Spki = "AuditEvidence__PublicKey", Version = "audit-evidence-v1", Canary = "private-canary";
    private const string Match = "Audit evidence matches.\n", Difference = "Audit evidence differs.\n";
    private const string Invalid = "Invalid migration configuration. Check operation, provider and required connections.";
    private const int Count = 129, Mismatch = 7, InvalidOptions = 2, Findings = 3, Empty = 5, HexLength = 64;
    private static readonly HandoffReport NoReceipts = new(Browser, 0, false, 0, 0, 0, 0, 0, 0);
    private static readonly HandoffReport Changed = new(Browser, 1, false, 1, 0, 0, 1, 0, 0);
    private const long Now = 1700000000;

    /// <summary>Change the final source and file together after signing a complete two-batch sweep on each database.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_SignedEvidence_When_BothCopiesChange_Then_TheIndependentRecordDetectsTheEdit(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var token = fixture.Token;
        var directory = Directory.CreateTempSubdirectory();
        var snapshot = Guid.NewGuid();
        try
        {
            var command = new HandoffCommand(provider, db.Database.GetConnectionString()!, directory.FullName, Guid.NewGuid());
            var capture = new Dictionary<string, string> { [Snapshot] = snapshot.ToString() };
            Assert.True(JsonSerializer.Serialize(NoReceipts, JsonSerializerOptions.Web) ==
                (await command.RunAsync(Browser, Capture, Empty, token, settings: capture)).Trim());
            var last = await SeedAsync(db, directory.FullName, token);
            var before = await fixture.SnapshotAsync(provider);
            var line = await command.RunAsync(Browser, Capture, 0, token, settings: capture);
            var proof = Sign(line, snapshot, provider);
            await RequireCustodyAsync(command, proof, token);
            var after = await fixture.SnapshotAsync(provider);
            Assert.Equal(before.Count, after.Count);
            Assert.All(before.Keys, key => Assert.True(before[key].SequenceEqual(after[key])));
            await RequireFirstBatchAsync(db, command, proof, token);
            await ChangeAsync(db, last, command, proof, token);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Use actual publisher files and native GUID ordering to select the first row beyond the first batch.</summary>
    private static async Task<AuditDispatch> SeedAsync(AdminSessionDbContext db, string directory, CancellationToken token)
    {
        var spool = new AuditSpool(directory);
        for (var index = 0; index < Count; index++)
        {
            var row = new BrowserSessionAudit
            {
                Id = Guid.NewGuid(),
                CorrelationId = Guid.NewGuid(),
                Generation = 1,
                OccurredAt = DateTimeOffset.FromUnixTimeSeconds(Now).UtcTicks,
                Operation = BrowserMutation.Establish,
                Subject = Canary,
                SourceSession = Canary
            };
            db.Add(row);
            db.Add(new AuditDispatch
            {
                Journal = AuditJournal.Browser,
                EventId = row.Id,
                Revision = Guid.NewGuid(),
                DeliveredAt = Now,
                Attempts = 1
            });
        }
        await db.SaveChangesAsync(token);
        var receipts = await db.Set<AuditDispatch>().OrderBy(row => row.EventId).ToArrayAsync(token);
        foreach (var receipt in receipts)
        {
            await spool.PublishAsync(receipt, await AuditSource.ReadAsync(db, receipt, token), token);
        }
        return receipts[^1];
    }

    /// <summary>Pass only the retained public proof to the child process. Verify canonical shape before signing.</summary>
    private static Dictionary<string, string> Sign(string line, Guid snapshot, string provider)
    {
        var prefix = $"{Version}|{snapshot:D}|{provider}|{Browser}|{Count}|";
        Assert.True(line.StartsWith(prefix, StringComparison.Ordinal) && line.EndsWith('\n') &&
            line.Length == prefix.Length + HexLength + 1 && line[prefix.Length..^1].All(char.IsAsciiHexDigitUpper));
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signature = signer.SignData(Encoding.ASCII.GetBytes(line), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return new()
        {
            [Snapshot] = snapshot.ToString(),
            [Record] = line[..^1],
            [Spki] = Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo()),
            [Signature] = Convert.ToBase64String(signature)
        };
    }

    /// <summary>Keep the trusted snapshot independent of the archive. A different rotation key cannot validate past evidence.</summary>
    private static async Task RequireCustodyAsync(HandoffCommand command, Dictionary<string, string> proof, CancellationToken token)
    {
        Assert.Equal(Match, await command.RunAsync(Browser, Verify, 0, token, settings: proof));
        var replay = new Dictionary<string, string>(proof) { [Snapshot] = Guid.NewGuid().ToString() };
        Assert.Equal(Difference, await command.RunAsync(Browser, Verify, Mismatch, token, settings: replay));
        using var rotated = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var wrong = new Dictionary<string, string>(proof) { [Spki] = Convert.ToBase64String(rotated.ExportSubjectPublicKeyInfo()) };
        Assert.Empty(await command.RunAsync(Browser, Verify, InvalidOptions, token, Invalid, wrong));
    }

    /// <summary>A reset of the digest between batches would leave an edit in the first batch undetected.</summary>
    private static async Task RequireFirstBatchAsync(AdminSessionDbContext db, HandoffCommand command,
        Dictionary<string, string> proof, CancellationToken token)
    {
        var first = await db.Set<AuditDispatch>().OrderBy(row => row.EventId).FirstAsync(token);
        var revision = first.Revision;
        first.Revision = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        Assert.Equal(Difference, await command.RunAsync(Browser, Verify, Mismatch, token, settings: proof));
        first.Revision = revision;
        await db.SaveChangesAsync(token);
    }

    /// <summary>Local byte verification succeeds after both copies change. Only restoring the previous content clears the discrepancy.</summary>
    private static async Task ChangeAsync(AdminSessionDbContext db, AuditDispatch last, HandoffCommand command,
        Dictionary<string, string> proof, CancellationToken token)
    {
        var source = await db.Set<BrowserSessionAudit>().SingleAsync(row => row.Id == last.EventId, token);
        var original = source.CorrelationId;
        var path = Path.Combine(command.Directory, AuditSpool.FileName(last));
        var archive = await File.ReadAllBytesAsync(path, token);
        source.CorrelationId = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        var capture = new Dictionary<string, string> { [Snapshot] = proof[Snapshot] };
        Assert.True(JsonSerializer.Serialize(Changed, JsonSerializerOptions.Web) ==
            (await command.RunAsync(Browser, Capture, Findings, token, settings: capture)).Trim());
        var edited = AuditSpool.Encode(last, await AuditSource.ReadAsync(db, last, token));
        Assert.False(edited.SequenceEqual(archive));
        await File.WriteAllBytesAsync(path, edited, token);
        var local = await HandoffVerification.CheckAsync(db, AuditJournal.Browser, command.Directory, 1, token);
        Assert.Equal(1, local.Verified);
        Assert.Equal(Difference, await command.RunAsync(Browser, Verify, Mismatch, token, settings: proof));
        Assert.Equal(edited, await File.ReadAllBytesAsync(path, token));
        source.CorrelationId = original;
        await db.SaveChangesAsync(token);
        await File.WriteAllBytesAsync(path, archive, token);
        Assert.Equal(Match, await command.RunAsync(Browser, Verify, 0, token, settings: proof));
        last.DeliveredAt++;
        await db.SaveChangesAsync(token);
        Assert.Equal(Difference, await command.RunAsync(Browser, Verify, Mismatch, token, settings: proof));
        db.Remove(last);
        await db.SaveChangesAsync(token);
        Assert.Equal(Difference, await command.RunAsync(Browser, Verify, Mismatch, token, settings: proof));
    }
}
