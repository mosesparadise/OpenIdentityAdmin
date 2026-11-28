using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Checks the native device registration receipt and the signed tokens before either can be published.</summary>
public sealed class DeviceIssuedTokenTests
{
    private const string Issuer = "https://issuer.example.test/";
    private const string Verification = "https://issuer.example.test/connect/verify";
    private const string OtherUri = "https://issuer.example.test/account/login";
    private const string Human = "human-code";
    private const string Device = "device-code";
    private const string Access = "signed-access";
    private const string IdToken = "signed-identity";
    private const string Subject = "account-id";
    private const string Audience = "orders-api";
    private const string Other = "different";
    private const string Address = "user@example.test";
    private const int Lifetime = 600;

    /// <summary>The issuer must supply both original codes, a user-code principal, the expected verification address and a bounded lifetime.</summary>
    [Theory]
    [InlineData(Device, Human, Lifetime, Verification, true, true)]
    [InlineData(Device, Human, 1, Verification, true, true)]
    [InlineData(null, Human, Lifetime, Verification, true, false)]
    [InlineData(Device, null, Lifetime, Verification, true, false)]
    [InlineData(Device, Human, null, Verification, true, false)]
    [InlineData(Device, Human, 0, Verification, true, false)]
    [InlineData(Device, Human, Lifetime + 1, Verification, true, false)]
    [InlineData(Device, Human, Lifetime, OtherUri, true, false)]
    [InlineData(Device, Human, Lifetime, Verification, false, false)]
    public void Given_DeviceAuthorization_When_NativeCodeReceiptIsChecked_Then_OriginalPairAndWindowAreRequired(
        string? device, string? human, int? seconds, string verification, bool hasUser, bool accepted)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());
        var transaction = new OpenIddictServerTransaction { Response = new() { DeviceCode = device, UserCode = human, ExpiresIn = seconds, VerificationUri = verification } };
        var issued = new OpenIddictServerEvents.ProcessSignInContext(transaction) { Principal = principal, UserCodePrincipal = hasUser ? principal : null };
        var issuer = new Uri(Issuer);
        if (accepted)
        {
            Assert.Same(principal, DeviceTokenBinding.RequireIssuedUserCode(issued, issuer));
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => DeviceTokenBinding.RequireIssuedUserCode(issued, issuer));
        }
    }

    /// <summary>Only the signed values attached to this native transaction may be returned after approval.</summary>
    [Theory]
    [InlineData(Parameters.AccessToken, null)]
    [InlineData(Parameters.AccessToken, Other)]
    [InlineData(Parameters.IdToken, Other)]
    [InlineData(Parameters.RefreshToken, Other)]
    public void Given_ApprovedExchange_When_FormattedTokenChanges_Then_IssuanceIsRefused(string field, string? value)
    {
        var (issued, source) = Tokens();
        DeviceTokenBinding.RequireIssuedTokens(issued, source, Subject, null);
        issued.Response.SetParameter(field, value);
        Assert.Throws<InvalidOperationException>(() => DeviceTokenBinding.RequireIssuedTokens(issued, source, Subject, null));
    }

    /// <summary>Subject, audience, account disclosure and the prepared identity token are independently bound to the approved source.</summary>
    [Theory]
    [InlineData(TokenChange.AccessPrincipal)]
    [InlineData(TokenChange.IdentityPrincipal)]
    [InlineData(TokenChange.IdentityOutput)]
    [InlineData(TokenChange.AccessSubject)]
    [InlineData(TokenChange.IdentitySubject)]
    [InlineData(TokenChange.OtherAudience)]
    [InlineData(TokenChange.AccessEmail)]
    [InlineData(TokenChange.UnapprovedEmail)]
    [InlineData(TokenChange.MissingApprovedEmail)]
    public void Given_PreparedTokens_When_TheAccountOrResourceProjectionChanges_Then_PublicationStops(TokenChange change)
    {
        var (issued, source) = Tokens();
        var projection = ChangePreparedToken(issued, change);
        Assert.Throws<InvalidOperationException>(() => DeviceTokenBinding.RequireIssuedTokens(issued, source, Subject, projection));
    }

    /// <summary>Changes the specified part of the prepared token and returns the approved email disclosure.</summary>
    private static ManagedEmailProjection? ChangePreparedToken(OpenIddictServerEvents.ProcessSignInContext issued, TokenChange change)
    {
        switch (change)
        {
            case TokenChange.AccessPrincipal:
                issued.AccessTokenPrincipal = null;
                break;
            case TokenChange.IdentityPrincipal:
                issued.IdentityTokenPrincipal = null;
                break;
            case TokenChange.IdentityOutput:
                issued.IdentityToken = null;
                break;
            case TokenChange.AccessSubject:
                issued.AccessTokenPrincipal!.SetClaim(Claims.Subject, Other);
                break;
            case TokenChange.IdentitySubject:
                issued.IdentityTokenPrincipal!.SetClaim(Claims.Subject, Other);
                break;
            case TokenChange.OtherAudience:
                issued.AccessTokenPrincipal!.SetAudiences(Other);
                break;
            case TokenChange.AccessEmail:
                issued.AccessTokenPrincipal!.SetClaim(Claims.Email, Address);
                break;
            case TokenChange.UnapprovedEmail:
                issued.IdentityTokenPrincipal!.SetClaim(Claims.Email, Address);
                break;
            case TokenChange.MissingApprovedEmail:
                return new(Address, true);
        }
        return null;
    }

    /// <summary>Locates three separately allocated principals on a native sign-in transaction with one intended API audience.</summary>
    private static (OpenIddictServerEvents.ProcessSignInContext Issued, ClaimsPrincipal Source) Tokens()
    {
        var source = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject).SetResources(Audience);
        var access = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject).SetAudiences(Audience);
        var identity = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject);
        var transaction = new OpenIddictServerTransaction { Response = new() { AccessToken = Access, IdToken = IdToken } };
        return (new OpenIddictServerEvents.ProcessSignInContext(transaction)
        {
            Principal = source,
            AccessToken = Access,
            IdentityToken = IdToken,
            AccessTokenPrincipal = access,
            IdentityTokenPrincipal = identity
        }, source);
    }

    /// <summary>Names distinct differences from the granted native token projection.</summary>
    public enum TokenChange
    {
        AccessPrincipal, IdentityPrincipal, IdentityOutput, AccessSubject, IdentitySubject, OtherAudience, AccessEmail, UnapprovedEmail, MissingApprovedEmail
    }
}
