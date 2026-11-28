using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;

namespace IdentityPlatform.Host.Tests.Features.Applications;

/// <summary>Checks public key approval and replay inputs against a registration's identity, revision and lifetime.</summary>
public sealed class ManagedKeyApprovalTests(AdministratorRegistrationFixture fixture) : IClassFixture<AdministratorRegistrationFixture>
{
    private const string ApplicationId = "permanent-service-key";
    private const string OtherApplication = "other-service-key";
    private const string Identifier = "synthetic-assertion-id";
    private const long Issued = 100;
    private const long Observed = 101;
    private const long Expires = 160;
    private const long CredentialDeadline = 200;
    private const long RetentionDeadline = 190;
    private static readonly Lazy<AdministratorRegistrationFixture> Successor = new(() => new());

    /// <summary>Only live key-authenticated registrations with a positive credential revision receive initial approval.</summary>
    [Theory]
    [InlineData(ApplicationKeyApproval.MachineProfile, 1L, false, true)]
    [InlineData(ApplicationKeyApproval.WebProfile, 1L, false, true)]
    [InlineData(MachineClientRules.Profile, 1L, false, false)]
    [InlineData(ApplicationKeyApproval.MachineProfile, 0L, false, false)]
    [InlineData(ApplicationKeyApproval.MachineProfile, 1L, true, false)]
    public void Given_RegistrationState_When_ApprovalCreated_Then_ProfileAndCredentialRevisionAreRequired(string profile, long revision, bool retired, bool accepted)
    {
        var policy = Policy();
        policy.Profile = profile;
        policy.CredentialRevision = revision;
        policy.Retired = retired;
        if (!accepted)
        {
            Assert.Throws<InvalidOperationException>(() => ApplicationKeyApproval.Create(policy, fixture.Key));
            return;
        }
        var approval = ApplicationKeyApproval.Create(policy, fixture.Key);
        Assert.Equal(ApplicationId, approval.ApplicationId);
        Assert.Equal(revision, approval.CredentialRevision);
        Assert.Equal(fixture.Key.Fingerprint, approval.Fingerprint);
    }

    /// <summary>Replaying a previously captured proof requires the original registered public key and its still-current policy.</summary>
    [Theory]
    [InlineData(KeyApprovalState.Current, true)]
    [InlineData(KeyApprovalState.ProfileChanged, false)]
    [InlineData(KeyApprovalState.Disabled, false)]
    [InlineData(KeyApprovalState.Retired, false)]
    [InlineData(KeyApprovalState.OtherApplication, false)]
    [InlineData(KeyApprovalState.Replaced, false)]
    [InlineData(KeyApprovalState.BeforeIssue, false)]
    [InlineData(KeyApprovalState.BeforeWatermark, false)]
    [InlineData(KeyApprovalState.AtExpiry, false)]
    [InlineData(KeyApprovalState.DifferentKeyId, false)]
    [InlineData(KeyApprovalState.InvalidIdentifier, false)]
    [InlineData(KeyApprovalState.FutureNotBefore, false)]
    public void Given_CapturedAssertion_When_UsePrepared_Then_OnlyCurrentApprovedEvidenceIsRetained(KeyApprovalState state, bool accepted)
    {
        var policy = Policy();
        var approval = ApplicationKeyApproval.Create(policy, fixture.Key);
        var key = fixture.Key.CreateNativeKey();
        if (state == KeyApprovalState.DifferentKeyId)
        {
            key.Kid = OtherApplication;
        }
        var proof = new SignedClientAssertion(ApplicationId, state == KeyApprovalState.InvalidIdentifier ? string.Empty : Identifier,
            Issued, Expires, state == KeyApprovalState.FutureNotBefore ? Observed + 1 : null, key);
        Apply(state, policy);
        var use = ApplicationAssertionUse.FromProof(policy, approval, fixture.Key, proof, Observed);
        if (!accepted)
        {
            Assert.Null(use);
            return;
        }
        Assert.NotNull(use);
        Assert.Equal(ApplicationId, use.ApplicationId);
        Assert.Equal(policy.CredentialRevision, use.CredentialRevision);
        Assert.Equal(RetentionDeadline, use.RetainUntil);
    }

    /// <summary>A rejected registration, overflow or skipped revision leaves the initial public approval unchanged.</summary>
    [Theory]
    [InlineData(1L, OtherApplication, 2L)]
    [InlineData(1L, ApplicationId, 1L)]
    [InlineData(1L, ApplicationId, 3L)]
    [InlineData(long.MaxValue, ApplicationId, long.MaxValue)]
    public void Given_InvalidSuccessor_When_KeyReplaced_Then_OriginalApprovalIsPreserved(long oldRevision, string successorId, long nextRevision)
    {
        var policy = Policy();
        policy.CredentialRevision = oldRevision;
        var approval = ApplicationKeyApproval.Create(policy, fixture.Key);
        var successor = Policy();
        successor.CredentialRevision = nextRevision;
        successor.ApplicationId = successorId;
        Assert.Throws<InvalidOperationException>(() => approval.Replace(successor, Successor.Value.Key));
        Assert.Equal(ApplicationId, approval.ApplicationId);
        Assert.Equal(oldRevision, approval.CredentialRevision);
        Assert.Equal(fixture.Key.Fingerprint, approval.Fingerprint);
    }

    /// <summary>Changes a single dimension of the approved policy while preserving every other registration property.</summary>
    private static void Apply(KeyApprovalState state, ApplicationPolicy policy)
    {
        switch (state)
        {
            case KeyApprovalState.ProfileChanged:
                policy.Profile = MachineClientRules.Profile;
                break;
            case KeyApprovalState.Disabled:
                policy.Enabled = false;
                break;
            case KeyApprovalState.Retired:
                policy.Retired = true;
                break;
            case KeyApprovalState.OtherApplication:
                policy.ApplicationId = OtherApplication;
                break;
            case KeyApprovalState.Replaced:
                policy.CredentialRevision++;
                break;
            case KeyApprovalState.BeforeIssue:
                policy.CredentialIssuedAt = Observed + 1;
                break;
            case KeyApprovalState.BeforeWatermark:
                policy.ObservedAt = Observed + 1;
                break;
            case KeyApprovalState.AtExpiry:
                policy.CredentialExpiresAt = Observed;
                break;
        }
    }

    /// <summary>Creates an independent enabled synthetic machine registration with explicit bounded times.</summary>
    private static ApplicationPolicy Policy() => new()
    {
        ApplicationId = ApplicationId,
        Profile = MachineClientRules.KeyProfile,
        Enabled = true,
        Revision = 1,
        CredentialRevision = 1,
        CredentialIssuedAt = Issued,
        CredentialExpiresAt = CredentialDeadline,
        ObservedAt = Observed
    };
}

/// <summary>Identifies each independent registration, receipt or signed-claim precondition.</summary>
public enum KeyApprovalState
{
    Current, ProfileChanged, Disabled, Retired, OtherApplication, Replaced, BeforeIssue, BeforeWatermark,
    AtExpiry, DifferentKeyId, InvalidIdentifier, FutureNotBefore
}
