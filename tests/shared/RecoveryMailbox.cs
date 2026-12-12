using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Tests.Fixtures;

/// <summary>Receives one synthetic SMTP message over loopback and extracts only the privately submitted one-time code.</summary>
internal sealed class RecoveryMailbox : IDisposable
{
    internal const string Address = "recovery-owner@example.test";
    private const string Relay = "127.0.0.1", Greeting = "250 localhost", Ready = "220 localhost";
    private const string Data = "DATA", Quit = "QUIT", Recipient = "RCPT TO:", Send = "354 End with a dot";
    private const string IssuerSetting = "RecoveryMail:Issuer", HostSetting = "RecoveryMail:Host", PortSetting = "RecoveryMail:Port";
    private const string FromSetting = "RecoveryMail:From", KeySetting = "RecoveryMail:Key", Sender = "issuer@example.test";
    private const string LineEnd = "\r\n", EndData = ".", SoftBreak = "=\n", Goodbye = "221 bye";
    private const int KeyBytes = 32, MaximumMessageLength = 8192;
    private static readonly Regex Code = new(@"(?<![0-9a-z])[0-9a-f]{32}\.[A-Za-z0-9_-]{43}(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private readonly string relayKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    /// <summary>Configures the real worker with a synthetic private key and a recipient-controlled disposable relay.</summary>
    internal RecoveryMail Start(Uri issuer)
    {
        listener.Start();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [IssuerSetting] = issuer.AbsoluteUri,
            [HostSetting] = Relay,
            [PortSetting] = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [FromSetting] = Sender,
            [KeySetting] = relayKey
        }).Build();
        return new RecoveryMail(config, development: true);
    }

    /// <summary>Requires the envelope recipient and one code from the body without returning private message content in a failed assertion.</summary>
    internal async Task<string> ReceiveAsync(CancellationToken token, Uri? expectedPage = null, string address = Address)
    {
        using var client = await listener.AcceptTcpClientAsync(token);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { AutoFlush = true, NewLine = LineEnd };
        await writer.WriteLineAsync(Ready);
        var recipient = false;
        string? code = null;
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (line.StartsWith(Recipient, StringComparison.OrdinalIgnoreCase))
            {
                recipient = line.Contains('<' + address + '>', StringComparison.Ordinal);
            }
            if (line == Data)
            {
                Assert.True(recipient);
                await writer.WriteLineAsync(Send);
                var body = new StringBuilder();
                while (await reader.ReadLineAsync(token) is { } content && content != EndData)
                {
                    body.Append(content).Append('\n');
                    Assert.InRange(body.Length, 0, MaximumMessageLength);
                }
                var contentText = body.ToString().Replace(SoftBreak, string.Empty, StringComparison.Ordinal);
                if (expectedPage is not null)
                {
                    Assert.True(contentText.Contains(expectedPage.AbsoluteUri, StringComparison.Ordinal));
                }
                var matches = Code.Matches(contentText);
                Assert.True(matches.Count == 1);
                code = matches[0].Value;
            }
            if (line == Quit)
            {
                await writer.WriteLineAsync(Goodbye);
                break;
            }
            await writer.WriteLineAsync(Greeting);
        }
        Assert.True(code is not null);
        return code!;
    }

    /// <summary>Interrupts delivery while retaining the restart key for the next listener.</summary>
    internal void Stop() => listener.Stop();

    /// <summary>Closes the synthetic mailbox listener after the worker and test release their transport.</summary>
    public void Dispose() => listener.Stop();
}
