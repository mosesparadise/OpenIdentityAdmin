using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the issuer account page in a browser journey independent of the administrator's MFA session.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class OrdinarySessionBrowserTests(BootstrapFixture fixture)
{
    /// <summary>Visits the real issuer in two independent contexts, confirms this-browser sign-out and keeps the second context usable.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_TwoOrdinaryBrowserSessions_When_OneSignsOut_Then_TheOtherKeepsItsIssuerAccountAccess(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true);
            var owner = await RecoverySettingsBrowserJourney.SeedAsync(issuer, TestContext.Current.CancellationToken);
            await OrdinarySessionJourney.RequireAsync(issuer, owner.Username, owner.Password);
        });
}
