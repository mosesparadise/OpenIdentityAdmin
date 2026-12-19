using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Composition;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;
using static IdentityPlatform.Core.Features.Applications.ApplicationEditorRules;
using HealthCommand = IdentityPlatform.Migrator.Features.ConfigurationHealth.Setup;
using Lifetimes = OpenIddict.Abstractions.OpenIddictConstants.Settings.TokenLifetimes;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Independent registration controls for the five read-only rules and the fail-closed operation boundary.</summary>
public sealed class ConfigurationHealthTests
{
    private const string Command = "check-configuration", Operation = "Operation", Page = "ConfigurationHealth:Page";
    private const string Provider = "Database:Provider", Postgres = "PostgreSql", Provision = "LocalDevelopment:ProvisionRuntimeRoles";
    private const string Connection = "ConnectionStrings:platform", Unused = "Host=localhost;Database=unused";
    private const string Id = "synthetic", Valid = "https://client.example/callback", Return = "https://client.example/logout";
    private const string End = OpenIddictConstants.Permissions.Endpoints.EndSession;
    private const string Pkce = OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange;
    private const string Code = OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode;
    private const string Prefix = OpenIddictConstants.Permissions.Prefixes.Scope;
    private const string Api = "orders.read", Identity = "email", Bad = "private-canary";
    private const long Now = 1700000000;
    private static readonly Dictionary<string, string> Eligible = new(StringComparer.Ordinal)
    {
        [Api] = CatalogueRules.Api,
        [Identity] = CatalogueRules.Identity
    };

    /// <summary>Only an explicit diagnostic may bind these options. Freeze both operation and page across configuration reload.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData("0", 0)]
    [InlineData("65535", 65535)]
    public void Given_HealthOperation_When_Bound_Then_OnlyPlatformAndTheOriginalPageAreSelected(string? raw, int expected)
    {
        var builder = Builder();
        builder.Configuration[Operation] = Command;
        if (raw is not null)
        {
            builder.Configuration[Page] = raw;
        }
        builder.AddConfigurations();
        builder.Configuration[Page] = Bad;
        builder.Configuration[Operation] = null;
        builder.ConfigureServices();
        using var host = builder.Build();
        Assert.Equal(MigratorOperation.ConfigurationHealth, host.Services.GetRequiredService<SelectedCommand>().Operation);
        Assert.Equal(expected, host.Services.GetRequiredService<HealthCommand.HealthPage>().Index);
        Assert.DoesNotContain(builder.Services, service => service.ServiceType == typeof(AdminSessionDbContext));
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(PlatformDbContext));
    }

    /// <summary>Orphaned settings, near misses and privilege requests cannot start an upgrade or leak malformed values.</summary>
    [Theory]
    [InlineData(null, Page, "1")]
    [InlineData(Command, Page, "01")]
    [InlineData(Command, Page, "65536")]
    [InlineData(Command, Page, "-1")]
    [InlineData(Command, Page, "")]
    [InlineData(Command, Page, Bad)]
    [InlineData(Command, "ConfigurationHealth:Unknown", Bad)]
    [InlineData(Command, "ConfigurationHealth:Page:Extra", Bad)]
    [InlineData(Command, Provision, "true")]
    public void Given_UnsafeOptions_When_SelectingHealth_Then_ConfigurationIsRejected(string? operation, string key, string value)
    {
        var builder = Builder();
        builder.Configuration[Operation] = operation;
        builder.Configuration[key] = value;
        var error = Assert.Throws<ArgumentException>(() => builder.AddConfigurations());
        Assert.DoesNotContain(Bad, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Machine and device profiles do not need a callback or PKCE until authorization code permission drifts in.</summary>
    [Theory]
    [InlineData(MachineClientRules.Profile)]
    [InlineData(MachineClientRules.KeyProfile)]
    [InlineData(DeviceProfile)]
    public void Given_NonInteractiveProfile_When_CheckingCodeFlow_Then_OnlyUnexpectedGrantsAndCallbacksAreFlagged(string profile)
    {
        Assert.Empty(Check(profile, new(Id, Id, null, null, null, null, null)));
        Assert.Equal(["UnsafeRedirect", "MissingPkce"], Check(profile, new(Id, Id, Json(Valid), null, null, Json(Code), null)));
    }

    /// <summary>Detect the code token in hybrid responses without flagging unrelated response types.</summary>
    [Theory]
    [InlineData("rst:code")]
    [InlineData("rst:code id_token")]
    [InlineData("rst:code token")]
    [InlineData("rst:code id_token token")]
    [InlineData("rst:token code")]
    public void Given_HybridPermission_When_InspectingDevice_Then_CodeRequiresPkce(string permission)
    {
        const string unrelated = "rst:id_token token";
        var row = new RegistrationMetadata(Id, Id, null, null, null, Json(permission), null);
        Assert.Equal(["MissingPkce"], Check(DeviceProfile, row));
        Assert.Empty(Check(DeviceProfile, row with
        {
            Permissions = Json(unrelated)
        }));
    }

    /// <summary>Exercise the callback policy directly, including native DNS restrictions, canonical text and duplicate redirects.</summary>
    [Theory]
    [InlineData(Profile, Valid, true)]
    [InlineData(BrowserProfile, Valid, true)]
    [InlineData(WebKeyProfile, Valid, true)]
    [InlineData(NativeProfile, Valid, true)]
    [InlineData(NativeProfile, "https://127.0.0.1/callback", false)]
    [InlineData(Profile, "http://client.example/callback", false)]
    [InlineData(Profile, "https://client.example/callback#fragment", false)]
    [InlineData(Profile, "https://client.example/a/../callback", false)]
    public void Given_CodeProfile_When_InspectingCallbacks_Then_ExactNativePkceAndSafeDestinationsAreRequired(string profile, string callback, bool valid)
    {
        var row = CodeRow() with
        {
            Redirects = Json(callback)
        };
        Assert.Equal(valid ? Array.Empty<string>() : ["UnsafeRedirect"], Check(profile, row));
        Assert.Equal(["MissingPkce"], Check(profile, CodeRow() with
        {
            Requirements = null
        }));
        Assert.Equal(["UnsafeRedirect"], Check(profile, CodeRow() with
        {
            Redirects = Json(Valid, Valid)
        }));
        Assert.Equal(["UnsafeRedirect"], Check(profile, CodeRow() with
        {
            Redirects = null
        }));
    }

    /// <summary>Logout returns require the endpoint, an independent target and the approved secret web profile.</summary>
    [Fact]
    public void Given_LogoutEndpoint_When_Configured_Then_OnlyTheDedicatedWebReturnIsSafe()
    {
        var row = CodeRow() with
        {
            Returns = Json(Return),
            Permissions = Json(End)
        };
        Assert.Empty(Check(Profile, row));
        Assert.Equal(["UnsafeRedirect"], Check(WebKeyProfile, row));
        Assert.Equal(["UnsafeRedirect"], Check(Profile, row with
        {
            Permissions = null
        }));
        Assert.Equal(["UnsafeRedirect"], Check(Profile, row with
        {
            Returns = Json(Valid)
        }));
        Assert.Equal(["UnsafeRedirect"], Check(Profile, row with
        {
            Returns = Json(Return, Valid)
        }));
    }

    /// <summary>Require exact eligibility, canonical prefix and one finding regardless of invalid assignment count.</summary>
    [Fact]
    public void Given_MixedScopeReferences_When_Validated_Then_IneligibleReferencesCollapseToOneFinding()
    {
        var row = CodeRow() with
        {
            Permissions = Json(Prefix + Api, Prefix + Identity)
        };
        Assert.Empty(Check(Profile, row));
        Assert.Equal(["InvalidScopeReference"], Check(MachineClientRules.Profile, row with
        {
            Redirects = null
        }));
        Assert.Equal(["InvalidScopeReference"], Check(Profile, row with
        {
            Permissions = Json(Prefix + Api, Prefix + Api)
        }));
        Assert.Equal(["InvalidScopeReference"], Check(Profile, row with
        {
            Permissions = Json(Prefix + Api.ToUpperInvariant(), Prefix + Bad)
        }));
        Assert.Equal(["InvalidScopeReference"], Check(Profile, row with
        {
            Permissions = Json(Prefix + OpenIddictConstants.Scopes.OpenId)
        }));
        Assert.Equal(["InvalidScopeReference"], Check(Profile, row with
        {
            Permissions = Json(Prefix.ToUpperInvariant() + Api)
        }));
    }

    /// <summary>Both kinds of credentials expire at equality. Moving the clock backwards cannot resurrect an expired policy.</summary>
    [Theory]
    [InlineData(Profile)]
    [InlineData(WebKeyProfile)]
    [InlineData(MachineClientRules.Profile)]
    [InlineData(MachineClientRules.KeyProfile)]
    public void Given_CredentialedProfile_When_ExpiryIsReached_Then_WatermarkAndCurrentTimeBothApply(string profile)
    {
        var row = profile is Profile or WebKeyProfile ? CodeRow() : new RegistrationMetadata(Id, Id, null, null, null, null, null);
        Assert.Empty(Check(profile, row));
        Assert.Equal(["ExpiredCredential"], Check(profile, row, Now));
        Assert.Equal(["ExpiredCredential"], Check(profile, row, Now, Now - 1));
        Assert.Equal(["ExpiredCredential"], Check(profile, row, Now - 1));
        Assert.Equal(["ExpiredCredential"], Check(profile, row, Now + 1, Now + 1));
        Assert.Throws<InvalidDataException>(() => Check(profile, row, null));
        Assert.Throws<InvalidDataException>(() => Check(profile, row, long.MaxValue));
    }

    /// <summary>Use independent policy examples and OpenIddict setting keys. Exact ceilings pass and one excess tick fails.</summary>
    [Theory]
    [InlineData(Lifetimes.AuthorizationCode, 60)]
    [InlineData(Lifetimes.AccessToken, 300)]
    [InlineData(Lifetimes.IdentityToken, 300)]
    [InlineData(Lifetimes.RequestToken, 300)]
    [InlineData(Lifetimes.DeviceCode, 600)]
    [InlineData(Lifetimes.UserCode, 600)]
    [InlineData(Lifetimes.RefreshToken, 28800)]
    public void Given_LifetimeOverride_When_Evaluated_Then_TheArtifactCeilingIsInclusive(string name, int seconds)
    {
        var duration = TimeSpan.FromSeconds(seconds);
        Assert.Null(LifetimeCheck.Finding(Setting(name, duration)));
        Assert.Equal("ExcessiveTokenLifetime", LifetimeCheck.Finding(Setting(name, duration.Add(TimeSpan.FromTicks(1)))));
        Assert.Equal("InvalidTokenLifetime", LifetimeCheck.Finding(Setting(name, TimeSpan.Zero)));
    }

    /// <summary>Neither hidden duplicate properties nor invalid native durations can make the lifetime rule pass.</summary>
    [Theory]
    [InlineData("""{"tkn_lft:act":"00:01:00","tkn_lft:act":"00:02:00"}""")]
    [InlineData("""{"tkn_lft:act":false}""")]
    [InlineData("""{"tkn_lft:act":"-00:01:00"}""")]
    [InlineData("""{"tkn_lft:act":"bad"}""")]
    [InlineData("""{"tkn_lft:other":"00:00:01"}""")]
    public void Given_UnusableLifetime_When_Checked_Then_TheReasonIsFixed(string settings)
        => Assert.Equal("InvalidTokenLifetime", LifetimeCheck.Finding(settings));

    /// <summary>Prevent a malformed projection from being reported as a complete healthy page.</summary>
    [Fact]
    public void Given_AmbiguousMetadata_When_Decoding_Then_NoPartialResultIsReturned()
    {
        Assert.Throws<InvalidDataException>(() => Check(Profile, CodeRow() with { Permissions = new string('x', RegistrationCheck.MetadataLimit + 1) }));
        Assert.Throws<InvalidDataException>(() => Check(Profile, CodeRow() with { Id = Bad }));
        Assert.Throws<InvalidDataException>(() => Check(Bad, CodeRow()));
        Assert.Throws<InvalidDataException>(() => Check(Profile, CodeRow() with { Permissions = Json(null!) }));
    }

    /// <summary>Bind without touching a real connection.</summary>
    private static HostApplicationBuilder Builder()
    {
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration[Provider] = Postgres;
        builder.Configuration[Connection] = Unused;
        return builder;
    }

    /// <summary>Use a separate oracle for the selected actor's scoped configuration.</summary>
    private static string[] Check(string profile, RegistrationMetadata row, long? expiry = Now + 1, long watermark = Now)
    {
        var policy = new ApplicationPolicy { ApplicationId = Id, Profile = profile, CredentialExpiresAt = expiry, ObservedAt = watermark };
        return new RegistrationCheck(policy, row, Now).Evaluate(Eligible);
    }

    /// <summary>One safe public destination with the exact proof requirement.</summary>
    private static RegistrationMetadata CodeRow() => new(Id, Id, Json(Valid), null, Json(Pkce), null, null);

    /// <summary>Preserve duplicate elements and exact ordinal array entries in native storage.</summary>
    private static string Json(params string[] values) => JsonSerializer.Serialize(values);

    /// <summary>Serialize durations in the invariant native setting format.</summary>
    private static string Setting(string name, TimeSpan duration) => JsonSerializer.Serialize(new Dictionary<string, TimeSpan> { [name] = duration });
}
