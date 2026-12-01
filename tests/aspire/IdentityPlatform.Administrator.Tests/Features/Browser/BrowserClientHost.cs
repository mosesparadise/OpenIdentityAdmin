using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Hosts isolated test clients over real loopback HTTPS without retaining callback URLs in request logs.</summary>
internal static class BrowserClientHost
{
    private const int ShutdownSeconds = 10;

    /// <summary>Builds a trusted HTTPS listener with a bounded shutdown and a dynamic port.</summary>
    internal static WebApplication Create()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Logging.ClearProviders();
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(ShutdownSeconds));
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, listener => listener.UseHttps()));
        return builder.Build();
    }

    /// <summary>Starts the configured routes and resolves the bound port for the selected development certificate name.</summary>
    internal static async Task<Uri> StartAsync(WebApplication application, string host)
    {
        await application.StartAsync(TestContext.Current.CancellationToken);
        var bound = new Uri(application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
        return new UriBuilder(Uri.UriSchemeHttps, host, bound.Port).Uri;
    }
}
