using System.Diagnostics;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using Verify = IdentityPlatform.Migrator.Features.AuditIntegrity.Setup;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Drive the real single-store entry point with an unusable connection for the other store.</summary>
internal sealed class HandoffCommand(string provider, string connection, string directory, Guid id)
{
    private const string Canary = "private-canary", Platform = "Platform";
    private const int DigestLength = 64;
    private static readonly string Digest = new('A', DigestLength);
    private const string Dotnet = "dotnet", Operation = "--Operation", Name = "verify-audit-handoff";
    private const string PlatformKey = "ConnectionStrings__platform", SessionsKey = "ConnectionStrings__adminsessions";
    private const string ProviderKey = "Database__Provider", Root = "AuditIntegrity__Directory", Partition = "AuditIntegrity__Journal";
    private const string Failed = "Audit verification failed. Check the selected schema and private directory.";
    internal string Provider => provider;
    internal string Directory => directory;
    internal Guid Id => id;

    /// <summary>Restrict standard output to the exact aggregate response. Never include private material in failed assertions.</summary>
    internal async Task RequireAsync(string journal, int code, HandoffReport? expected, CancellationToken token)
    {
        var text = await RunAsync(journal, Name, code, token, expected is null ? Failed : string.Empty);
        Assert.True(text.Trim() == (expected is null ? string.Empty : JsonSerializer.Serialize(expected, JsonSerializerOptions.Web)));
    }

    /// <summary>Run the published entry point without mixing the selected store with the other credential.</summary>
    internal async Task<string> RunAsync(string journal, string operation, int code, CancellationToken token,
        string expectedError = "", Dictionary<string, string>? settings = null)
    {
        var start = new ProcessStartInfo(Dotnet) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Verify).Assembly.Location);
        start.ArgumentList.Add(Operation);
        start.ArgumentList.Add(operation);
        foreach (var setting in settings ?? [])
        {
            start.Environment[setting.Key] = setting.Value;
        }
        start.Environment[ProviderKey] = provider;
        start.Environment[PlatformKey] = journal == Platform ? connection : Canary;
        start.Environment[SessionsKey] = journal == Platform ? Canary : connection;
        start.Environment[Root] = directory;
        start.Environment[Partition] = journal;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(token);
        var error = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.WaitForExitAsync(token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        Assert.Equal(code, process.ExitCode);
        var text = await output;
        var diagnostic = (await error).Trim();
        Assert.False(text.Contains(Canary) || text.Contains(id.ToString()) || text.Contains(Digest) || text.Contains(connection));
        Assert.True(diagnostic == expectedError);
        return text;
    }
}
