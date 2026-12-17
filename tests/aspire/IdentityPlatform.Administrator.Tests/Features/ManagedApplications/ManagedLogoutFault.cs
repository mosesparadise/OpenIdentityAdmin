using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Server;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Inject a real child response callback and a separate failure after the actual logout audit save.</summary>
internal sealed class ManagedLogoutFault : SaveChangesInterceptor
{
    private const string Event = "managed-session-ended", Foreign = "https://foreign.example.test/", Failure = "Synthetic audit failure.";
    private HttpContext? request;
    internal bool InjectRedirect
    {
        get; set;
    }
    internal bool Changed
    {
        get; private set;
    }
    internal bool FailAudit
    {
        get; set;
    }
    internal bool Failed
    {
        get; private set;
    }

    /// <summary>Capture only the requested native event, then register the callback in the new managed child scope.</summary>
    internal void Configure(IServiceCollection services)
    {
        services.AddOpenIddict().AddServer(server => server.AddEventHandler<OpenIddictServerEvents.ValidateEndSessionRequestContext>(handler =>
            handler.SetOrder(int.MaxValue).UseInlineHandler(context =>
            {
                if (InjectRedirect)
                {
                    request = context.Transaction.GetHttpRequest()!.HttpContext;
                }
                return ValueTask.CompletedTask;
            })));
        services.AddDbContext<PlatformDbContext>((_, options) =>
        {
            options.AddInterceptors(this);
            if (request is { } current)
            {
                request = null;
                InjectRedirect = false;
                current.Response.OnStarting(() =>
                {
                    Changed = true;
                    current.Response.Redirect(Foreign);
                    return Task.CompletedTask;
                });
            }
        });
    }

    /// <summary>Simulate failure after the real database write but before commit.</summary>
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (FailAudit && eventData.Context is PlatformDbContext database &&
            database.ChangeTracker.Entries<SecurityAuditIntent>().Any(entry => entry.Entity.Event == Event))
        {
            FailAudit = false;
            Failed = true;
            throw new InvalidOperationException(Failure);
        }
        return ValueTask.FromResult(result);
    }
}
