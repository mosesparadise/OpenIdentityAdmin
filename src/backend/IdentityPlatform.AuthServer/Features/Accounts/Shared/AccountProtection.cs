using System.Threading.RateLimiting;

namespace IdentityPlatform.AuthServer.Features.Accounts.Shared;

/// <summary>Registers the shared bounded account pipeline exactly once per account composition.</summary>
internal static class AccountProtection
{
    /// <summary>Installs request deadlines, admission limits and diagnostic suppression without enabling protocol routes.</summary>
    internal static IServiceCollection AddAccountProtection(this IServiceCollection services)
    {
        services.AddRequestTimeouts(options => options.DefaultPolicy = new()
        {
            Timeout = TimeSpan.FromSeconds(AccountPolicy.RequestSeconds),
            TimeoutStatusCode = StatusCodes.Status503ServiceUnavailable
        });
        services.AddSingleton(_ => new IssuerAdmissionWindow(TimeProvider.System));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, token) => WriteDenialAsync(context.HttpContext, token);
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(Concurrency);
        });
        AccountDiagnostics.SuppressSecrets(services);
        return services;
    }

    /// <summary>Places safe error handling before admission and downstream account processing.</summary>
    internal static WebApplication UseAccountProtection(this WebApplication app, bool pilot)
    {
        if (pilot)
        {
            app.UseMiddleware<Protocol.Protection.PilotRequestProtection>();
        }
        else
        {
            app.UseMiddleware<AccountRequestProtection>();
        }
        app.UseStatusCodePages(AccountPolicy.TextContentType, AccountPolicy.StatusMessage);
        var window = app.Services.GetRequiredService<IssuerAdmissionWindow>();
        app.Use((HttpContext http, RequestDelegate next) => AdmitAsync(window, http, next));
        app.UseRateLimiter();
        return app;
    }

    /// <summary>Charge before concurrency admission and keep the charge unless the owned token response completed.</summary>
    private static async Task AdmitAsync(IssuerAdmissionWindow window, HttpContext http, RequestDelegate next)
    {
        if (!Protected(http))
        {
            await next(http);
            return;
        }
        var credit = window.TryReserve();
        if (credit is null)
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await WriteDenialAsync(http, http.RequestAborted);
            return;
        }
        var aborted = http.RequestAborted;
        await next(http);
        if (Protocol.Hosting.ProtocolHosting.TakeMachinePublication(http) && !aborted.IsCancellationRequested)
        {
            credit();
        }
    }

    /// <summary>Rejects excess concurrent account work without a resource-retaining queue.</summary>
    private static RateLimitPartition<string> Concurrency(HttpContext context) => Protected(context)
        ? RateLimitPartition.GetConcurrencyLimiter(AccountPolicy.Partition, _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = AccountPolicy.ConcurrentRequests,
            QueueLimit = 0
        }) : RateLimitPartition.GetNoLimiter(AccountPolicy.OperationalPartition);

    /// <summary>Identifies account and protocol paths independently of which feature supplied the endpoint.</summary>
    private static bool Protected(HttpContext context) => context.Request.Path.StartsWithSegments(AccountPolicy.AccountPrefix) ||
        context.Request.Path.StartsWithSegments(AccountPolicy.ProtocolPrefix) || context.Request.Path.StartsWithSegments(AccountPolicy.MetadataPrefix);

    /// <summary>Returns a fixed denial without request data or exception details.</summary>
    private static async ValueTask WriteDenialAsync(HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.ContentType = AccountPolicy.TextContentType;
        await context.Response.WriteAsync(AccountPolicy.RateDenied, cancellationToken);
    }
}
