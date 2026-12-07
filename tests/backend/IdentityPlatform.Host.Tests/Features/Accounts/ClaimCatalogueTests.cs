using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Exercises the deployment's effective catalogue, strong review invalidation and the finite wire projection.</summary>
public sealed class ClaimCatalogueTests
{
    private const string Catalogue = "UserClaims:Catalogue:", Department = "department", Team = "team", User = "ordinary-user";
    private const string Operations = "Operations", Support = "Support", First = ":0", Next = ":1";
    private static readonly string[] SortedValues = [Operations, Support];

    /// <summary>Uses an empty default and compares equivalent configurations by their exact effective choices.</summary>
    [Fact]
    public void Given_DeploymentChoices_When_TheCatalogueChanges_Then_OnlyTheCurrentEffectiveChoicesRemainValid()
    {
        var configuration = new ConfigurationManager();
        Assert.Empty(ClaimCatalogue.Read(configuration));
        configuration[Catalogue + Department + First] = Support;
        configuration[Catalogue + Department + Next] = Operations;
        var reviewed = ClaimCatalogue.Read(configuration);
        var option = Assert.Single(reviewed);
        Assert.Equal(Department, option.Type);
        Assert.Equal(SortedValues, option.Values);
        configuration[Catalogue + Department + First] = Operations;
        configuration[Catalogue + Department + Next] = Support;
        ClaimCatalogue.RequireCurrent(configuration, reviewed);
        configuration[Catalogue + Team + First] = Support;
        var failure = Assert.Throws<UserProfileRejected>(() => ClaimCatalogue.RequireCurrent(configuration, reviewed));
        Assert.Equal(UserProfileFailure.Stale, failure.Failure);
    }

    /// <summary>Malformed configuration is rejected as a whole without publishing the supplied value.</summary>
    [Theory]
    [InlineData("role:0", Support)]
    [InlineData("sub:0", Support)]
    [InlineData("Email:0", Support)]
    [InlineData("department", Support)]
    [InlineData("department:2", Support)]
    [InlineData("department:label", Support)]
    [InlineData("department:0:nested", Support)]
    [InlineData("department:0", " leading")]
    [InlineData("department:0", "trailing ")]
    [InlineData("department:0", "two\nlines")]
    [InlineData("department:0", "")]
    public void Given_InvalidConfiguration_When_ChoicesAreRead_Then_InvalidValuesAreNeverPublished(string path, string value)
    {
        var configuration = new ConfigurationManager();
        configuration[Catalogue + path] = value;
        var failure = Assert.Throws<InvalidDataException>(() => ClaimCatalogue.Read(configuration));
        if (value.Length > 0)
        {
            Assert.DoesNotContain(value, failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>Rejects duplicate choices and catalogues exceeding the advertised maximum for each type.</summary>
    [Fact]
    public void Given_AmbiguousOrOversizedConfiguration_When_ChoicesAreRead_Then_TheEditorFailsClosed()
    {
        const int Limit = 16;
        const string Separator = ":";
        var configuration = new ConfigurationManager();
        configuration[Catalogue + Department + First] = Support;
        configuration[Catalogue + Department + Next] = Support;
        Assert.Throws<InvalidDataException>(() => ClaimCatalogue.Read(configuration));
        for (var index = 0; index <= Limit; index++)
        {
            var key = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            configuration[Catalogue + Department + Separator + key] = key;
        }
        Assert.Throws<InvalidDataException>(() => ClaimCatalogue.Read(configuration));
    }

    /// <summary>Requires a reviewed subject, unique ordered assignments and membership of each pair in the current catalogue.</summary>
    [Fact]
    public void Given_AnUpstreamProjection_When_ItContainsUnreviewedData_Then_ItCannotReachTheBrowser()
    {
        var option = new ClaimOption(Department, SortedValues);
        var assigned = new AssignUserClaim(Department, Support);
        var view = new UserClaimAssignments(User, User, [option], [assigned], DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.True(view.IsValid(User));
        Assert.False(view.IsValid(Team));
        Assert.False((view with
        {
            Options = []
        }).IsValid(User));
        Assert.False((view with
        {
            Assignments = [assigned, assigned]
        }).IsValid(User));
        Assert.False((view with
        {
            Assignments = [new(Team, Support)]
        }).IsValid(User));
        Assert.False((view with
        {
            Options = [option, option]
        }).IsValid(User));
    }
}
