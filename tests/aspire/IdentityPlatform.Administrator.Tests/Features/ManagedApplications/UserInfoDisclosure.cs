using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Prove that the reviewed identity disclosure controls current UserInfo independently of scope spelling and presentation.</summary>
internal static class UserInfoDisclosure
{
    internal const string OpenId = "openid";
    private const int AssignedRevision = 2;
    private const string Access = "access_token", Scopes = "/api/v1/scopes";
    private const string Contact = "contact.read openid", Label = "email.label openid";
    private const string Assignment = """{"scopes":["contact.read","email.label"]}""";
    private const string EmailScope = """{"name":"contact.read","displayName":"Contact","kind":"identity","enabled":true,"consentText":"Share your contact email","audienceId":null,"disclosure":"email"}""";
    private const string LabelScope = """{"name":"email.label","displayName":"Email","kind":"identity","enabled":true,"consentText":"Show the email label","audienceId":null,"disclosure":"none"}""";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>Replace assignments via the protected management API and deny the earlier token before seeking fresh approvals.</summary>
    internal static async Task VerifyAsync(ManagedCacheTestContext test, string oldAccess, string subject)
    {
        foreach (var input in new[] { LabelScope, EmailScope })
        {
            using var created = await test.Http.CatalogueAsync(HttpMethod.Post, Scopes, input);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }
        using var assigned = await test.Http.CatalogueAsync(HttpMethod.Put, ApplicationScopeHttpTests.Path(test.Id), Assignment,
            ApplicationVersion.Create(test.Id, AssignedRevision), direct: false, csrf: await test.Http.TokenAsync());
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        using var denied = await ManagedConsentTest.ReadAsync(test, oldAccess);
        await ManagedConsentTest.DeniedAsync(denied);
        await ManagedConsentTest.EmailAsync(test, ManagedConsentTest.Address, true);
        var label = await ApproveAsync(test, subject, Label, null);
        var contact = await ApproveAsync(test, subject, Contact, ManagedConsentTest.Address);
        await ManagedConsentTest.EmailAsync(test, ManagedConsentTest.ChangedAddress, false);
        using var withheld = await ManagedConsentTest.ReadAsync(test, label, post: true, form: true);
        await ManagedConsentTest.RequireAsync(withheld, subject, null, false);
        using var changed = await ManagedConsentTest.ReadAsync(test, contact, post: true);
        await ManagedConsentTest.RequireAsync(changed, subject, ManagedConsentTest.ChangedAddress, false);
    }

    /// <summary>Check each independently consented identity scope against both issued tokens and live UserInfo.</summary>
    private static async Task<string> ApproveAsync(ManagedCacheTestContext test, string subject, string requested, string? email)
    {
        // Select an unused proof valid through the next counter transition.
        var proof = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(test.Http.Environment.Issuer.Account.Journey);
        var flow = new ManagedTokenFlow(test, requested, preparedFactor: proof);
        await flow.ApproveAsync();
        using var response = await flow.ExchangeAsync(await flow.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
        await ManagedTokenOracle.ValidateAsync(test, flow, body.RootElement, subject, multipleFlows: true,
            projection: new(requested, Email: email, EmailVerified: email is null ? null : true));
        var access = body.RootElement.GetProperty(Access).GetString()!;
        using var profile = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.RequireAsync(profile, subject, email, true);
        return access;
    }
}
