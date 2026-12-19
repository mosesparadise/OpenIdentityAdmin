using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Protection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Inject faults independently of the sender, including a lost reply after durable acceptance.</summary>
internal enum CollectorFault
{
    None, BeforeCommit, AfterCommit, Offline, SlowDown, Redirect, WrongTag, NoTag
}

/// <summary>One ephemeral TLS listener per synthetic journal. Its private disk storage survives a listener restart.</summary>
internal sealed class DisposableCollector(string directory, AuditJournal journal) : IAsyncDisposable
{
    private const string Prefix = "/v1/audit/", Extension = ".json", Json = "application/json";
    private const string Redirect = "https://127.0.0.1:1/invalid", Delay = "30";
    private const int KeyLength = 64, Maximum = 8192, Version = 1;
    private WebApplication? app;
    private int requests, writes;
    internal int Requests => Volatile.Read(ref requests);
    internal int Writes => Volatile.Read(ref writes);
    internal CollectorFault Fault
    {
        get; set;
    }
    internal int Port => new Uri(app!.Urls.Single()).Port;

    /// <summary>Bind an ephemeral loopback endpoint with no request logging, external settings or ambient authentication.</summary>
    internal async Task StartAsync(CollectorCredentials credentials, CancellationToken token)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.Limits.MaxRequestBodySize = Maximum;
            server.Listen(IPAddress.Loopback, 0, listener => listener.UseHttps(credentials.Configure));
        });
        app = builder.Build();
        app.Run(HandleAsync);
        await app.StartAsync(token);
    }

    /// <summary>Reject any other journal, key shape, query, method or ambient identity. HEAD never returns content.</summary>
    private async Task HandleAsync(HttpContext context)
    {
        Interlocked.Increment(ref requests);
        var request = context.Request;
        var response = context.Response;
        var route = Prefix + journal + '/';
        var path = request.Path.Value!;
        if (!path.StartsWith(route, StringComparison.Ordinal) || path.Length != route.Length + KeyLength ||
            !path[route.Length..].All(char.IsAsciiHexDigitUpper) || request.QueryString.HasValue ||
            request.Headers.Authorization.Count != 0 || request.Headers.Cookie.Count != 0)
        {
            response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var key = Convert.ToHexString(Convert.FromHexString(path[route.Length..]));
        if (HttpMethods.IsHead(request.Method))
        {
            RequireReceipt(response, key);
        }
        else if (HttpMethods.IsPut(request.Method))
        {
            await StoreAsync(context, key);
        }
        else
        {
            response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        }
    }

    /// <summary>Read the stored bytes again on every probe. Sync even a previously interrupted directory update.</summary>
    private void RequireReceipt(HttpResponse response, string key)
    {
        var path = Path.Combine(PrivateStorage.RequireDirectory(directory), key + Extension);
        try
        {
            _ = File.GetAttributes(path);
        }
        catch (FileNotFoundException)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        var bytes = PrivateStorage.ReadBoundedFile(PrivateStorage.RequireCredentialFile(path));
        if (bytes.Length > Maximum || !Canonical(bytes, key))
        {
            response.StatusCode = StatusCodes.Status409Conflict;
            return;
        }
        AuditDirectory.Flush(directory);
        response.Headers.ETag = Tag(bytes);
        response.StatusCode = StatusCodes.Status200OK;
    }

    /// <summary>Return a receipt only after the independent private file and directory are durable.</summary>
    private async Task StoreAsync(HttpContext context, string key)
    {
        var attempt = Interlocked.Increment(ref writes);
        var response = context.Response;
        var request = context.Request;
        if (request.ContentLength is not (> 0 and <= Maximum) || request.ContentType != Json || request.Headers.ContentEncoding.Count != 0)
        {
            response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        var bytes = new byte[request.ContentLength.Value];
        await request.Body.ReadExactlyAsync(bytes, context.RequestAborted);
        if (!Canonical(bytes, key))
        {
            response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (Interrupt(response, attempt))
        {
            return;
        }
        try
        {
            await new AuditSpool(directory).StoreAsync(key, bytes, context.RequestAborted);
        }
        catch (InvalidDataException)
        {
            response.StatusCode = StatusCodes.Status409Conflict;
            return;
        }
        if (Fault == CollectorFault.AfterCommit)
        {
            context.Abort();
            return;
        }
        if (Fault != CollectorFault.NoTag)
        {
            response.Headers.ETag = Fault == CollectorFault.WrongTag ? Tag([]) : Tag(bytes);
        }
        response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>Check key, version and exact shape independently of the publisher. Reject extra or duplicated fields.</summary>
    private bool Canonical(byte[] bytes, string key)
    {
        try
        {
            var value = JsonSerializer.Deserialize<Envelope>(bytes, JsonSerializerOptions.Web);
            return value is { Version: Version, Audit: not null } && value.Id == key && value.Journal == journal.ToString() &&
                bytes.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web));
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Model a transient refusal, an explicit deferral and a redirect without persisting the request.</summary>
    private bool Interrupt(HttpResponse response, int attempt)
    {
        if (Fault == CollectorFault.Redirect)
        {
            response.Redirect(Redirect, permanent: false, preserveMethod: true);
            return true;
        }
        if (Fault == CollectorFault.SlowDown)
        {
            response.Headers.RetryAfter = Delay;
        }
        if (Fault is CollectorFault.Offline or CollectorFault.SlowDown || (Fault == CollectorFault.BeforeCommit && attempt == 1))
        {
            response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return true;
        }
        return false;
    }

    /// <summary>Calculate the strong validator independently over the bytes held by the receiver.</summary>
    private static string Tag(byte[] bytes) => $"\"{Convert.ToHexString(SHA256.HashData(bytes))}\"";

    /// <summary>Stop the listener without deleting the separately owned archive.</summary>
    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }
    }

    private sealed record Envelope(int Version, string Id, string Journal, AuditEntry Audit);
}
