using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.ServiceDefaults.Features.TrustedProxy;

/// <summary>Consumes one trusted proxy hop without accepting any forwarded authority or path rewrite.</summary>
internal sealed class ProxyFilter(IPAddress peer, string authority) : IStartupFilter
{
    private const string ForwardedFor = "X-Forwarded-For";
    private const string ForwardedProto = "X-Forwarded-Proto";
    private const string ForwardedPrefix = "X-Forwarded-";
    private const string OriginalPrefix = "X-Original-";
    private const string Forwarded = "Forwarded";
    private const string RealIp = "X-Real-IP";
    private const string NoStore = "no-store";

    /// <summary>Stops invalid requests before routing, cookies, rate limiting and issuer resolution.</summary>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(Forward);
        next(app);
    };

    /// <summary>Validates the original connection first and replaces only the verified scheme and client address.</summary>
    private Task Forward(HttpContext context, RequestDelegate next)
    {
        var headers = context.Request.Headers;
        var connection = context.Connection;
        if (!peer.MapToIPv6().Equals(connection.RemoteIpAddress?.MapToIPv6()) ||
            headers[HeaderNames.Host] is not [var host] || host != authority ||
            headers.Keys.Any(Ambiguous) ||
            headers[ForwardedProto] is not [var scheme] || scheme != Uri.UriSchemeHttps ||
            headers[ForwardedFor] is not [var client] || !Setup.TryAddress(client, out var address))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.Headers.CacheControl = NoStore;
            return Task.CompletedTask;
        }

        headers.Remove(ForwardedProto);
        headers.Remove(ForwardedFor);
        context.Request.Scheme = Uri.UriSchemeHttps;
        connection.RemoteIpAddress = address;
        connection.RemotePort = 0;
        return next(context);
    }

    /// <summary>Refuses competing forwarding information, even when it agrees with the configured authority.</summary>
    private static bool Ambiguous(string name) =>
        name.Equals(Forwarded, StringComparison.OrdinalIgnoreCase) ||
        name.Equals(RealIp, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(OriginalPrefix, StringComparison.OrdinalIgnoreCase) ||
        (name.StartsWith(ForwardedPrefix, StringComparison.OrdinalIgnoreCase) &&
            !name.Equals(ForwardedFor, StringComparison.OrdinalIgnoreCase) &&
            !name.Equals(ForwardedProto, StringComparison.OrdinalIgnoreCase));
}
