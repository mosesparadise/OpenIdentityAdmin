using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Infrastructure.Features.Registration;

/// <summary>Protects pending work with separate issuer-bound encryption and lookup keys shared only with the mail worker.</summary>
internal sealed class RegistrationProtection
{
    internal const string Enabled = "PublicRegistration:Enabled", Key = "PublicRegistration:Key";
    internal const string Start = "/account/register", Complete = "/account/register/complete";
    private const string Invalid = "Public registration requires an enabled account service, mail delivery and a dedicated registration key.";
    private const int KeySize = 32, NonceSize = 12, TagSize = 16, HeaderSize = NonceSize + TagSize;
    private readonly byte[] encryption;
    private readonly byte[] lookup;

    /// <summary>Derives independent keys bound to the configured canonical issuer, never an incoming Host header.</summary>
    internal RegistrationProtection(Uri? issuer, string? secret, ReadOnlySpan<byte> recoveryKey = default)
    {
        const string EncryptionDomain = "registration/envelope/v1/", LookupDomain = "registration/recipient/v1/";
        Span<byte> key = stackalloc byte[KeySize];
        if (issuer is null || issuer.Scheme != Uri.UriSchemeHttps || !Convert.TryFromBase64String(secret ?? string.Empty, key, out var written) ||
            written != KeySize || key.IndexOfAnyExcept((byte)0) < 0 || CryptographicOperations.FixedTimeEquals(key, recoveryKey))
        {
            throw new InvalidOperationException(Invalid);
        }
        encryption = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(EncryptionDomain + issuer.AbsoluteUri));
        lookup = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(LookupDomain + issuer.AbsoluteUri));
        CryptographicOperations.ZeroMemory(key);
    }

    /// <summary>Disables public access by default and refuses partial opt-in.</summary>
    internal static RegistrationProtection? Read(IConfiguration config, Uri? issuer, ReadOnlySpan<byte> recoveryKey = default) =>
        config.GetValue<bool>(Enabled) ? new RegistrationProtection(issuer, config[Key], recoveryKey) : null;

    /// <summary>Coalesces equivalent addresses without storing a readable address index.</summary>
    internal string Fingerprint(string normalized) => Convert.ToHexString(HMACSHA256.HashData(lookup, Encoding.UTF8.GetBytes(normalized)));

    /// <summary>Seals the exact destination and a random single-use secret with the immutable request metadata.</summary>
    internal RegistrationRequest Create(string address, string fingerprint, long now)
    {
        var plain = new byte[KeySize + Encoding.UTF8.GetByteCount(address)];
        RandomNumberGenerator.Fill(plain.AsSpan(0, KeySize));
        Encoding.UTF8.GetBytes(address, plain.AsSpan(KeySize));
        var envelope = new byte[HeaderSize + plain.Length];
        var request = new RegistrationRequest
        {
            Id = Guid.NewGuid(),
            Recipient = fingerprint,
            Envelope = envelope,
            ExpiresAt = checked(now + RegistrationRequest.Lifetime),
            NextAttempt = now,
            Revision = Guid.NewGuid()
        };
        var nonce = envelope.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var cipher = new AesGcm(encryption, TagSize);
        cipher.Encrypt(nonce, plain, envelope.AsSpan(HeaderSize), envelope.AsSpan(NonceSize, TagSize), Metadata(request));
        CryptographicOperations.ZeroMemory(plain);
        return request;
    }

    /// <summary>Authenticates the request identity, deadline and destination before exposing the delivery fields.</summary>
    internal (string Address, string Proof) Open(RegistrationRequest request)
    {
        var envelope = request.Envelope.AsSpan();
        var plain = new byte[envelope.Length - HeaderSize];
        using var cipher = new AesGcm(encryption, TagSize);
        cipher.Decrypt(envelope[..NonceSize], envelope[HeaderSize..], envelope.Slice(NonceSize, TagSize), plain, Metadata(request));
        var address = Encoding.UTF8.GetString(plain.AsSpan(KeySize));
        var proof = WebEncoders.Base64UrlEncode(plain, 0, KeySize);
        CryptographicOperations.ZeroMemory(plain);
        return (address, proof);
    }

    /// <summary>Uses the same fixed metadata representation across cultures and processes.</summary>
    private static byte[] Metadata(RegistrationRequest row) =>
        Encoding.UTF8.GetBytes(FormattableString.Invariant($"{row.Id:N}/{row.ExpiresAt}/{row.Recipient}"));
}
