using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.ManagedApplications;

/// <summary>Checks the identity, claim boundaries and lifetime of a prepared machine access token before signing.</summary>
public sealed class MachinePrincipalTests
{
    private const string Client = "orders-indexer";
    private const string Audience = "orders-api";
    private const string Scope = "orders.read";
    private const string Issuer = "https://issuer.example.test/";
    private const string Machine = "machine";
    private const string IdentityType = "identity_type";
    private const string Foreign = "unassigned";
    private const string Human = "human";
    private const string ApplicationId = "app-id";
    private const string Profile = "managed-machine-v1";
    private const int CredentialLifetime = 300;
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_900_000_000);

    /// <summary>Each change to a valid clone must preserve its machine identity and the exact registration and catalogue authority.</summary>
    [Theory]
    [InlineData(Claims.Subject, Foreign)]
    [InlineData(IdentityType, Human)]
    [InlineData(Claims.Private.Issuer, "https://other.example.test/")]
    [InlineData(Claims.ClientId, Foreign)]
    [InlineData(Claims.Private.Presenter, Foreign)]
    [InlineData(Claims.Private.Presenter, null)]
    [InlineData(Claims.Private.Audience, Foreign)]
    [InlineData(Claims.Private.Scope, Foreign)]
    [InlineData(Claims.Private.Resource, Foreign)]
    [InlineData(Claims.Role, "administrator")]
    public void Given_PreparedMachineToken_When_ClaimChanges_Then_OriginalAuthorityIsRequired(string type, string? value)
    {
        var (grant, context) = Create();
        Assert.True(MachinePrincipal.Prepared(context, grant));
        context.AccessTokenPrincipal!.SetClaim(type, value);
        Assert.False(MachinePrincipal.Prepared(context, grant));
    }

    /// <summary>Native clones must contain one authenticated machine identity, unique claims, and no actor or publication destinations.</summary>
    [Theory]
    [InlineData(IdentityChange.NoPrincipal)]
    [InlineData(IdentityChange.SecondIdentity)]
    [InlineData(IdentityChange.HumanAuthentication)]
    [InlineData(IdentityChange.DelegatedActor)]
    [InlineData(IdentityChange.DuplicateSubject)]
    [InlineData(IdentityChange.ClaimDestination)]
    public void Given_PreparedMachineToken_When_IdentityChanges_Then_NativeCloneIsRefused(IdentityChange change)
    {
        var (grant, context) = Create();
        var principal = context.AccessTokenPrincipal!;
        var identity = Assert.IsType<ClaimsIdentity>(principal.Identity);
        switch (change)
        {
            case IdentityChange.NoPrincipal:
                context.AccessTokenPrincipal = null;
                break;
            case IdentityChange.SecondIdentity:
                principal.AddIdentity(new ClaimsIdentity(Machine));
                break;
            case IdentityChange.HumanAuthentication:
                context.AccessTokenPrincipal = new(new ClaimsIdentity(identity.Claims, Human));
                break;
            case IdentityChange.DelegatedActor:
                identity.Actor = new ClaimsIdentity(Machine);
                break;
            case IdentityChange.DuplicateSubject:
                identity.AddClaim(new Claim(Claims.Subject, grant.Subject));
                break;
            case IdentityChange.ClaimDestination:
                principal.FindFirst(Claims.Subject)!.SetDestinations(Destinations.IdentityToken);
                break;
        }
        Assert.False(MachinePrincipal.Prepared(context, grant));
    }

    /// <summary>Creation and expiry are mandatory. Expiry must follow creation and current time, and may equal the credential deadline.</summary>
    [Theory]
    [InlineData(null, CredentialLifetime, false)]
    [InlineData(0, null, false)]
    [InlineData(-2, -1, false)]
    [InlineData(-1, 0, false)]
    [InlineData(1, 1, false)]
    [InlineData(0, CredentialLifetime + 1, false)]
    [InlineData(0, CredentialLifetime, true)]
    public void Given_PreparedMachineToken_When_LifetimeIsChecked_Then_CredentialAndClockBoundPublication(int? created, int? expires, bool expected)
    {
        var (grant, context) = Create();
        context.AccessTokenPrincipal!.SetCreationDate(created.HasValue ? Now.AddSeconds(created.Value) : null)
            .SetExpirationDate(expires.HasValue ? Now.AddSeconds(expires.Value) : null);
        Assert.Equal(expected, MachinePrincipal.Prepared(context, grant));
    }

    /// <summary>Machine issuance must generate and include a single access token, and cannot request another native token kind.</summary>
    [Theory]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateAccessToken), false)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.IncludeAccessToken), false)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateIdentityToken), true)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateAuthorizationCode), true)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateRefreshToken), true)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateDeviceCode), true)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateUserCode), true)]
    [InlineData(nameof(OpenIddictServerEvents.ProcessSignInContext.GenerateRequestToken), true)]
    public void Given_MachineGrant_When_NativeGenerationPlanChanges_Then_BindingIsRefused(string property, bool value)
    {
        var (grant, context) = Create();
        typeof(OpenIddictServerEvents.ProcessSignInContext).GetProperty(property)!.SetValue(context, value);
        Assert.Throws<InvalidOperationException>(() => new MachineIssuance(context, grant).Bound());
    }

    /// <summary>Binding before signing must reject a human authorization or a substitution of the registered machine, API or scopes.</summary>
    [Theory]
    [InlineData(Claims.Private.AuthorizationId, Foreign)]
    [InlineData(Claims.Subject, Foreign)]
    [InlineData(IdentityType, Human)]
    [InlineData(Claims.Private.Audience, Foreign)]
    [InlineData(Claims.Private.Scope, Foreign)]
    [InlineData(Claims.Private.Presenter, null)]
    [InlineData(Claims.Private.Presenter, Foreign)]
    public void Given_MachineGrant_When_PreparedAuthorityChanges_Then_BindingIsRefused(string type, string? value)
    {
        var (grant, context) = Create();
        context.AccessTokenPrincipal!.SetClaim(type, value);
        Assert.Throws<InvalidOperationException>(() => new MachineIssuance(context, grant).Bound());
    }

    /// <summary>The native lifetime is capped at the credential deadline. A token with no usable lifetime cannot be bound.</summary>
    [Theory]
    [InlineData(null, CredentialLifetime, null)]
    [InlineData(0, null, null)]
    [InlineData(CredentialLifetime, CredentialLifetime + 1, null)]
    [InlineData(0, CredentialLifetime - 1, CredentialLifetime - 1)]
    [InlineData(0, CredentialLifetime + 1, CredentialLifetime)]
    public async Task Given_MachineGrant_When_NativeDatesAreBound_Then_EarlierDeadlineApplies(int? created, int? expires, int? expected)
    {
        var (grant, context) = Create();
        var native = context.AccessTokenPrincipal!;
        native.SetCreationDate(created.HasValue ? Now.AddSeconds(created.Value) : null)
            .SetExpirationDate(expires.HasValue ? Now.AddSeconds(expires.Value) : null);
        var issuance = new MachineIssuance(context, grant);
        await using var probe = new StorageProbe();
        var request = new ProtocolStorageRequest(probe.Clock, TestContext.Current.CancellationToken);
        await request.RunAsync(probe.Root.GetRequiredService<IServiceScopeFactory>(), (_, _) =>
        {
            if (expected.HasValue)
            {
                issuance.Bound();
                Assert.Equal(Now.AddSeconds(expected.Value), native.GetExpirationDate());
            }
            else
            {
                Assert.Throws<InvalidOperationException>(issuance.Bound);
            }
            return ValueTask.FromResult(true);
        });
    }

    /// <summary>Constructs the expected native token shape independently of the issuer's principal factory.</summary>
    private static (MachineGrant Grant, OpenIddictServerEvents.ProcessSignInContext Context) Create()
    {
        var registration = new ManagedRegistration(ApplicationId, Client, 1, 1, Now.AddSeconds(CredentialLifetime).ToUnixTimeSeconds(),
            Now.ToUnixTimeSeconds(), [], Profile);
        var grant = new MachineGrant(registration, [Scope], [Audience], new ApplicationScopeSelection([]));
        var native = new ClaimsPrincipal(new ClaimsIdentity(Machine)).SetClaim(Claims.Subject, grant.Subject).SetClaim(IdentityType, Machine)
            .SetClaim(Claims.Private.Issuer, Issuer).SetClaim(Claims.ClientId, Client).SetPresenters(Client).SetAudiences(Audience)
            .SetScopes(Scope).SetCreationDate(Now).SetExpirationDate(Now.AddSeconds(CredentialLifetime));
        var transaction = new OpenIddictServerTransaction { Options = new() { Issuer = new(Issuer), TimeProvider = new TokenClock() } };
        return (grant, new OpenIddictServerEvents.ProcessSignInContext(transaction)
        {
            Principal = MachinePrincipal.Create(grant),
            AccessTokenPrincipal = native,
            GenerateAccessToken = true,
            IncludeAccessToken = true
        });
    }

    /// <summary>Freezes the native expiry check at the same second for every boundary case.</summary>
    private sealed class TokenClock : TimeProvider
    {
        /// <summary>Returns the instant against which issuance checks the prepared expiry.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Identifies independent changes to the shape of a native access-token principal.</summary>
    public enum IdentityChange
    {
        NoPrincipal, SecondIdentity, HumanAuthentication, DelegatedActor, DuplicateSubject, ClaimDestination
    }
}
