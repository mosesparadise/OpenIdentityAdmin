using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.SelfService;

/// <summary>Accepts anonymous requests for a single existing address without publishing eligibility or delivery state.</summary>
internal sealed class PublicResetService(IServiceScopeFactory factory, TimeProvider clock, SelfServiceResetPolicy policy,
    ILookupNormalizer normalizer, RecoveryRedemption redemption)
{
    private const string Requested = "SelfServiceResetRequested", Visitor = "Visitor", User = "User", Format = "N";

    /// <summary>Charges every admitted POST before form validation without sharing capacity with administrator requests.</summary>
    internal async Task<bool> AdmitAsync(bool completion, CancellationToken token)
    {
        var window = completion ? PublicRequestWindow.ResetFinish : PublicRequestWindow.ResetStart;
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => PublicFormBudget.ChargeAsync(scope, window, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Looks up only syntactically bounded requests after admission.</summary>
    internal async Task StartAsync(string? name, string? address, CancellationToken token)
    {
        if (name is not { Length: > 0 and <= UserDirectoryRules.UserNameLength } || string.IsNullOrEmpty(address) || !UserProfileRules.IsEmail(address))
        {
            return;
        }
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync(scope,
                (db, ct) => QueueAsync(db, name, address, ct), current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Requires a public proof and an owner-selected password before native redemption.</summary>
    internal async Task<bool> FinishAsync(string? code, string? password, CancellationToken token)
    {
        const int MaximumPassword = 256;
        return code is not null && password is { Length: > 0 and <= MaximumPassword } &&
            await redemption.CompleteAsync(code, password, token, selfService: true);
    }

    /// <summary>Requires exact normalized fields under the profile lock and preserves any earlier unexpired work.</summary>
    private async Task<bool> QueueAsync(PlatformDbContext db, string name, string address, CancellationToken token)
    {
        var normalized = normalizer.NormalizeName(name);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.NormalizedUserName == normalized, token);
        if (user is null || user.NormalizedUserName != normalized || user.NormalizedEmail != normalizer.NormalizeEmail(address) ||
            !await SelfServiceResetPolicy.EligibleAsync(db, user, token))
        {
            return false;
        }
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var requests = db.Set<RecoveryRequest>();
        var row = await requests.SingleOrDefaultAsync(item => item.UserId == user.Id, token);
        if (row is not null && (row.UserId != user.Id || row.ExpiresAt > now && !row.Consumed))
        {
            return false;
        }
        var reservation = policy.Reserve(user, checked(now + RecoveryRequest.LifetimeSeconds));
        var matches = db.Set<ResetCooldown>().Where(item => item.Subject == reservation.Subject || item.Recipient == reservation.Recipient);
        if (await matches.AnyAsync(item => item.ExpiresAt > now, token))
        {
            return false;
        }
        await matches.Where(item => item.ExpiresAt <= now).ExecuteDeleteAsync(token);
        db.Add(reservation);
        if (row is null)
        {
            row = new RecoveryRequest { UserId = user.Id, Binding = string.Empty };
            requests.Add(row);
        }
        row.Begin(string.Empty, confirmAddress: false, now, selfService: true);
        row.Binding = policy.Bind(user, row);
        await IdentityChangeAudit.SaveAsync(db, row.Id.ToString(Format), user.Id, User, Requested, row.Id, now, token, Visitor);
        return true;
    }
}
