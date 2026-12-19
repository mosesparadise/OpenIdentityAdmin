using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;

namespace IdentityPlatform.Infrastructure.Features.AuditForwarding;

/// <summary>Only the canonical local handoff bytes can establish a matching downstream receipt.</summary>
internal sealed class ForwardDocument
{
    private const string Route = "v1/audit";
    private const int MaximumDocumentBytes = 8192;
    internal string Path
    {
        get;
    }
    internal byte[] Bytes
    {
        get;
    }
    internal string Tag
    {
        get;
    }

    /// <summary>Restrict staging to a complete nonempty document within the receiver's byte budget.</summary>
    internal static ForwardDocument? Stage(AuditDispatch receipt, byte[] bytes) =>
        bytes.Length is > 0 and <= MaximumDocumentBytes ? new(receipt, bytes) : null;

    /// <summary>Derive the immutable address and validator from the same bounded handoff.</summary>
    private ForwardDocument(AuditDispatch dispatch, byte[] bytes)
    {
        Path = $"{Route}/{dispatch.Journal}/{AuditSpool.Key(dispatch)}";
        Bytes = bytes;
        Tag = new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(bytes))}\"").ToString();
    }
}

/// <summary>Differentiate an absent receipt from a denied request, a conflict or a lost reply.</summary>
internal enum ReceiptState
{
    Confirmed, Missing, Conflict, Rejected, Deferred, Unavailable
}

/// <summary>Loopback rehearsal only. No externally configurable destination, ambient credentials or redirect handling.</summary>
internal sealed class ReceiptClient : IDisposable
{
    private const string Loopback = "https://127.0.0.1:", Json = "application/json";
    private const string RetryAfter = "Retry-After";
    private const int HeaderKiB = 4, Seconds = 5;
    private readonly HttpClient client;

    /// <summary>Trust the exercise authority only and pin the exact receiver in addition to validating its identity.</summary>
    internal ReceiptClient(int port, X509Certificate2 authority, X509Certificate2 receiver, X509Certificate2 sender)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
        var pin = receiver.RawData;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ActivityHeadersPropagator = null,
            MaxResponseHeadersLength = HeaderKiB,
            MaxResponseDrainSize = 0,
            SslOptions = new SslClientAuthenticationOptions
            {
                ClientCertificates = new X509CertificateCollection { sender },
                CertificateChainPolicy = new X509ChainPolicy
                {
                    TrustMode = X509ChainTrustMode.CustomRootTrust,
                    CustomTrustStore = { authority },
                    DisableCertificateDownloads = true,
                    RevocationMode = X509RevocationMode.NoCheck
                },
                RemoteCertificateValidationCallback = (_, peer, _, errors) =>
                    errors == SslPolicyErrors.None && peer is not null && pin.AsSpan().SequenceEqual(peer.GetRawCertData())
            }
        };
        client = new HttpClient(handler) { BaseAddress = new Uri(Loopback + port), Timeout = TimeSpan.FromSeconds(Seconds) };
    }

    /// <summary>Read response headers only. A caller cancellation stops the pass even if the last PUT reached storage.</summary>
    internal async Task<ReceiptState> SendAsync(ForwardDocument document, bool publish, CancellationToken token)
    {
        using var request = new HttpRequestMessage(publish ? HttpMethod.Put : HttpMethod.Head, document.Path);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true, NoCache = true };
        if (publish)
        {
            request.Content = new ByteArrayContent(document.Bytes);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(Json);
        }
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            return Classify(response, publish, document.Tag);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return ReceiptState.Unavailable; }
        catch (HttpRequestException error) when (error.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return ReceiptState.Rejected;
        }
        catch (HttpRequestException) { return ReceiptState.Unavailable; }
    }

    /// <summary>Require exactly one strong matching tag on the expected status. Ignore all response bodies.</summary>
    internal static ReceiptState Classify(HttpResponseMessage response, bool publish, string tag)
    {
        if (!publish && response.StatusCode == HttpStatusCode.NotFound)
        {
            return ReceiptState.Missing;
        }
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return ReceiptState.Conflict;
        }
        if (response.StatusCode == HttpStatusCode.TooManyRequests ||
            response.StatusCode == HttpStatusCode.ServiceUnavailable && response.Headers.NonValidated.Contains(RetryAfter))
        {
            return ReceiptState.Deferred;
        }
        if (response.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or
            HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout)
        {
            return ReceiptState.Unavailable;
        }
        if (response.StatusCode != (publish ? HttpStatusCode.NoContent : HttpStatusCode.OK))
        {
            return ReceiptState.Rejected;
        }
        if (!response.Headers.NonValidated.TryGetValues(nameof(response.Headers.ETag), out var tags) || tags.Count != 1)
        {
            return ReceiptState.Rejected;
        }
        return tags.Single() == tag ? ReceiptState.Confirmed : ReceiptState.Conflict;
    }

    /// <summary>Close only the collector connection pool. The caller owns the ephemeral certificates.</summary>
    public void Dispose() => client.Dispose();
}
