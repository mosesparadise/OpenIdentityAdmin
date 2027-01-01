using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.ProtocolTransport;

/// <summary>Owns a dormant nonstreaming protocol invocation through response admission and actual cleanup.</summary>
internal static class ProtocolHttpBoundary
{
    /// <summary>Aborts transport at the original deadline but never detaches work that still references its HTTP context.</summary>
    internal static Task<bool> RunAsync(HttpContext context, IServiceScopeFactory factory, TimeProvider clock,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation) =>
        RunAsync(context, factory, new ProtocolStorageRequest(clock, context.RequestAborted), operation);

    /// <summary>Retains the original budget and reports transfer only after guarded completion. A fallback or abort never confirms publication.</summary>
    internal static async Task<bool> RunAsync(HttpContext context, IServiceScopeFactory factory, ProtocolStorageRequest request,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation)
    {
        using var capture = new ProtocolResponseCapture(request);
        request.BindResponse(capture);
        var features = new ProtocolResponseFeatures(context, capture);
        var deadline = new ProtocolResponseDeadline(context, request);
        bool published;
        await using (deadline)
        {
            published = await RunGuardedAsync(context, factory, request, operation, capture, features, deadline);
        }
        return published && !deadline.Expired && !features.Cancellation.IsCancellationRequested;
    }

    /// <summary>Distinguish complete transfer of the admitted response from fallback output or an interrupted write.</summary>
    private static async Task<bool> RunGuardedAsync(HttpContext context, IServiceScopeFactory factory, ProtocolStorageRequest request,
        Func<HttpContext, ProtocolStorageScope, CancellationToken, ValueTask<ProtocolResponseOutcome>> operation,
        ProtocolResponseCapture capture, ProtocolResponseFeatures features, ProtocolResponseDeadline deadline)
    {
        var response = features.Response;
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
                await RejectAsync(response, features.Body, features.Cancellation);
                return false;
            }
            await PublishAsync(response, features.Body, capture, request, outcome);
            return true;
        }
        catch
        {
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
            return false;
        }
        finally { features.Restore(); }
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
