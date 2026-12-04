using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.ProtocolTransport;

/// <summary>Owns a dormant nonstreaming protocol invocation through response admission and actual cleanup.</summary>
internal static class ProtocolHttpBoundary
{
    /// <summary>Aborts transport at the original deadline but never detaches work that still references its HTTP context.</summary>
    internal static Task RunAsync(HttpContext context, IServiceScopeFactory factory, TimeProvider clock,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation) =>
        RunAsync(context, factory, new ProtocolStorageRequest(clock, context.RequestAborted), operation);

    /// <summary>Retains a budget started before asynchronous host classification so entering owned execution cannot renew the request.</summary>
    internal static async Task RunAsync(HttpContext context, IServiceScopeFactory factory, ProtocolStorageRequest request,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var capture = new ProtocolResponseCapture(request);
        request.BindResponse(capture);
        var features = new ProtocolResponseFeatures(context, capture);
        var response = features.Response;
        await using var deadline = new ProtocolResponseDeadline(context, request);
        if (response.HasStarted)
        {
            context.Abort();
            throw ProtocolStorageOwner.Unavailable();
        }
        foreach (var header in response.Headers)
        {
            capture.Headers[header.Key] = header.Value;
        }
        try
        {
            // Framework input-pipe cleanup belongs to the original host, before any owned child response/services exist.
            _ = context.Request.BodyReader;
            features.Install();
            var outcome = await InvokeAsync(context, factory, operation, request, capture, features);
            await request.DrainAsync();
            request.RequirePublication(outcome);
            features.Restore();
            if (outcome == ProtocolResponseOutcome.NativeError)
            {
                if (DiagnosticRoute(context) is { } route)
                {
                    Console.Error.WriteLine("OIDCONSENTCHECK " + route + " NativeError");
                }
                await RejectAsync(response, features.Body, features.Cancellation);
            }
            else
            {
                await PublishAsync(response, features.Body, capture, request, outcome);
            }
        }
        catch (Exception error)
        {
            if (DiagnosticRoute(context) is { } route)
            {
                WriteSyntheticFailure(route, error, System.Diagnostics.Stopwatch.GetElapsedTime(started));
            }
            request.Fail();
            try
            {
                await request.DrainAsync();
            }
            finally
            {
                features.Restore();
                if (deadline.Expired || features.Cancellation.IsCancellationRequested || response.HasStarted)
                {
                    context.Abort();
                }
                else
                {
                    await RejectAsync(response, features.Body, features.Cancellation);
                }
            }
        }
        finally { features.Restore(); }
    }

    /// <summary>Maps only the two synthetic diagnostic routes to finite labels.</summary>
    private static string? DiagnosticRoute(HttpContext context)
    {
        if (context.Request.Path == "/connect/authorize" && HttpMethods.IsGet(context.Request.Method))
        {
            return "Authorize";
        }
        return context.Request.Path == "/account/application/sign-in" && HttpMethods.IsPost(context.Request.Method) ? "Form" : null;
    }

    /// <summary>Records only implementation file names and numeric line/IL offsets for this isolated synthetic run.</summary>
    private static void WriteSyntheticFailure(string route, Exception error, TimeSpan elapsed)
    {
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "ManagedHumanOperation", "ManagedHumanInvariant", "ManagedHumanSnapshot", "ManagedRegistrationState", "ManagedHumanCandidates",
            "ManagedHumanBinding", "ManagedAuthentication", "ManagedScopeBinding", "ManagedScopeReferences", "ManagedLoginRules",
            "ProtocolStorageOwner", "ProtocolStorageRequest", "ProtocolStorageOperation", "ProtocolStorageTransaction", "ProtocolStorageScope",
            "ProtocolResponseCapture", "ProtocolResponseTransfer", "ManagedResponseFreeze", "ManagedAccountBoundary",
            "ManagedAccountRequest", "ManagedCeremonyLocks", "CeremonyLocks", "CeremonyTransaction", "FactorTransaction", "ProtocolStorageRows",
            "ManagedDecision", "ManagedIssuance", "ManagedEndpointDecision", "ManagedEntryPublication", "ManagedPublication",
            "ManagedCredential", "ManagedAdmission", "ManagedRequestAdmission", "ManagedAuthorization", "ManagedIssuanceCoordinator",
            "ProtocolStorageLifetime", "ProtocolStoragePhase", "ProtocolStorageCheckpoint", "ProtocolStorageChild", "ProtocolStorageSelection",
            "ProtocolHttpBoundary", "ManagedFormPolicy", "ManagedDemand", "ManagedLoginInteraction", "ProtocolResponseFeatures"
        };
        var frames = new List<string>();
        for (var current = error; current is not null && frames.Count < 48; current = current.InnerException)
        {
            foreach (var frame in new System.Diagnostics.StackTrace(current, true).GetFrames())
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(frame.GetFileName());
                if (name is not null && names.Contains(name) && frames.Count < 48)
                {
                    frames.Add(FormattableString.Invariant($"{name}.{frame.GetFileLineNumber()}.{frame.GetILOffset()}"));
                }
            }
        }
        var kind = error switch
        {
            OperationCanceledException => "Cancellation",
            TimeoutException => "Timeout",
            Microsoft.EntityFrameworkCore.DbUpdateException => "Persistence",
            System.Data.Common.DbException => "Database",
            _ => "Other"
        };
        Console.Error.WriteLine(FormattableString.Invariant($"OIDCHECKTIME {route} {(long)elapsed.TotalMilliseconds}"));
        Console.Error.WriteLine("OIDCONSENTCHECK " + route + " " + kind + " " + string.Join(",", frames));
    }

    /// <summary>Keeps native callbacks and their owned services together before the request owner begins disposal.</summary>
    private static Task<ProtocolResponseOutcome> InvokeAsync(HttpContext context, IServiceScopeFactory factory,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation,
        ProtocolStorageRequest request, ProtocolResponseCapture capture, ProtocolResponseFeatures features) => request.RunAsync(factory, async (scope, token) =>
    {
        context.RequestServices = scope.Services;
        context.RequestAborted = token;
        try
        {
            var outcome = await operation(context, scope, token);
            features.RequireIntact(request);
            await capture.SealAsync();
            features.RequireIntact(request);
            request.RequirePublication(outcome);
            return outcome;
        }
        finally { await capture.JoinCallbacksAsync(); }
    });

    /// <summary>Transfers only an admitted finite response and keeps the original watchdog active throughout actual sending.</summary>
    private static Task PublishAsync(IHttpResponseFeature response, IHttpResponseBodyFeature body,
        ProtocolResponseCapture capture, ProtocolStorageRequest request, ProtocolResponseOutcome outcome) =>
        ProtocolResponseTransfer.PublishAsync(response, body, capture, () => request.RequirePublication(outcome), request.Token);

    /// <summary>Publishes no staged success material when native rejection has no verified response permit.</summary>
    private static Task RejectAsync(IHttpResponseFeature response, IHttpResponseBodyFeature body, CancellationToken token) =>
        ProtocolResponseTransfer.RejectAsync(response, body, token);

}
