using System.Diagnostics;
using System.Text;
using IdentityPlatform.ServiceDefaults;
using IdentityPlatform.ServiceDefaults.Features.TrustedProxy;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Host.Tests.Features.TrustedProxy;

/// <summary>Checks fail-closed configuration and the safe process diagnostic of every published web service.</summary>
public sealed class ProxyStartupTests
{
    private const string DotnetHost = "DOTNET_HOST_PATH";
    private const string FallbackHost = "dotnet";
    private const string ProxyAddress = "TrustedProxy__Address";
    private const string InvalidSetting = "synthetic-invalid-setting";
    private const string Urls = "ASPNETCORE_URLS";
    private const string LocalAddress = "http://127.0.0.1:0";
    private const int CleanupSeconds = 5;
    private const int TimeoutSeconds = 30;

    /// <summary>Only an absent policy selects direct hosting, including when a JSON provider exposes a null value.</summary>
    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    public void Given_EmptyPolicy_When_Registering_Then_StartupFails(string value)
    {
        const string SectionStart = "{\"TrustedProxy\":";
        const string SectionEnd = "}";
        var builder = WebApplication.CreateBuilder();
        using var json = new MemoryStream(Encoding.UTF8.GetBytes(SectionStart + value + SectionEnd));
        builder.Configuration.AddJsonStream(json);
        Assert.Throws<TrustedProxyConfigurationException>(() => builder.AddPlatformServiceDefaults());
    }

    /// <summary>Every entry point exits before listening with only the fixed failure category.</summary>
    [Theory]
    [InlineData("AuthServer")]
    [InlineData("Admin.Api")]
    [InlineData("Admin.Bff")]
    [InlineData("Worker")]
    public async Task Given_InvalidPolicy_When_HostStarts_Then_ProcessExitsSafely(string service)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
        const string AssemblyPrefix = "IdentityPlatform.";
        const string Extension = ".dll";
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable(DotnetHost) ?? FallbackHost)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, AssemblyPrefix + service + Extension));
        start.Environment[ProxyAddress] = InvalidSetting;
        start.Environment[Urls] = LocalAddress;
        using var process = Process.Start(start)!;
        try
        {
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            Assert.Equal(2, process.ExitCode);
            Assert.Equal("Invalid trusted proxy configuration.", (await error).Trim());
            Assert.Empty(await output);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(CleanupSeconds));
                await process.WaitForExitAsync(cleanup.Token);
            }
        }
    }
}
