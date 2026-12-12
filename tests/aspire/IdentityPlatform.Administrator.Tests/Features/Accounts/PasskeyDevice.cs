using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>A disposable ES256 device for real native Identity verification. Its zero counter exercises synced-key replay handling.</summary>
internal sealed class PasskeyDevice(Uri issuer) : IDisposable
{
    private const string Create = "webauthn.create", Get = "webauthn.get", PublicKey = "public-key";
    private const string Challenge = "challenge", User = "user", Id = "id", Options = "data-options=\"";
    private const int CredentialSize = 32;
    private const byte Present = 1, Verified = 4, Attested = 64;
    private readonly byte[] id = RandomNumberGenerator.GetBytes(CredentialSize);
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private string? handle;

    /// <summary>Produces a fixed-format none attestation with a freshly generated P-256 COSE public key.</summary>
    internal string Register(string html, bool verified = true)
    {
        const string CoseHeader = "A5010203262001215820", YCoordinate = "225820";
        const string NoneAttestation = "A363666D74646E6F6E656761747453746D74A068617574684461746158";
        const int AaguidLength = 16;
        var options = Read(html);
        handle = options.GetProperty(User).GetProperty(Id).GetString();
        var point = key.ExportParameters(false).Q;
        byte[] cose = [.. Convert.FromHexString(CoseHeader), .. point.X!, .. Convert.FromHexString(YCoordinate), .. point.Y!];
        byte[] data = [.. Data(issuer.IdnHost, verified, Attested), .. new byte[AaguidLength], 0, CredentialSize, .. id, .. cose];
        byte[] attestation = [.. Convert.FromHexString(NoneAttestation), checked((byte)data.Length), .. data];
        var client = Client(options, Create, issuer.GetLeftPart(UriPartial.Authority), false);
        return Envelope(new
        {
            clientDataJSON = Encode(client),
            attestationObject = Encode(attestation),
            transports = Array.Empty<string>()
        });
    }

    /// <summary>Signs an assertion with independent RP, client origin, embedding and verification controls.</summary>
    internal string AssertCredential(string html, bool verified = true, string? host = null, string? origin = null, bool embedded = false)
    {
        var client = Client(Read(html), Get, origin ?? issuer.GetLeftPart(UriPartial.Authority), embedded);
        var data = Data(host ?? issuer.IdnHost, verified, 0);
        byte[] signed = [.. data, .. SHA256.HashData(client)];
        var signature = key.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return Envelope(new
        {
            clientDataJSON = Encode(client),
            authenticatorData = Encode(data),
            signature = Encode(signature),
            userHandle = handle
        });
    }

    /// <summary>Reads only the encoded public options without emitting the issuer page to test output.</summary>
    private static JsonElement Read(string html)
    {
        var start = html.IndexOf(Options, StringComparison.Ordinal);
        Assert.True(start >= 0);
        start += Options.Length;
        return JsonSerializer.Deserialize<JsonElement>(WebUtility.HtmlDecode(html[start..html.IndexOf('"', start)]));
    }

    /// <summary>Encodes the exact challenge received in this browser's issuer page.</summary>
    private static byte[] Client(JsonElement options, string type, string origin, bool crossOrigin) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            type,
            challenge = options.GetProperty(Challenge).GetString(),
            origin,
            crossOrigin
        });

    /// <summary>Concatenates the relying-party digest, flags and a zero signature counter.</summary>
    private static byte[] Data(string host, bool verified, byte flags) =>
        [.. SHA256.HashData(Encoding.UTF8.GetBytes(host)), (byte)(Present | flags | (verified ? Verified : 0)), 0, 0, 0, 0];

    /// <summary>Serializes the device's public response with identical binary and text credential IDs.</summary>
    private string Envelope(object response) => JsonSerializer.Serialize(new
    {
        id = Encode(id),
        rawId = Encode(id),
        type = PublicKey,
        response,
        clientExtensionResults = new
        {
        }
    });

    /// <summary>Uses the browser wire encoding without padding.</summary>
    private static string Encode(byte[] bytes) => WebEncoders.Base64UrlEncode(bytes);

    /// <summary>Releases the per-test private key without persisting it.</summary>
    public void Dispose() => key.Dispose();
}
