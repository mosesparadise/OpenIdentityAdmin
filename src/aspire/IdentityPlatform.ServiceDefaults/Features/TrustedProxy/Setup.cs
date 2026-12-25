using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.ServiceDefaults.Features.TrustedProxy;

/// <summary>Validates the complete single-hop trust policy at startup, before any requests can arrive.</summary>
internal static class Setup
{
    private const int FirstMulticastOctet = 224;
    private const string Section = "TrustedProxy";
    private const string Address = "Address";
    private const string Authority = "Authority";
    private const string AllowedHosts = "AllowedHosts";
    private const string AutoForward = "FORWARDEDHEADERS_ENABLED";
    private const string EnvironmentAutoForward = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";

    /// <summary>Runs the policy before the framework host filter and any endpoint or protocol middleware.</summary>
    internal static void AddTrustedProxy(this IServiceCollection services, IConfiguration configuration)
    {
        if (Enabled(configuration[AutoForward]) || Enabled(configuration[EnvironmentAutoForward]) ||
            Enabled(Environment.GetEnvironmentVariable(EnvironmentAutoForward)))
        {
            throw new TrustedProxyConfigurationException();
        }

        var policy = configuration.GetSection(Section);
        if (!configuration.GetChildren().Any(setting => setting.Key.Equals(Section, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var authority = policy[Authority];
        if (policy.Value is not null || policy.GetChildren().Any(UnexpectedSetting) ||
            !TryAddress(policy[Address], out var peer) ||
            !ValidAuthority(authority, configuration[AllowedHosts]))
        {
            throw new TrustedProxyConfigurationException();
        }

        services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(new ProxyFilter(peer, authority)));
    }

    /// <summary>Rejects the framework's competing environment-driven trust policy in either hosting model.</summary>
    private static bool Enabled(string? value) => bool.TryParse(value, out var enabled) && enabled;

    /// <summary>Accepts only the two named scalar settings, including environment-provider casing.</summary>
    private static bool UnexpectedSetting(IConfigurationSection setting) =>
        setting.GetChildren().Any() || (!setting.Key.Equals(Address, StringComparison.OrdinalIgnoreCase) &&
            !setting.Key.Equals(Authority, StringComparison.OrdinalIgnoreCase));

    /// <summary>Pins an exact DNS host and optional non-default HTTPS port without path or user info.</summary>
    private static bool ValidAuthority([NotNullWhen(true)] string? authority, string? allowedHosts) =>
        authority is not null && authority.All(char.IsAscii) &&
        Uri.TryCreate(Uri.UriSchemeHttps + Uri.SchemeDelimiter + authority, UriKind.Absolute, out var uri) &&
        uri.HostNameType == UriHostNameType.Dns && uri.Port > 0 &&
        !uri.Host.EndsWith('.') && !uri.Host.Contains('_') && uri.Host == allowedHosts && uri.Authority == authority;

    /// <summary>Requires a single canonical IP literal, excluding wildcard, multicast and scoped addresses.</summary>
    internal static bool TryAddress(string? value, [NotNullWhen(true)] out IPAddress? address) =>
        IPAddress.TryParse(value, out address) && address.ToString() == value &&
        !address.IsIPv4MappedToIPv6 && !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any) &&
        (address.AddressFamily == AddressFamily.InterNetwork
            ? address.GetAddressBytes()[0] is > 0 and < FirstMulticastOctet
            : !address.IsIPv6Multicast && address.ScopeId == 0);
}
