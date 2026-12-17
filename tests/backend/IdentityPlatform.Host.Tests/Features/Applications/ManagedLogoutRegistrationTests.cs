using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Host.Tests.Features.Applications;

/// <summary>Keep native logout permission and its exact web-only destination inseparable.</summary>
public sealed class ManagedLogoutRegistrationTests
{
    private const string Client = "rp-web", Display = "Example", Credential = "synthetic-secret";
    private const string Callback = "https://rp.example/in", Destination = "https://rp.example/out";
    private const string Expiry = "2030-01-01T00:00:00Z", Field = "postLogoutRedirectUri";
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    /// <summary>Accept only a separate, canonical, bounded HTTPS destination suitable for a single state parameter.</summary>
    [Theory]
    [InlineData(Callback)]
    [InlineData("")]
    [InlineData("http://rp.example/out")]
    [InlineData("https://rp.example/out?state=other")]
    [InlineData("https://rp.example/out#")]
    [InlineData("https://user@rp.example/out")]
    [InlineData("https://rp.example/in/../out")]
    public void Given_UnsafeOrReusedReturn_When_Registered_Then_CommandIsRejected(string target)
    {
        var input = new ApplicationCreate(Client, Display, [Callback], Expiry, PostLogoutRedirectUri: target);
        Assert.Contains(Field, ApplicationEditorRules.Validate(input, Now).Keys);
        Assert.Null(ApplicationMutationCommand.Create(input, Now));
    }

    /// <summary>Registration, omission and native metadata drift must preserve the exact endpoint policy with or without PAR.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Given_OptionalWebLogout_When_NativeDescriptorIsRead_Then_BothPermissionAndReturnAreRequired(bool pushed)
    {
        var input = new ApplicationCreate(Client, Display, [Callback], Expiry, pushed);
        var original = ManagedApplicationProfile.Create(ApplicationMutationCommand.Create(input, Now)!, Credential);
        Assert.True(ManagedApplicationProfile.Matches(original));
        Assert.Empty(original.PostLogoutRedirectUris);
        Assert.DoesNotContain(OpenIddictConstants.Permissions.Endpoints.EndSession, original.Permissions);
        var registered = new ApplicationCreate(Client, Display, [Callback], Expiry, pushed, Destination);
        var descriptor = ManagedApplicationProfile.Create(ApplicationMutationCommand.Create(registered, Now)!, Credential);
        Assert.True(ManagedApplicationProfile.Matches(descriptor));
        Assert.Equal(Destination, Assert.Single(descriptor.PostLogoutRedirectUris).OriginalString);
        Assert.Contains(OpenIddictConstants.Permissions.Endpoints.EndSession, descriptor.Permissions);
        original.PostLogoutRedirectUris.Add(new Uri(Destination));
        Assert.False(ManagedApplicationProfile.MatchesManagement(original));
        descriptor.PostLogoutRedirectUris.Clear();
        Assert.False(ManagedApplicationProfile.MatchesManagement(descriptor));
    }
}
