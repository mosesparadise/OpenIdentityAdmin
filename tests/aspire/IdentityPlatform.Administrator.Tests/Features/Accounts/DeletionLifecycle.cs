using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Tests.Fixtures;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Deletes a password-bearing ordinary account after receiving an unused single-use recovery code.</summary>
internal static class DeletionLifecycle
{
    internal const string Owner = "deletion-owner", Peer = "independent-mailbox-owner", Recovery = "/recovery-requests";
    private const string Confirm = """{"confirmed":true}""";

    /// <summary>Proves the acceptance boundary precedes deferred work, then restarts cleanup and verifies independent username reuse.</summary>
    internal static async Task<string> RequireAsync(ApplicationHttpFixture test, string bootstrapPilot, AccountEditorAuditFault fault,
        Func<Task<string>> receive, Func<string, Task<bool>> reset)
    {
        var actor = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(actor, GrantCases.Platform);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(bootstrapPilot) + DeletionWire.Review), HttpStatusCode.Conflict);
        var id = await CreateAsync(test, Owner);
        var password = GovernanceAccounts.Password(actor);
        await DeletionStorage.AddPasswordAsync(test, id, password);
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, Owner, password, RecoveryMailbox.Address));
        Assert.True(await RecoveryOwnerBrowser.ConfirmAsync(test, await receive()));
        var peer = await CreateAsync(test, Peer);
        var code = await RecoveryCodeAsync(test, id, receive);
        await DeletionStorage.AddPasswordAsync(test, peer, password);
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, Peer, password, RecoveryMailbox.Address));
        var native = await DisablementEvidence.SeedAsync(test, id);
        await DeletionStorage.SeedAsync(test, id, native);
        var devices = await DeletionDeviceWindows.SeedAsync(test, id, peer);
        var tag = await DeletionWire.ReviewAsync(test, id, Owner, true);
        await AccountEditorWire.DeniedAsync(DeletionWire.DeleteAsync(test, id, null), HttpStatusCode.PreconditionRequired);
        await AccountEditorWire.DeniedAsync(DeletionWire.DeleteAsync(test, id, tag, direct: false, await test.TokenAsync()), HttpStatusCode.BadRequest);
        await RequireRollbackAsync(test, id, tag, fault);
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, Owner, password));
        var job = await AdmitAsync(test, id, tag);
        await DeletionWire.RequireHiddenAsync(test, Owner);
        Assert.False(await RecoveryOwnerBrowser.CheckAsync(test, Owner, password));
        Assert.False(await reset(code));
        await AccountEditorWire.DeniedAsync(AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: Owner, email: RecoveryMailbox.Address),
            HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(AccountEditorWire.SendAsync(test, HttpMethod.Get, true, id), HttpStatusCode.NotFound);
        await DeletionWorkerEvidence.RequireAsync(test, id, job, fault);
        await DeletionStorage.RequireCompletedAsync(test, id, peer, native);
        await devices.RequireAsync(test);
        var replacement = await CreateAsync(test, Owner);
        Assert.NotEqual(id, replacement);
        await DeletionStorage.RequireReplacementAsync(test, replacement);
        Assert.False(await reset(code));
        using var replay = await DeletionWire.DeleteAsync(test, id, tag);
        Assert.Equal(job, await DeletionWire.ReceiptAsync(test, replay, id));
        await DeletionWire.StatusAsync(test, id, job, DeletionWire.Completed, direct: false);
        return replacement;
    }

    /// <summary>Creates a separate same-mailbox subject through the actual Identity manager-backed account editor.</summary>
    private static async Task<string> CreateAsync(ApplicationHttpFixture test, string name)
    {
        using var response = await AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: name, email: RecoveryMailbox.Address);
        var profile = await AccountEditorWire.ProfileAsync(test, response, HttpStatusCode.Created, name, RecoveryMailbox.Address);
        return profile.Id;
    }

    /// <summary>Accepts and delivers a real recovery request bound to the current account and consumes nothing before deletion.</summary>
    private static async Task<string> RecoveryCodeAsync(ApplicationHttpFixture test, string id, Func<Task<string>> receive)
    {
        var path = DeletionWire.Path(id) + Recovery;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        using var receipt = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, review.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        return await receive();
    }

    /// <summary>Arms the real API save interceptor and proves the permanent closure and admission receipt both rolled back.</summary>
    private static async Task RequireRollbackAsync(ApplicationHttpFixture test, string id, string version, AccountEditorAuditFault fault)
    {
        var before = fault.Fired;
        fault.ArmedEvent = DeletionWire.AcceptedEvent;
        await AccountEditorWire.DeniedAsync(DeletionWire.DeleteAsync(test, id, version), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(before + 1, fault.Fired);
        fault.ArmedEvent = null;
        Assert.Equal(version, await DeletionWire.ReviewAsync(test, id, Owner, true));
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Get, DeletionWire.Path(id) + DeletionWire.Job), HttpStatusCode.NotFound);
    }

    /// <summary>Races the authenticated API and BFF using the identical review, then reconciles both receipts by a fresh read.</summary>
    private static async Task<string> AdmitAsync(ApplicationHttpFixture test, string id, string version)
    {
        var proof = await AccountEditorWire.ProofAsync(test, DeletionWire.Review);
        var pair = await Task.WhenAll(DeletionWire.DeleteAsync(test, id, version), DeletionWire.DeleteAsync(test, id, version, direct: false, proof));
        using var api = pair[0];
        using var bff = pair[1];
        var job = await DeletionWire.ReceiptAsync(test, api, id);
        Assert.Equal(job, await DeletionWire.ReceiptAsync(test, bff, id, direct: false));
        await DeletionWire.StatusAsync(test, id, job, DeletionWire.Pending);
        return job;
    }

}
