using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IdentityPlatform.Infrastructure.Features.AuditForwarding;
using Microsoft.AspNetCore.Server.Kestrel.Https;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Issue distinct, short-lived rehearsal certificates without touching the host trust store or issuer credentials.</summary>
internal sealed class CollectorCredentials : IDisposable
{
    private const string RootName = "CN=Rehearsal root", PeerName = "CN=Rehearsal peer";
    private const string ServerAuth = "1.3.6.1.5.5.7.3.1", ClientAuth = "1.3.6.1.5.5.7.3.2";
    private const int RootMinutes = 30, PeerMinutes = 15, SerialBytes = 16;
    private readonly X509Certificate2 trust;
    private readonly X509Certificate2 receiver;
    private readonly X509Certificate2 sender;
    private readonly X509Certificate2 otherClient;
    private readonly X509Certificate2 otherServer;

    /// <summary>Discard the authority private key immediately after creating the authorized pair and two negative controls.</summary>
    internal CollectorCredentials()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(RootName, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        var now = DateTimeOffset.UtcNow;
        using var root = request.CreateSelfSigned(now.AddMinutes(-1), now.AddMinutes(RootMinutes));
        trust = X509CertificateLoader.LoadCertificate(root.RawData);
        sender = Issue(root, now, false);
        receiver = Issue(root, now, true);
        otherClient = Issue(root, now, false);
        otherServer = Issue(root, now, true);
    }

    /// <summary>Give each peer only its own TLS use. Bind the server to the literal IPv4 loopback address.</summary>
    private static X509Certificate2 Issue(X509Certificate2 root, DateTimeOffset now, bool server)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(PeerName, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new(server ? ServerAuth : ClientAuth) }, true));
        if (server)
        {
            var names = new SubjectAlternativeNameBuilder();
            names.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(names.Build());
        }
        using var certificate = request.Create(root, now, now.AddMinutes(PeerMinutes), RandomNumberGenerator.GetBytes(SerialBytes));
        return certificate.CopyWithPrivateKey(key);
    }

    /// <summary>Require the approved client leaf and validate its private chain and client usage during the handshake.</summary>
    internal void Configure(HttpsConnectionAdapterOptions options)
    {
        options.ServerCertificate = receiver;
        options.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
        options.OnAuthenticate = (_, tls) => tls.CertificateChainPolicy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            CustomTrustStore = { trust },
            ApplicationPolicy = { new Oid(ClientAuth) },
            DisableCertificateDownloads = true,
            RevocationMode = X509RevocationMode.NoCheck
        };
        options.ClientCertificateValidation = (peer, _, errors) =>
            errors == SslPolicyErrors.None && peer.RawData.AsSpan().SequenceEqual(sender.RawData);
    }

    /// <summary>Use separately issued leaves under the same authority to test both pinning decisions.</summary>
    internal ReceiptClient Connect(int port, bool wrongSender = false, bool wrongReceiver = false) =>
        new(port, trust, wrongReceiver ? otherServer : receiver, wrongSender ? otherClient : sender);

    /// <summary>Release the disposable keys after both endpoints have stopped.</summary>
    public void Dispose()
    {
        sender.Dispose();
        receiver.Dispose();
        otherClient.Dispose();
        otherServer.Dispose();
        trust.Dispose();
    }
}
