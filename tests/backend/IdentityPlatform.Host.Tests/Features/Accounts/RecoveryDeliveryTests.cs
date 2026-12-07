using System.Net.Mail;
using System.Security.Cryptography;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Tests.Fixtures;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Exercises the actual SMTP message and worker-restart proof against the native request verifier.</summary>
public sealed class RecoveryDeliveryTests
{
    private const string Subject = "ordinary-test-holder", Stamp = "original-version", PasswordHash = "test-password-hash";
    private const string Issuer = "https://issuer.example.test", Replacement = "changed@example.test";
    private const int TimeoutSeconds = 10;

    /// <summary>A retry reconstructs the same valid code for the original mailbox and generation; a profile change invalidates its binding.</summary>
    [Fact]
    public async Task Given_APendingRecovery_When_TheRelayRestarts_Then_ItsOriginalCodeArrivesThroughSmtp()
    {
        using var mailbox = new RecoveryMailbox();
        var origin = new Uri(Issuer);
        var first = mailbox.Start(origin);
        var owner = new PlatformUser { Id = Subject, Email = RecoveryMailbox.Address, EmailConfirmed = true, SecurityStamp = Stamp, PasswordHash = PasswordHash };
        var binding = RecoveryRequest.Bind(owner, confirmAddress: false);
        Assert.NotNull(binding);
        var row = new RecoveryRequest { UserId = Subject, Binding = binding };
        row.Begin(binding, confirmAddress: false, now: 0);
        var secret = first.Token(row);
        row.Verifier = Convert.ToHexString(SHA256.HashData(secret));
        var restarted = mailbox.Start(origin);
        var retry = restarted.Token(row);
        Assert.True(CryptographicOperations.FixedTimeEquals(secret, retry));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
        var pending = mailbox.ReceiveAsync(deadline.Token);
        await restarted.SendAsync(row, new MailAddress(RecoveryMailbox.Address), retry, deadline.Token);
        var received = await pending;
        Assert.True(RecoveryTokenProvider.TryRead(received, out var id, out var proof));
        Assert.Equal(row.Id, id);
        Assert.True(row.Accepts(proof));
        owner.Email = Replacement;
        Assert.NotEqual(row.Binding, RecoveryRequest.Bind(owner, confirmAddress: false));
        row.Begin(binding, confirmAddress: false, now: 1);
        Assert.False(row.Accepts(proof));
        Assert.NotEqual(id, row.Id);
    }
}
