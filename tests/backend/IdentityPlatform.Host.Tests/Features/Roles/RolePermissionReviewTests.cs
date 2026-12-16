using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Host.Tests.Features.Roles;

/// <summary>Checks the administrative projection independently of the management service’s role definitions.</summary>
public sealed class RolePermissionReviewTests
{
    private const string RoleId = "specialist-role", Auditor = "Auditor", Audit = "audit.read", Keys = "keys.read", Admin = "administrators.assign";
    private const string Handle = "0123456789abcdef0123456789abcdef";
    private const string Preapprove = "applications.preapprove", ApplicationRole = "ApplicationAdministrator";
    private static readonly string[] ApplicationCatalogue =
    [
        "applications.credentials", "applications.disable", "applications.read", "applications.write",
        "audiences.read", "audiences.write", "configuration.evaluate", "configuration.read", "scopes.read", "scopes.write"
    ];
    private static readonly DateTimeOffset Deadline = DateTimeOffset.UnixEpoch.AddMinutes(1);
    private static readonly string[] Catalogue =
    [
        "applications.read", "audiences.read", "audit.read", "configuration.read", "grants.read",
        "keys.read", "roles.read", "scopes.read", "sessions.read", "users.read"
    ];

    /// <summary>Distinguishes a complete catalogue from the subset still granted to members of the reviewed role.</summary>
    [Fact]
    public void Given_AnAuditorReview_When_PermissionsAreWithdrawn_Then_TheEmptyAndPartialGrantsRemainValid()
    {
        var review = new RolePermissionReview(RoleId, Auditor, Catalogue, [], Deadline);
        Assert.True(review.IsValid(RoleId));
        Assert.True((review with
        {
            Granted = [Audit, Keys]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Granted = [Keys, Audit]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Granted = [Audit, Audit]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Granted = [Admin]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Allowed = [Audit, Keys]
        }).IsValid(RoleId));
        Assert.False(review.IsValid(Auditor));
    }

    /// <summary>Application management cannot acquire consent authority through either side of the specialist review.</summary>
    [Fact]
    public void Given_AnApplicationAdministrator_When_PreapprovalIsOfferedOrGranted_Then_TheReviewIsRejected()
    {
        var review = new RolePermissionReview(RoleId, ApplicationRole, ApplicationCatalogue, [], Deadline);
        Assert.True(review.IsValid(RoleId));
        Assert.False((review with
        {
            Granted = [Preapprove]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Allowed = ApplicationCatalogue.Append(Preapprove).Order(StringComparer.Ordinal).ToArray()
        }).IsValid(RoleId));
    }

    /// <summary>Only the platform role receives offline review authority, and specialist editors cannot add it to their catalogue.</summary>
    [Fact]
    public void Given_OfflineAccessReview_When_DefaultRolesAndSpecialistEditsAreChecked_Then_OnlyPlatformHasAuthority()
    {
        const string offline = "applications.offline";
        const string platform = "PlatformAdministrator";
        var owners = AdministratorPermissions.Bundles.Where(pair => pair.Value.Contains(offline)).Select(pair => pair.Key);
        Assert.Equal(platform, Assert.Single(owners));
        var review = new RolePermissionReview(RoleId, ApplicationRole, ApplicationCatalogue, [], Deadline);
        Assert.True(review.IsValid(RoleId));
        Assert.False((review with
        {
            Granted = [offline]
        }).IsValid(RoleId));
        Assert.False((review with
        {
            Allowed = ApplicationCatalogue.Append(offline).Order(StringComparer.Ordinal).ToArray()
        }).IsValid(RoleId));
    }

    /// <summary>Prevents an unrecognized, ambiguously spelled or platform role from becoming a specialist permission editor.</summary>
    [Theory]
    [InlineData("PlatformAdministrator")]
    [InlineData("auditor")]
    [InlineData("Auditor ")]
    [InlineData("CustomRole")]
    public void Given_AnIneligibleRole_When_TheBrowserReceivesItsProjection_Then_ItIsRejected(string role)
    {
        var review = new RolePermissionReview(RoleId, role, Catalogue, [], Deadline);
        Assert.False(review.IsValid(RoleId));
    }

    /// <summary>Rejects ambiguous locators and non-UTC or absent deadlines before the browser receives a handoff.</summary>
    [Fact]
    public void Given_APendingReceipt_When_ItsLocatorOrDeadlineIsInvalid_Then_ItCannotBePublished()
    {
        var pending = new RolePermissionPending(Handle, Deadline);
        Assert.True(pending.IsValid());
        Assert.False((pending with
        {
            Handle = Handle.ToUpperInvariant()
        }).IsValid());
        Assert.False((pending with
        {
            Handle = RoleId
        }).IsValid());
        Assert.False((pending with
        {
            ExpiresAt = Deadline.ToOffset(TimeSpan.FromHours(1))
        }).IsValid());
        Assert.False((pending with
        {
            ExpiresAt = DateTimeOffset.UnixEpoch
        }).IsValid());
    }

    /// <summary>Rejects noncanonical permission keys before checking membership of the role-specific catalogue.</summary>
    [Theory]
    [InlineData("audit.read", true)]
    [InlineData("audit.READ", false)]
    [InlineData("audit.read ", false)]
    [InlineData("features.unlisted", false)]
    public void Given_ASelectedPermission_When_AnAdditionOrRemovalIsRequested_Then_TheExactProductKeyIsRequired(string permission, bool valid)
    {
        Assert.Equal(valid, new RolePermissionChange(permission, true).IsValid());
        Assert.Equal(valid, new RolePermissionChange(permission, false).IsValid());
    }
}
