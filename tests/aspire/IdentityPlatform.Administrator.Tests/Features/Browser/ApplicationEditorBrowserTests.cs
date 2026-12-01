using IdentityPlatform.Administrator.Tests.Fixtures;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Retains actual editor journeys on both providers for each configured retained engine; no mocked mutation endpoint satisfies these tests.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "BrowserProtection")]
public sealed class ApplicationEditorBrowserTests(BootstrapFixture fixture)
{
    /// <summary>Genuine native administrator login precedes real create/edit/conflict/replacement, keyboard, secrecy and presentation checks.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AuthenticatedAdministrator_When_EditorCreationConflictAndReplacementRun_Then_RealMutationsAndBoundedAccessibleOutputAreObserved(string provider) =>
        ApplicationBrowserDiagnostics.RunAsync(() => ApplicationManagedBrowserEvidence.RunAsync(fixture, provider, approve: true));

    /// <summary>Registers a public device using the keyboard editor, then approves its real code through fresh browser MFA and validates native tokens.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AuthenticatedAdministrator_When_RegisteringPublicDevice_Then_EditorSendsOnlyIdentityAndDisplaysDeviceIntegration(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationDeviceEditorJourney.RunAsync(fixture, provider));

    /// <summary>Redeems the editor’s one-time machine credential and calls the assigned orders API after explicit scope assignment.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_EditorRegisteredMachine_When_OrdersScopeIsAssigned_Then_ItsServiceTokenReadsOrders(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationMachineEditorJourney.RunAsync(fixture, provider));

    /// <summary>Registers only the service's public key in React and verifies its own signed request reaches the assigned orders API.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_EditorRegisteredKeyedMachine_When_OrdersScopeIsAssigned_Then_ItsSignedRequestObtainsOrdersAccess(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationMachineEditorJourney.RunAsync(fixture, provider, useSigningKey: true));

    /// <summary>Exchanges the browser-approved code using the registered web client's private key and original S256 verifier.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_EditorRegisteredKeyedWebClient_When_UserApprovesSignIn_Then_ItsSignedExchangeObtainsUserTokens(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationManagedBrowserEvidence.RunKeyedAsync(fixture, provider));

    /// <summary>Follows a saved public native registration through fresh browser consent and a secretless S256 exchange at the issuer.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_EditorRegisteredPublicNativeClient_When_UserApprovesSignIn_Then_SecretlessExchangeObtainsUserTokens(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationManagedBrowserEvidence.RunNativeAsync(fixture, provider));

    /// <summary>Registers a public browser origin through React, then uses browser-enforced CORS to redeem and read the approved user.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_EditorRegisteredPublicBrowserClient_When_UserApprovesSignIn_Then_ItsOriginRedeemsTheCodeAndReadsUserInfo(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => ApplicationManagedBrowserEvidence.RunPublicBrowserAsync(fixture, provider));
}
