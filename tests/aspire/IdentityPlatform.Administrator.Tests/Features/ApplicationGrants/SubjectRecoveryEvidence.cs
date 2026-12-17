using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;

/// <summary>Exercise partial progress and explicit recovery with later and unrelated native grants as controls.</summary>
internal static class SubjectRecoveryEvidence
{
    private const string Reason = "security-review", Read = "grants.read", Other = "another-account";
    private const string Stopped = "stopped", Processing = "processing", Done = "succeeded", Authority = "authority";
    private const string Advanced = "subject-grants-advanced", Finished = "subject-grants-revoked", Halted = "subject-grants-stopped";
    private const string Started = "subject-revoke-security-review", Resumed = "subject-resume-security-review";
    private const int Batch = 8, Total = Batch + 1, Approvals = 2, Controls = 2;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Bind the initial decision to all and only the reviewed IDs, including when a grant arrives before submit.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture http, string app)
    {
        await EmptyAsync(http);
        var before = await SubjectEvidence.ReviewAsync(http);
        var input = new SubjectRevocation(before.Subject, before.Version, Reason, true, null);
        var key = Guid.NewGuid().ToString();
        await SeedAsync(http, app, before.Subject, Total);
        await SubmitAsync(http, input, key, HttpStatusCode.Conflict);
        var review = await SubjectEvidence.ReviewAsync(http);
        Assert.Equal(Total, review.GrantCount);
        input = input with
        {
            Version = review.Version
        };
        var job = (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!;
        var later = await SeedAsync(http, app, review.Subject, 1);
        var other = await SeedAsync(http, app, Other, 1);
        Assert.True(await SubjectEvidence.BatchAsync(http, job.Id));
        var partial = (await SubjectEvidence.ReviewAsync(http)).Job!;
        Assert.Equal(Processing, partial.State);
        Assert.Equal(Batch, partial.Processed);
        await GrantHttpRecoveryTests.StopAndRestoreAsync(http, () => SubjectEvidence.BatchAsync(http, job.Id));
        await ResumeAsync(http, review.Subject, partial);
        await VerifyAsync(http, job.Id, later, other);
        await SubmitAsync(http, input, key, HttpStatusCode.Forbidden);
        await SubjectEvidence.SubmitAsync(http, input, key, HttpStatusCode.Forbidden, browser: true);
    }

    /// <summary>Even without a native grant, advance suspension and invalidate the earlier preview exactly once.</summary>
    private static async Task EmptyAsync(ApplicationHttpFixture http)
    {
        var before = await SubjectEvidence.ReviewAsync(http);
        Assert.Equal(0, before.GrantCount);
        var input = new SubjectRevocation(before.Subject, before.Version, Reason, true, null);
        var key = Guid.NewGuid().ToString();
        var done = (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!;
        Assert.Equal(Done, done.State);
        Assert.Equal(0, done.Total);
        var after = await SubjectEvidence.ReviewAsync(http);
        Assert.NotEqual(before.Version, after.Version);
        Assert.Equal(done.Id, (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!.Id);
        await SubmitAsync(http, input, Guid.NewGuid().ToString(), HttpStatusCode.Conflict);
        Assert.Equal(after.Version, (await SubjectEvidence.ReviewAsync(http)).Version);
    }

    /// <summary>Ensure stale reapproval cannot restart the job and exact replay cannot add another approval.</summary>
    private static async Task ResumeAsync(ApplicationHttpFixture http, string user, SubjectProgress partial)
    {
        var stopped = (await SubjectEvidence.ReviewAsync(http)).Job!;
        Assert.Equal(Stopped, stopped.State);
        Assert.Equal(Authority, stopped.Failure);
        Assert.Equal(Batch, stopped.Processed);
        var input = new SubjectRevocation(user, partial.Version, Reason, true, partial.Id);
        var key = Guid.NewGuid().ToString();
        await SubmitAsync(http, input, key, HttpStatusCode.Conflict);
        input = input with
        {
            Version = stopped.Version
        };
        var resumed = await SubjectEvidence.SubmitAsync(http, input, key, HttpStatusCode.Accepted, browser: true);
        Assert.Equal(partial.Id, resumed!.Id);
        Assert.Equal(resumed.Id, (await SubmitAsync(http, input, key, HttpStatusCode.Accepted))!.Id);
        Assert.True(await SubjectEvidence.BatchAsync(http, resumed.Id));
        var complete = (await SubjectEvidence.ReviewAsync(http)).Job!;
        Assert.Equal(Done, complete.State);
        Assert.Equal(Total, complete.Processed);
    }

    /// <summary>Check exact preserved controls and the durable audit trail, then remove read permission to test replay.</summary>
    private static async Task VerifyAsync(ApplicationHttpFixture http, Guid id, string later, string other)
    {
        await using var scope = http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(Approvals, await db.Set<SubjectGrantApproval>().CountAsync(row => row.JobId == id, Token));
        var entries = await db.Set<SecurityAuditIntent>().Where(row => row.TargetId == id.ToString()).Select(row => row.Event).ToArrayAsync(Token);
        Assert.Equal(new[] { Started, Advanced, Halted, Resumed, Finished }.Order(), entries.Order());
        var controls = await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().Where(row => row.Id == later || row.Id == other)
            .Select(row => row.Status).ToArrayAsync(Token);
        Assert.Equal(Controls, controls.Length);
        Assert.All(controls, value => Assert.Equal(OpenIddictConstants.Statuses.Valid, value));
        Assert.True(await db.RoleClaims.Where(row => row.ClaimValue == Read).ExecuteDeleteAsync(Token) > 0);
    }

    /// <summary>Create real OpenIddict authorizations independently of the subject job.</summary>
    private static async Task<string> SeedAsync(ApplicationHttpFixture http, string app, string subject, int count)
    {
        await using var scope = http.Scope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        string? id = null;
        for (var index = 0; index < count; index++)
        {
            var row = await manager.CreateAsync(new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = app,
                Subject = subject,
                Status = OpenIddictConstants.Statuses.Valid,
                Type = OpenIddictConstants.AuthorizationTypes.Permanent
            }, Token);
            id = await manager.GetIdAsync(row, Token);
        }
        return id!;
    }

    /// <summary>Use direct bearer authorization for the initial and replay commands.</summary>
    private static Task<SubjectProgress?> SubmitAsync(ApplicationHttpFixture http, SubjectRevocation input, string key, HttpStatusCode status) =>
        SubjectEvidence.SubmitAsync(http, input, key, status);
}
