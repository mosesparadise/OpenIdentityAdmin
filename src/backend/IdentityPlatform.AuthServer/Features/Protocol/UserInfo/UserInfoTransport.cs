using System.Text;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreHandlers;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace IdentityPlatform.AuthServer.Features.Protocol.UserInfo;

/// <summary>Admits only canonical HTTPS GET bearer headers or POST header/form transport, with no query-token fallback.</summary>
internal sealed class UserInfoTransport(ExtractGetOrPostRequest<ExtractUserInfoRequestContext> native)
    : IOpenIddictServerHandler<ExtractUserInfoRequestContext>
{
    private const int MaximumTokenLength = 16_384;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private const string Bearer = "Bearer ";
    private const string FormType = "application/x-www-form-urlencoded";

    /// <summary>Rejects path aliases, query strings, duplicate or ambiguous credentials before native extraction can normalize them.</summary>
    public async ValueTask HandleAsync(ExtractUserInfoRequestContext context)
    {
        var request = context.Transaction.GetHttpRequest()!;
        if (!request.IsHttps || request.Path.Value != ProtocolOptions.UserInfoPath || request.PathBase.HasValue || request.QueryString.HasValue ||
            request.HttpContext.Features.Get<IHttpRequestFeature>()?.RawTarget != ProtocolOptions.UserInfoPath || request.Headers.ContentEncoding.Count != 0 ||
            request.Headers.Authorization.Count > 1 || request.Headers.Authorization.Count == 1 && !Header(request.Headers.Authorization[0]))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        context.Transaction.SetProperty(typeof(BrowserBinding).FullName!, new BrowserBinding(request));
        if (HttpMethods.IsGet(request.Method))
        {
            if (!Bodyless(request))
            {
                context.Reject(OpenIddictConstants.Errors.InvalidRequest);
                return;
            }
        }
        else if (!HttpMethods.IsPost(request.Method))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        else if (request.Headers.ContentType.Count == 0 && Bodyless(request))
        {
            // The native form extractor requires a media type. Leave bearer extraction and validation to the next native handlers.
            context.Transaction.Request = new OpenIddictRequest();
            return;
        }
        else if (!await AcceptFormAsync(request, context.CancellationToken))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        await native.HandleAsync(context);
    }

    /// <summary>Preserve the original Origin and cookie presence through native authentication and response callbacks.</summary>
    internal sealed class BrowserBinding(HttpRequest request)
    {
        private readonly string?[] origins = request.Headers.Origin.ToArray();
        private readonly bool cookies = request.Headers.ContainsKey(HeaderNames.Cookie);

        /// <summary>Fail closed if the native transaction now refers to a different browser request or transport.</summary>
        internal bool Matches(OpenIddictServerTransaction transaction) => ReferenceEquals(transaction.GetHttpRequest(), request) &&
            origins.SequenceEqual(request.Headers.Origin.ToArray(), StringComparer.Ordinal) && cookies == request.Headers.ContainsKey(HeaderNames.Cookie);
    }

    /// <summary>Require the transport itself to rule out an unread entity, including chunked requests.</summary>
    private static bool Bodyless(HttpRequest request) => request.ContentLength is null or 0 && request.Headers.TransferEncoding.Count == 0 &&
        request.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == false;

    /// <summary>Bound the actual bytes even without Content-Length. Only the original, single, ordinal form field may supply a credential.</summary>
    private static async ValueTask<bool> AcceptFormAsync(HttpRequest request, CancellationToken token)
    {
        if (request.ContentLength > AccountPolicy.BodyBytes || request.Headers.ContentType.Count != 1 ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var media) || !media.MediaType.Equals(FormType, StringComparison.OrdinalIgnoreCase) ||
            request.HttpContext.Features.Get<IFormFeature>() is not null)
        {
            return false;
        }
        var bytes = new byte[AccountPolicy.BodyBytes + 1];
        int used;
        try
        {
            used = await request.Body.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false, token);
        }
        catch (BadHttpRequestException)
        {
            return false;
        }
        if (used > AccountPolicy.BodyBytes || request.ContentLength is { } length && length != used ||
            used != 0 && (request.Headers.Authorization.Count != 0 || bytes.AsSpan(0, used).Contains((byte)'&')))
        {
            return false;
        }
        try
        {
            using var reader = new FormReader(StrictUtf8.GetString(bytes, 0, used))
            {
                KeyLengthLimit = AccountPolicy.FormKeyLength,
                ValueLengthLimit = AccountPolicy.FormValueLength,
                ValueCountLimit = 1
            };
            var fields = await reader.ReadFormAsync(token);
            if (used != 0 && (fields.Count != 1 || fields.Keys.Single() != OpenIddictConstants.Parameters.AccessToken ||
                fields.Values.Single() is not { Count: 1 } values || !Token(values[0])))
            {
                return false;
            }
            request.HttpContext.Features.Set<IFormFeature>(new FormFeature(new FormCollection(fields)));
            return true;
        }
        catch (Exception error) when (error is InvalidDataException or DecoderFallbackException)
        {
            return false;
        }
    }

    /// <summary>Allows only one bounded RFC bearer credential; native cryptography still establishes its validity.</summary>
    private static bool Header(string? value) => value is not null && value.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase) && Token(value[Bearer.Length..]);

    /// <summary>Rejects empty, whitespace and comma-combined credentials before any native parsing.</summary>
    private static bool Token(string? value) => value is { Length: > 0 and <= MaximumTokenLength } &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_' or '~' or '+' or '/' or '=');
}
