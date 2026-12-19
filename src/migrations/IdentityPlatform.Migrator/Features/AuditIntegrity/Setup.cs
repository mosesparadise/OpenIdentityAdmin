using System.Globalization;
using System.Text.Json;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Features.Database;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Migrator.Features.AuditIntegrity;

/// <summary>Freeze the selected partition and spool with its credential scope during composition.</summary>
internal sealed record IntegrityRequest(AuditJournal Journal, string Directory, int Page, EvidenceRequest? Evidence)
{
    internal bool UsesSessions => Journal is AuditJournal.Browser or AuditJournal.Ticket;
}

/// <summary>Inspect a read-only journal without combining database credentials or activating delivery.</summary>
internal static class Setup
{
    private const string Journal = "AuditIntegrity:Journal", DirectorySetting = "AuditIntegrity:Directory", Page = "AuditIntegrity:Page";
    private const string Invalid = "Invalid audit integrity configuration.";
    private const string Failed = "Audit verification failed. Check the selected schema and private directory.";
    private const string Match = "Audit evidence matches.", Difference = "Audit evidence differs.";
    private const int Mismatch = 7, SweepMinutes = 15;
    private const int DeadlineSeconds = 60, Findings = 3, More = 4, Empty = 5, Limit = 6;

    /// <summary>Require a named journal and dedicated directory. Never default to an all-store scan.</summary>
    internal static IntegrityRequest AddIntegrityRequest(this HostApplicationBuilder builder, MigratorOperation operation)
    {
        var configuration = builder.Configuration;
        var journal = configuration[Journal] switch
        {
            nameof(AuditJournal.Platform) => AuditJournal.Platform,
            nameof(AuditJournal.Browser) => AuditJournal.Browser,
            nameof(AuditJournal.Ticket) => AuditJournal.Ticket,
            _ => throw new ArgumentException(Invalid)
        };
        var directory = configuration[DirectorySetting];
        var page = 0;
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory) ||
            configuration[Page] is { } raw && (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out page) ||
                page > HandoffVerification.MaximumPage))
        {
            throw new ArgumentException(Invalid);
        }
        var evidence = EvidenceRequest.Read(configuration, operation, configuration[Page]);
        var request = new IntegrityRequest(journal, directory, page, evidence);
        builder.Services.AddSingleton(request);
        return request;
    }

    /// <summary>Distinguish a completed comparison with findings from a failed command. Never log exception or event material.</summary>
    internal static async Task<int> VerifyHandoffAsync(this IHost host)
    {
        var request = host.Services.GetRequiredService<IntegrityRequest>();
        var timeout = request.Evidence is null ? TimeSpan.FromSeconds(DeadlineSeconds) : TimeSpan.FromMinutes(SweepMinutes);
        using var deadline = new CancellationTokenSource(timeout);
        try
        {
            var (report, record) = await InspectAsync(host.Services, request, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            if (record is not null)
            {
                if (request.Evidence?.Baseline is { } expected)
                {
                    Console.WriteLine(record == expected ? Match : Difference);
                    return record == expected ? 0 : Mismatch;
                }
                Console.Write(record + EvidenceRequest.Terminator);
                return 0;
            }
            Console.WriteLine(JsonSerializer.Serialize(report, JsonSerializerOptions.Web));
            return ExitCode(report);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Console.Error.WriteLine(Failed);
            return 1;
        }
    }

    /// <summary>Never signal clean completion when more receipts remain or a file could not be verified.</summary>
    internal static int ExitCode(HandoffReport report)
    {
        if (report.Examined == 0)
        {
            return Empty;
        }
        if (report.Verified != report.Examined)
        {
            return Findings;
        }
        if (report.HasMore)
        {
            return report.Page == HandoffVerification.MaximumPage ? Limit : More;
        }
        return 0;
    }

    /// <summary>Validate only the selected store's exact migration history before inspecting its acknowledgements.</summary>
    private static async Task<(HandoffReport Report, string? Record)> InspectAsync(IServiceProvider services,
        IntegrityRequest request, CancellationToken token)
    {
        await using var scope = services.CreateAsyncScope();
        DbContext db;
        if (request.UsesSessions)
        {
            var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
            await Readiness.RequireReadyAsync<AdminSessionDbContext>(services, SchemaCatalog.Sessions(sessions.GetDatabaseProvider()), token);
            db = sessions;
        }
        else
        {
            var platform = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await Readiness.RequireReadyAsync<PlatformDbContext>(services, SchemaCatalog.Platform(platform.GetDatabaseProvider()), token);
            db = platform;
        }
        if (request.Evidence is { } evidence)
        {
            return await HandoffVerification.CaptureAsync(db, request.Journal, request.Directory, evidence.Snapshot, token);
        }
        return (await HandoffVerification.CheckAsync(db, request.Journal, request.Directory, request.Page, token), null);
    }
}
