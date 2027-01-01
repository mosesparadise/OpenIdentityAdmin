using System.Net;
using IdentityPlatform.Administrator.Tests.Features.ProtocolAdmission;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Interrupt one synthetic token response on the real Kestrel transport after managed commit and cleanup.</summary>
internal sealed class MachinePublicationFault : IStartupFilter
{
    private const string Endpoint = "/connect/token", Discovery = "/.well-known/openid-configuration";
    private const string Issued = "machine-token-issued", Denied = "Too many sign-in requests. Wait a minute and try again.";
    private const int WaitSeconds = 5;
    private readonly ManagedIssuanceSaveFault rollback = new() { Event = Issued, Witness = () => Task.CompletedTask };
    private readonly IssuerAdmissionClock clock = new();
    private Func<HttpContext, RequestDelegate, Task>? pending;
    private int lost, rolled, cancelled;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Inject only the test clock, late save fault and one-shot live transport hook in this disposable issuer.</summary>
    internal void Register(IServiceCollection services)
    {
        clock.Configure(services);
        rollback.Configure(services);
        services.AddSingleton<IStartupFilter>(this);
    }

    /// <summary>Attach to the original response outside product capture so a send failure cannot substitute for a rollback.</summary>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((HttpContext http, RequestDelegate invoke) =>
            http.Request.Path == Endpoint && Interlocked.Exchange(ref pending, null) is { } intercept
                ? intercept(http, invoke) : invoke(http));
        next(app);
    };

    /// <summary>Throw immediately after the real audit save but before the first issuance transaction commits.</summary>
    internal async Task RollbackAsync(ManagedCacheTestContext machine)
    {
        clock.LeaveAttempts(1);
        using var response = await SendAsync(machine, Token);
        await ManagedCacheTestContext.UnavailableAsync(response);
        Assert.True(rollback.Fired);
        await RequireDeniedAsync(machine);
    }

    /// <summary>Disconnect immediately before an admitted response would start, leaving the native token and audit committed.</summary>
    internal async Task DisconnectAsync(ManagedCacheTestContext machine)
    {
        clock.LeaveAttempts(1);
        Arm(LoseAsync);
        await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(machine, Token));
        await RequireDeniedAsync(machine);
        Assert.Equal(1, Volatile.Read(ref lost));
    }

    /// <summary>Cancel the client at live response start and require the real server to observe the original request cancellation.</summary>
    internal async Task CancelAsync(ManagedCacheTestContext machine)
    {
        clock.LeaveAttempts(1);
        using var client = CancellationTokenSource.CreateLinkedTokenSource(Token);
        Arm((http, invoke) =>
        {
            var aborted = http.RequestAborted;
            http.Response.OnStarting(async () =>
            {
                Assert.Equal(StatusCodes.Status200OK, http.Response.StatusCode);
                var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                using var registration = aborted.Register(() => observed.TrySetResult());
                await client.CancelAsync();
                await observed.Task.WaitAsync(TimeSpan.FromSeconds(WaitSeconds), Token);
                Interlocked.Increment(ref cancelled);
            });
            return invoke(http);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendAsync(machine, client.Token));
        await RequireDeniedAsync(machine);
        Assert.Equal(1, Volatile.Read(ref cancelled));
    }

    /// <summary>A genuine successful exchange delayed across a full window must never open a slot in the next one.</summary>
    internal async Task RolloverAsync(ManagedCacheTestContext machine)
    {
        clock.LeaveAttempts(1);
        Arm((http, invoke) =>
        {
            http.Response.OnStarting(() =>
            {
                Assert.Equal(StatusCodes.Status200OK, http.Response.StatusCode);
                clock.LeaveAttempts(0);
                Interlocked.Increment(ref rolled);
                return Task.CompletedTask;
            });
            return invoke(http);
        });
        using var response = await SendAsync(machine, Token);
        await RequireDeniedAsync(machine);
        Assert.Equal(1, Volatile.Read(ref rolled));
        clock.Advance();
        await MachineClientProtocol.RequireAccessAsync(machine.Http.IssuerClient, response, machine.Id);
    }

    /// <summary>Intercept only one token request. Never resubmit an exchange whose result was lost.</summary>
    private void Arm(Func<HttpContext, RequestDelegate, Task> intercept) =>
        Assert.Null(Interlocked.CompareExchange(ref pending, intercept, null));

    /// <summary>Lose only a genuine post-commit success and restore the live feature graph on every exit.</summary>
    private async Task LoseAsync(HttpContext http, RequestDelegate invoke)
    {
        var original = http.Features.GetRequiredFeature<IHttpResponseBodyFeature>();
        var loss = new NativeLostResponse(http, original, () => Interlocked.Increment(ref lost));
        http.Features.Set<IHttpResponseBodyFeature>(loss);
        try
        {
            await invoke(http);
        }
        catch (Exception failure) when (loss.Caused(failure)) { }
        finally { http.Features.Set(original); }
    }

    /// <summary>Use the real credential and final slot for exactly one fresh machine request.</summary>
    private static Task<HttpResponseMessage> SendAsync(ManagedCacheTestContext machine, CancellationToken token) =>
        MachineClientProtocol.TokenAsync(machine.Http.IssuerClient, machine.ClientIdentifier, ManagedConsentTest.ApiScope, machine.Secret, token);

    /// <summary>Wait for server cleanup even after client cancellation and verify no delayed credit using independent discovery.</summary>
    private static async Task RequireDeniedAsync(ManagedCacheTestContext machine)
    {
        await machine.Http.Environment.JoinIssuerAsync();
        using var denied = await machine.Http.IssuerClient.GetAsync(Discovery, Token);
        Assert.Equal(HttpStatusCode.TooManyRequests, denied.StatusCode);
        Assert.Equal(Denied, await denied.Content.ReadAsStringAsync(Token));
        Assert.True(denied.Headers.CacheControl?.NoStore);
        Assert.Null(denied.Headers.Location);
    }
}
