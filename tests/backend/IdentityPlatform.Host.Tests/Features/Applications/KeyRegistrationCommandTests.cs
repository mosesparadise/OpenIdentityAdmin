using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Applications;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Host.Tests.Features.Applications;

/// <summary>Exercises local public-key registration and replacement commands and their native descriptor contracts.</summary>
public sealed class KeyRegistrationCommandTests(AdministratorRegistrationFixture fixture) : IClassFixture<AdministratorRegistrationFixture>
{
    private const string Client = "key-registration-sample";
    private const string DisplayName = "Key registration sample";
    private const string PermanentId = "application-identifier";
    private const string Callback = "https://application.example.test/callback";
    private const string Expiry = "2030-01-01T00:00:00Z";
    private const string Expired = "1970-01-01T00:00:00Z";
    private const string EmptyKey = "{}";
    private const string SharedSecret = "synthetic-test-secret";
    private static readonly DateTimeOffset FutureExpiry = DateTimeOffset.Parse(Expiry, System.Globalization.CultureInfo.InvariantCulture);
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    /// <summary>The descriptor preserves its exact original public key, profile, callback set and absence of a shared credential.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Given_PublicKeyRegistration_When_DescriptorCreated_Then_MachineAndWebCapabilitiesAreBoundToTheirProfile(bool machine)
    {
        var callbacks = new[] { Callback };
        var command = machine ? ApplicationMutationCommand.CreateWithKey(new ApplicationMachineCreate(Client, DisplayName, Expiry), fixture.Json, Now) :
            ApplicationMutationCommand.CreateWithKey(new ApplicationCreate(Client, DisplayName, callbacks, Expiry), fixture.Json, Now);
        Assert.NotNull(command);
        callbacks[0] = string.Empty;
        var descriptor = ManagedApplicationProfile.Create(command, null);
        var profile = machine ? ApplicationKeyApproval.MachineProfile : ApplicationKeyApproval.WebProfile;
        var other = machine ? ApplicationKeyApproval.WebProfile : ApplicationKeyApproval.MachineProfile;
        Assert.Equal(OpenIddictConstants.ConsentTypes.Explicit, descriptor.ConsentType);
        Assert.True(ManagedApplicationProfile.MatchesKeyProfile(profile, descriptor));
        foreach (var unsupported in new[] { OpenIddictConstants.ConsentTypes.Implicit, OpenIddictConstants.ConsentTypes.External })
        {
            descriptor.ConsentType = unsupported;
            Assert.False(ManagedApplicationProfile.MatchesKeyProfile(profile, descriptor));
        }
        descriptor.ConsentType = OpenIddictConstants.ConsentTypes.Explicit;
        Assert.False(ManagedApplicationProfile.MatchesKeyProfile(other, descriptor));
        Assert.False(ManagedApplicationProfile.MatchesKeyProfile(MachineClientRules.Profile, descriptor));
        Assert.Equal(fixture.Key.KeyId, Assert.Single(descriptor.JsonWebKeySet!.Keys).Kid);
        Assert.Equal(Client, descriptor.ClientId);
        Assert.Equal(DisplayName, descriptor.DisplayName);
        Assert.Null(descriptor.ClientSecret);
        Assert.Equal(machine ? Array.Empty<string>() : [Callback], descriptor.RedirectUris.Select(uri => uri.OriginalString).ToArray());
        Assert.Contains(machine ? OpenIddictConstants.Permissions.GrantTypes.ClientCredentials : OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
            descriptor.Permissions);
        descriptor.ClientSecret = SharedSecret;
        Assert.False(ManagedApplicationProfile.MatchesKeyProfile(profile, descriptor));
        descriptor.ClientSecret = null;
        descriptor.JsonWebKeySet = null;
        Assert.False(ManagedApplicationProfile.MatchesKeyProfile(profile, descriptor));
    }

    /// <summary>Registration validation requires both a valid source application and a parseable public key before retaining any credential.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Given_InvalidApplicationOrKey_When_RegistrationPrepared_Then_NoKeyedCommandIsCreated(bool machine)
    {
        if (machine)
        {
            var input = new ApplicationMachineCreate(Client, DisplayName, Expiry);
            Assert.Null(ApplicationMutationCommand.CreateWithKey(input with
            {
                ClientId = string.Empty
            }, fixture.Json, Now));
            Assert.Null(ApplicationMutationCommand.CreateWithKey(input, EmptyKey, Now));
        }
        else
        {
            var input = new ApplicationCreate(Client, DisplayName, [Callback], Expiry);
            Assert.Null(ApplicationMutationCommand.CreateWithKey(input with
            {
                RedirectUris = []
            }, fixture.Json, Now));
            Assert.Null(ApplicationMutationCommand.CreateWithKey(input, EmptyKey, Now));
        }
    }

    /// <summary>Tests each independent replacement precondition and the public-only command retained on success.</summary>
    [Theory]
    [InlineData(KeyCommandState.Valid)]
    [InlineData(KeyCommandState.Unconfirmed)]
    [InlineData(KeyCommandState.MissingTarget)]
    [InlineData(KeyCommandState.InvalidVersion)]
    [InlineData(KeyCommandState.Expired)]
    [InlineData(KeyCommandState.InvalidKey)]
    public void Given_ReplacementIntent_When_Checked_Then_ItBindsAConfirmedTargetVersionPublicKeyAndFutureExpiry(KeyCommandState state)
    {
        var version = ApplicationVersion.Create(PermanentId, 1);
        var command = ApplicationMutationCommand.ReplaceKey(state == KeyCommandState.MissingTarget ? string.Empty : PermanentId,
            state == KeyCommandState.InvalidVersion ? string.Empty : version, state == KeyCommandState.InvalidKey ? EmptyKey : fixture.Json,
            state == KeyCommandState.Expired ? Expired : Expiry, state != KeyCommandState.Unconfirmed, Now);
        if (state != KeyCommandState.Valid)
        {
            Assert.Null(command);
            return;
        }
        Assert.NotNull(command);
        Assert.Equal(ApplicationMutationKind.ReplaceKey, command.Kind);
        Assert.Equal(PermanentId, command.ApplicationId);
        Assert.Equal(version, command.Version);
        Assert.Equal(fixture.Key.Fingerprint, command.PublicKey?.Fingerprint);
        Assert.Equal(FutureExpiry, command.CredentialExpiry);
    }
}

/// <summary>Identifies the mutation precondition varied against an otherwise valid key replacement.</summary>
public enum KeyCommandState
{
    Valid, Unconfirmed, MissingTarget, InvalidVersion, Expired, InvalidKey
}
