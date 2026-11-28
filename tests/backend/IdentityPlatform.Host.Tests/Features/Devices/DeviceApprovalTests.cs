using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Verifies the authority carried from the user code through approval and final device redemption.</summary>
public sealed class DeviceApprovalTests
{
    private const string Client = "device-client";
    private const string Entry = "device-entry";
    private const string Subject = "account-id";
    private const string Authorization = "original-authorization";
    private const string Application = "registered-application";
    private const string Other = "another-value";
    private const string Identity = "account";
    private const int Lifetime = 600;
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_900_000_000);

    /// <summary>The prepared replacement has to match the signed-in account, original device entry, authorization and the sole presenter.</summary>
    [Theory]
    [InlineData(Claims.Subject, Other)]
    [InlineData(Claims.Private.AuthorizationId, Other)]
    [InlineData(Claims.Private.TokenId, Other)]
    [InlineData(Claims.Private.Presenter, null)]
    [InlineData(Claims.Private.Presenter, Other)]
    public void Given_PreparedDevice_When_ItsBindingChanges_Then_ApprovalIsRefused(string type, string? value)
    {
        var (signIn, user) = Preparing();
        var original = signIn.DeviceCodePrincipal!;
        Assert.Same(original, BoundDeviceApproval.RequirePreparedDevice(signIn, user));
        original.SetClaim(type, value);
        Assert.Throws<InvalidOperationException>(() => BoundDeviceApproval.RequirePreparedDevice(signIn, user));
    }

    /// <summary>The installed handler cannot bind an absent device, unauthenticated account or missing subject.</summary>
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Given_NativeVerification_When_ARequiredPrincipalIsMissing_Then_BindingStops(bool missingDevice, bool anonymous, bool missingSubject)
    {
        var (signIn, user) = Preparing();
        if (missingDevice)
        {
            signIn.DeviceCodePrincipal = null;
        }
        if (anonymous)
        {
            signIn.Principal = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject);
        }
        if (missingSubject)
        {
            signIn.Principal!.SetClaim(Claims.Subject, (string?)null);
        }
        Assert.Throws<InvalidOperationException>(() => BoundDeviceApproval.RequirePreparedDevice(signIn, user));
    }

    /// <summary>A device can only lose lifetime on approval. Invalid native dates prevent any publication.</summary>
    [Theory]
    [InlineData(null, Lifetime, null)]
    [InlineData(Lifetime, Lifetime + 1, null)]
    [InlineData(0, null, null)]
    [InlineData(0, 0, null)]
    [InlineData(0, Lifetime - 1, Lifetime - 1)]
    [InlineData(0, Lifetime + 1, Lifetime)]
    public void Given_Approval_When_NativeDatesAreBound_Then_TheOriginalWindowIsRespected(int? created, int? expires, int? bound)
    {
        var device = new ClaimsPrincipal(new ClaimsIdentity(Identity))
            .SetCreationDate(created.HasValue ? Now.AddSeconds(created.Value) : null)
            .SetExpirationDate(expires.HasValue ? Now.AddSeconds(expires.Value) : null);
        var deadline = Now.AddSeconds(Lifetime);
        if (bound.HasValue)
        {
            Assert.Equal(Now.AddSeconds(bound.Value), BoundDeviceApproval.BoundExpiry(device, deadline));
            Assert.Equal(Now.AddSeconds(bound.Value), device.GetExpirationDate());
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => BoundDeviceApproval.BoundExpiry(device, deadline));
        }
    }

    /// <summary>The native approval must still identify the same authorization, account and client at the time of the poll.</summary>
    [Theory]
    [InlineData(Claims.Private.AuthorizationId, Other)]
    [InlineData(Claims.Subject, Other)]
    [InlineData(Claims.Private.Presenter, null)]
    [InlineData(Claims.Private.Presenter, Other)]
    [InlineData(Claims.Private.ExpirationDate, null)]
    public void Given_ApprovedDecision_When_DeviceClaimsChange_Then_RedemptionIsRefused(string claim, string? value)
    {
        var (row, policy, device) = Approved();
        Assert.Equal(Now.AddSeconds(Lifetime), DeviceTokenBinding.ApprovedExpiry(row, policy, Client, device, Now));
        device.SetClaim(claim, value);
        Assert.Null(DeviceTokenBinding.ApprovedExpiry(row, policy, Client, device, Now));
    }

    /// <summary>Replacement of a registration or human decision and expiry at the original instant invalidate redemption.</summary>
    [Theory]
    [InlineData(DecisionChange.Denied)]
    [InlineData(DecisionChange.MissingSubject)]
    [InlineData(DecisionChange.OtherApplication)]
    [InlineData(DecisionChange.NewRevision)]
    [InlineData(DecisionChange.MissingAuthorization)]
    [InlineData(DecisionChange.ChangedDeadline)]
    [InlineData(DecisionChange.Expired)]
    public void Given_ApprovedDevice_When_CurrentDecisionChanges_Then_OriginalAuthorityIsRequired(DecisionChange change)
    {
        var (row, policy, device) = Approved();
        var now = Now;
        switch (change)
        {
            case DecisionChange.Denied:
                row.State = ManagedLoginState.Denied;
                break;
            case DecisionChange.MissingSubject:
                row.UserId = null;
                break;
            case DecisionChange.OtherApplication:
                policy.ApplicationId = Other;
                break;
            case DecisionChange.NewRevision:
                policy.Revision++;
                break;
            case DecisionChange.MissingAuthorization:
                row.AuthorizationId = null;
                break;
            case DecisionChange.ChangedDeadline:
                device.SetExpirationDate(Now.AddSeconds(Lifetime - 1));
                break;
            case DecisionChange.Expired:
                now = Now.AddSeconds(Lifetime);
                break;
        }
        Assert.Null(DeviceTokenBinding.ApprovedExpiry(row, policy, Client, device, now));
    }

    /// <summary>Constructs independent account, device and user-code principals with matching native references.</summary>
    private static (OpenIddictServerEvents.ProcessSignInContext SignIn, ClaimsPrincipal User) Preparing()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.ClientId, Client)
            .SetClaim(Claims.Private.DeviceCodeId, Entry).SetAuthorizationId(Authorization);
        var account = new ClaimsPrincipal(new ClaimsIdentity(Identity)).SetClaim(Claims.Subject, Subject);
        var device = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject)
            .SetAuthorizationId(Authorization).SetTokenId(Entry).SetPresenters(Client);
        return (new OpenIddictServerEvents.ProcessSignInContext(new()) { Principal = account, DeviceCodePrincipal = device }, user);
    }

    /// <summary>Constructs a stored human decision and an independently prepared poll principal.</summary>
    private static (ManagedLoginInteraction Row, ApplicationPolicy Policy, ClaimsPrincipal Device) Approved()
    {
        var deadline = Now.AddSeconds(Lifetime);
        var row = new ManagedLoginInteraction
        {
            State = ManagedLoginState.DeviceApproved,
            UserId = Subject,
            AuthorizationId = Authorization,
            ApplicationId = Application,
            ApplicationRevision = 1,
            NativeDependencyExpiresAt = deadline.ToUnixTimeSeconds()
        };
        var policy = new ApplicationPolicy { ApplicationId = Application, Revision = 1 };
        var device = new ClaimsPrincipal(new ClaimsIdentity()).SetClaim(Claims.Subject, Subject)
            .SetPresenters(Client).SetAuthorizationId(Authorization).SetExpirationDate(deadline);
        return (row, policy, device);
    }

    /// <summary>Names independent ways a persisted approval can cease to authorize redemption.</summary>
    public enum DecisionChange
    {
        Denied, MissingSubject, OtherApplication, NewRevision, MissingAuthorization, ChangedDeadline, Expired
    }
}
