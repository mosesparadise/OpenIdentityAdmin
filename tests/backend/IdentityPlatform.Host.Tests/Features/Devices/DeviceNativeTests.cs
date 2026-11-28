using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Exercises the request snapshot, original transaction ownership and native dispatch outcomes within disposable request scopes.</summary>
public sealed class DeviceNativeTests
{
    private const string Issuer = "https://device.example.test/";
    private const string Client = "device-service";
    private const string Other = "other-device";
    private const string AuthorizationPath = "/connect/device";
    private const string VerificationPath = "/connect/verify";
    private const string TokenPath = "/connect/token";

    /// <summary>Only the exact native transaction belongs to its creating request, and only the admitted endpoint receives an issuer URI.</summary>
    [Theory]
    [InlineData(OpenIddictServerEndpointType.DeviceAuthorization, null, AuthorizationPath)]
    [InlineData(OpenIddictServerEndpointType.EndUserVerification, null, VerificationPath)]
    [InlineData(OpenIddictServerEndpointType.Token, GrantTypes.DeviceCode, TokenPath)]
    [InlineData(OpenIddictServerEndpointType.Token, GrantTypes.ClientCredentials, null)]
    [InlineData(OpenIddictServerEndpointType.Authorization, null, null)]
    public async Task Given_DeviceRequest_When_TransactionIsCreated_Then_EndpointAndLifetimeAreBound(OpenIddictServerEndpointType endpoint, string? grant, string? path)
    {
        await using var storage = Storage();
        var request = new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken);
        var result = await request.RunAsync<OpenIddictServerTransaction?>(storage.Factory, async (scope, _) =>
        {
            var input = new OpenIddictRequest { GrantType = grant };
            var http = new DefaultHttpContext();
            if (path is null)
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => DeviceNative.CreateAsync(scope, endpoint, input, http).AsTask());
                return null;
            }
            var native = await DeviceNative.CreateAsync(scope, endpoint, input, http);
            var transaction = native.Transaction;
            Assert.Same(input, transaction.Request);
            Assert.Equal(new Uri(new Uri(Issuer), path), transaction.RequestUri);
            Assert.True(DeviceNative.Owns(transaction));
            Assert.False(DeviceNative.Owns(new OpenIddictServerTransaction()));
            return transaction;
        });
        if (result is not null)
        {
            Assert.False(DeviceNative.Owns(result));
        }
    }

    /// <summary>Every parameter admitted on the backchannel remains bound until publication, independent of object identity.</summary>
    [Theory]
    [InlineData(InputChange.None, true)]
    [InlineData(InputChange.Equivalent, true)]
    [InlineData(InputChange.MissingRequest, false)]
    [InlineData(InputChange.AddedField, false)]
    [InlineData(InputChange.ChangedClient, false)]
    public async Task Given_BoundDeviceInput_When_NativeProcessingFinishes_Then_OriginalParameterValuesAreRequired(InputChange change, bool accepted)
    {
        await using var storage = Storage();
        await new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken).RunAsync(storage.Factory, async (scope, _) =>
        {
            var native = await DeviceNative.CreateAsync(scope, OpenIddictServerEndpointType.DeviceAuthorization, new()
            {
                ClientId = Client
            });
            native.RequireInput();
            native.BindBackchannel();
            native.Transaction.Request = change switch
            {
                InputChange.Equivalent => new() { ClientId = Client },
                InputChange.MissingRequest => null,
                InputChange.AddedField => new() { ClientId = Client, Scope = Scopes.OpenId },
                InputChange.ChangedClient => new() { ClientId = Other },
                _ => native.Transaction.Request
            };
            if (accepted)
            {
                native.RequireInput();
            }
            else
            {
                Assert.Throws<InvalidOperationException>(native.RequireInput);
            }
            return true;
        });
    }

    /// <summary>A native authentication result is retained on the exact transaction. Only a normally completed request returns its human-code principal.</summary>
    [Theory]
    [InlineData(DispatchResult.Completed)]
    [InlineData(DispatchResult.Rejected)]
    [InlineData(DispatchResult.Handled)]
    [InlineData(DispatchResult.Skipped)]
    public async Task Given_DeviceAuthentication_When_Dispatched_Then_OnlyCompletedUserCodeIsReturned(DispatchResult outcome)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());
        await using var storage = Storage(options => options.Handlers.Add(OpenIddictServerHandlerDescriptor
            .CreateBuilder<OpenIddictServerEvents.ProcessAuthenticationContext>().UseInlineHandler(auth =>
            {
                auth.UserCodePrincipal = principal;
                switch (outcome)
                {
                    case DispatchResult.Rejected:
                        auth.Reject();
                        break;
                    case DispatchResult.Handled:
                        auth.HandleRequest();
                        break;
                    case DispatchResult.Skipped:
                        auth.SkipRequest();
                        break;
                }
                return ValueTask.CompletedTask;
            }).Build()));
        await new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken).RunAsync(storage.Factory, async (scope, token) =>
        {
            var native = await DeviceNative.CreateAsync(scope, OpenIddictServerEndpointType.EndUserVerification, new());
            var actual = await native.UserAsync(token);
            Assert.Same(outcome == DispatchResult.Completed ? principal : null, actual);
            var auth = native.Transaction.GetProperty<OpenIddictServerEvents.ProcessAuthenticationContext>(typeof(OpenIddictServerEvents.ProcessAuthenticationContext).FullName!);
            Assert.Same(native.Transaction, auth!.Transaction);
            return true;
        });
    }

    /// <summary>Supplies the installed OpenIddict factory and dispatcher in the same real DI scope as storage ownership.</summary>
    private static StorageRequestProbe Storage(Action<OpenIddictServerOptions>? configure = null) => new(services =>
    {
        services.AddOptions<OpenIddictServerOptions>().Configure(options =>
        {
            options.Issuer = new Uri(Issuer);
            options.Handlers.Clear();
            configure?.Invoke(options);
        });
        services.AddScoped<IOpenIddictServerFactory, OpenIddictServerFactory>();
        services.AddScoped<IOpenIddictServerDispatcher, OpenIddictServerDispatcher>();
    });

    /// <summary>Names independent transitions of the admitted scalar request.</summary>
    public enum InputChange
    {
        None, Equivalent, MissingRequest, AddedField, ChangedClient
    }

    /// <summary>Names each possible native user authentication outcome.</summary>
    public enum DispatchResult
    {
        Completed, Rejected, Handled, Skipped
    }
}
