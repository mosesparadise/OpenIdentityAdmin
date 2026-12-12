using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Verifies opt-in worker registration and rejects unsafe or incomplete mail configuration during startup.</summary>
public sealed class RecoveryMailConfigurationTests
{
    private const string Prefix = "RecoveryMail:", Enabled = "Enabled", Issuer = "Issuer", Host = "Host", From = "From", Port = "Port", Key = "Key";
    private const string Username = "Username", Password = "Password", Origin = "https://issuer.example.test", Sender = "issuer@example.test";
    private const string TestRelay = "relay.example.test", RelayUser = "synthetic-worker", RelayPassword = "synthetic-relay-credential", RelayPort = "587";
    private const int KeyBytes = 32;

    private const string RegistrationSwitch = "PublicRegistration:Enabled", RegistrationKey = "PublicRegistration:Key";

    /// <summary>Rejects missing transport and equivalent keys, then checks independent worker activation.</summary>
    [Fact]
    public async Task Given_SelfServiceReset_When_ComposingDelivery_Then_OnlyAnIndependentKeyEnablesPublicProofs()
    {
        const string Reset = "SelfServiceReset:Enabled", Secret = "SelfServiceReset:Key", Space = " ";
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[Reset] = bool.TrueString;
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        Configure(builder);
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        builder.Configuration[Secret] = builder.Configuration[Prefix + Key] + Space;
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        builder.Configuration[Secret] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        builder.Configuration[RegistrationKey] = builder.Configuration[Secret] + Space;
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        builder.Configuration[RegistrationKey] = null;
        builder.AddRecoveryMail();
        await using var app = builder.Build();
        Assert.NotNull(app.Services.GetRequiredService<SelfServiceResetPolicy>());
        Assert.Single(app.Services.GetServices<IHostedService>().OfType<RecoveryMailWorker>());
    }

    /// <summary>Requires a separate key and a fully configured mail transport before enabling registration.</summary>
    [Fact]
    public async Task Given_RegistrationOptions_When_ComposingMail_Then_OnlyCompleteOptInEnablesDelivery()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[RegistrationSwitch] = bool.TrueString;
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        builder.Configuration[Prefix + Enabled] = bool.TrueString;
        Configure(builder);
        Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        builder.Configuration[RegistrationKey] = builder.Configuration[Prefix + Key];
        var reused = Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        const string Base64Whitespace = " ";
        builder.Configuration[RegistrationKey] += Base64Whitespace;
        var equivalent = Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        Assert.Equal(reused.Message, equivalent.Message);
        builder.Configuration[RegistrationKey] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        builder.AddRecoveryMail();
        await using var app = builder.Build();
        Assert.Single(app.Services.GetServices<IHostedService>().OfType<RegistrationMailWorker>());
    }

    /// <summary>Requires stable delivery after restart and authenticated issuer, recipient and deadline metadata.</summary>
    [Fact]
    public void Given_ASealedRegistration_When_TheIssuerOrDeadlineChanges_Then_DeliveryCannotOpenTheProof()
    {
        const string Other = "https://other.example.test/";
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        var first = new RegistrationProtection(new Uri(Origin), key);
        var peer = new RegistrationProtection(new Uri(Origin), key);
        var other = new RegistrationProtection(new Uri(Other), key);
        var request = first.Create(Sender, first.Fingerprint(Sender), 0);
        var original = first.Open(request);
        Assert.True(original == peer.Open(request) && original.Address == Sender);
        Assert.ThrowsAny<CryptographicException>(() => other.Open(request));
        var changed = new RegistrationRequest
        {
            Id = request.Id,
            Envelope = request.Envelope,
            Recipient = request.Recipient,
            ExpiresAt = request.ExpiresAt + 1
        };
        Assert.ThrowsAny<CryptographicException>(() => peer.Open(changed));
        Assert.Throws<InvalidOperationException>(() => new RegistrationProtection(null, key));
        Assert.Throws<InvalidOperationException>(() => new RegistrationProtection(new Uri(Origin), Convert.ToBase64String(new byte[KeyBytes])));
    }

    /// <summary>Explicitly enabled mail registers one supervised consumer and supplies the system clock.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_RecoveryMailOptions_When_TheWorkerIsComposed_Then_OnlyEnabledMailStarts(bool enabled)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[Prefix + Enabled] = enabled.ToString();
        if (enabled)
        {
            Configure(builder);
        }
        Assert.Same(builder, builder.AddRecoveryMail());
        await using var app = builder.Build();
        Assert.Empty(app.Services.GetServices<IHostedService>().OfType<RegistrationMailWorker>());
        Assert.Equal(enabled, app.Services.GetServices<IHostedService>().OfType<RecoveryMailWorker>().Any());
        Assert.Equal(enabled, app.Services.GetService<RecoveryMail>() is not null);
        if (enabled)
        {
            Assert.Same(TimeProvider.System, app.Services.GetRequiredService<TimeProvider>());
        }
    }

    /// <summary>Configuring delivery fails closed for malformed destinations, untrusted origins and incomplete relay credentials.</summary>
    [Theory]
    [InlineData(Issuer, "relative")]
    [InlineData(Issuer, "http://issuer.example.test")]
    [InlineData(Issuer, "https://user@issuer.example.test")]
    [InlineData(Issuer, "https://issuer.example.test/login")]
    [InlineData(Issuer, "https://issuer.example.test/?target=elsewhere")]
    [InlineData(Issuer, "https://issuer.example.test/#fragment")]
    [InlineData(From, "@")]
    [InlineData(From, "Sender <issuer@example.test>")]
    [InlineData(Port, "smtp")]
    [InlineData(Port, "0")]
    [InlineData(Port, "65536")]
    [InlineData(Key, "invalid!")]
    [InlineData(Key, "AQ==")]
    [InlineData(Host, null)]
    [InlineData(Password, null)]
    public void Given_InvalidMailSettings_When_DeliveryIsEnabled_Then_StartupFailsWithoutPrintingValues(string setting, string? value)
    {
        const string Invalid = "Invalid recovery delivery configuration.", Incomplete = "Recovery delivery configuration is incomplete.";
        var builder = WebApplication.CreateBuilder();
        Configure(builder);
        builder.Configuration[Prefix + setting] = value;
        var failure = Assert.Throws<InvalidOperationException>(() => builder.AddRecoveryMail());
        Assert.Equal(value is null ? Incomplete : Invalid, failure.Message);
    }

    /// <summary>Even a loopback relay must support TLS in production before receiving a recipient or recovery code.</summary>
    [Fact]
    public async Task Given_APlaintextRelay_When_ProductionDeliveryStarts_Then_NoEnvelopeOrCodeIsSent()
    {
        const string Ready = "220 localhost", Greeting = "250 localhost", Hello = "EHLO ", Quit = "QUIT", Goodbye = "221 bye", CrLf = "\r\n";
        const int DeadlineSeconds = 10;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var builder = WebApplication.CreateBuilder();
        Configure(builder);
        builder.Configuration[Prefix + Host] = IPAddress.Loopback.ToString();
        builder.Configuration[Prefix + Port] = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var mail = new RecoveryMail(builder.Configuration, development: false);
        var row = new RecoveryRequest { UserId = Sender, Binding = Sender };
        var attempt = mail.SendAsync(row, new MailAddress(Sender), mail.Token(row), deadline.Token);
        using var peer = await listener.AcceptTcpClientAsync(deadline.Token);
        await using var stream = peer.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { AutoFlush = true, NewLine = CrLf };
        await writer.WriteLineAsync(Ready);
        Assert.StartsWith(Hello, await reader.ReadLineAsync(deadline.Token), StringComparison.OrdinalIgnoreCase);
        await writer.WriteLineAsync(Greeting);
        if (await reader.ReadLineAsync(deadline.Token) is { } command)
        {
            Assert.Equal(Quit, command);
            await writer.WriteLineAsync(Goodbye);
        }
        await Assert.ThrowsAsync<SmtpException>(() => attempt);
    }

    /// <summary>Creates a complete isolated relay configuration with a disposable HMAC key and synthetic credentials.</summary>
    private static void Configure(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        config[Prefix + Enabled] = bool.TrueString;
        config[Prefix + Issuer] = Origin;
        config[Prefix + Host] = TestRelay;
        config[Prefix + From] = Sender;
        config[Prefix + Port] = RelayPort;
        config[Prefix + Key] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        config[Prefix + Username] = RelayUser;
        config[Prefix + Password] = RelayPassword;
    }
}
