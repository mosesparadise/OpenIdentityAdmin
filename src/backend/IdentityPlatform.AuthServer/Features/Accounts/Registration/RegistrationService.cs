using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Registration;

/// <summary>Admits anonymous mail requests and creates only fresh ordinary subjects after mailbox proof.</summary>
internal sealed class RegistrationService(IServiceScopeFactory factory, TimeProvider clock, RegistrationProtection protection)
{
    internal const int PasswordLimit = 256, CodeLength = 76;
    private const int RequestLimit = 30, CompletionLimit = 120, WindowSeconds = 60;
    private const string Requested = "RegistrationRequested", Created = "RegistrationCompleted", Visitor = "Visitor";
    private const string Pending = "Registration", Subject = "User", IdFormat = "N";

    /// <summary>Charges even invalid addresses and never reports eligibility to the requesting browser.</summary>
    internal Task<RegistrationResult> RequestAsync(string? address, CancellationToken token) =>
        RunAsync(RegistrationWindow.Request, (scope, db, current) => QueueAsync(scope, db, address, current), token);

    /// <summary>Checks the deployment budget before any mailbox or username lookup.</summary>
    internal Task<RegistrationResult> CompleteAsync(string? code, string? username, string? password, CancellationToken token) =>
        RunAsync(RegistrationWindow.Complete, (scope, db, current) => RedeemAsync(scope, db, code, username, password, current), token);

    /// <summary>Commits the attempt independently so failures and cancelled writes cannot reopen the shared budget.</summary>
    private async Task<RegistrationResult> RunAsync(int window,
        Func<ProtocolStorageScope, PlatformDbContext, CancellationToken, Task<RegistrationResult>> work, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            if (!await request.RunAsync(factory, (scope, current) => ChargeAsync(scope, window, current)))
            {
                return RegistrationResult.Invalid;
            }
            return await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync(scope,
                (db, cancellation) => work(scope, db, cancellation), current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Increments a fixed migration-seeded window with one conditional statement, including at rollover.</summary>
    private static async ValueTask<bool> ChargeAsync(ProtocolStorageScope scope, int window, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var admitted = await scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
            var cutoff = now - WindowSeconds;
            var limit = window == RegistrationWindow.Request ? RequestLimit : CompletionLimit;
            return await db.Set<RegistrationWindow>().Where(row => row.Id == window && row.StartedAt <= now &&
                    (row.StartedAt <= cutoff || row.Attempts < limit))
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Attempts, row => row.StartedAt <= cutoff ? 1 : row.Attempts + 1)
                    .SetProperty(row => row.StartedAt, row => row.StartedAt <= cutoff ? now : row.StartedAt), current) == 1;
        }, token, write: true);
        await transaction.CommitAsync(token);
        return admitted;
    }

    /// <summary>Coalesces by native normalized address without claiming a username or creating a provisional account.</summary>
    private async Task<RegistrationResult> QueueAsync(ProtocolStorageScope scope, PlatformDbContext db, string? address, CancellationToken token)
    {
        if (string.IsNullOrEmpty(address) || !UserProfileRules.IsEmail(address))
        {
            return RegistrationResult.Invalid;
        }
        var normalized = scope.Services.GetRequiredService<ILookupNormalizer>().NormalizeEmail(address)!;
        var recipient = protection.Fingerprint(normalized);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var requests = db.Set<RegistrationRequest>();
        var existing = await requests.SingleOrDefaultAsync(row => row.Recipient == recipient, token);
        if (existing?.ExpiresAt > now || await db.Users.AnyAsync(user => user.NormalizedEmail == normalized, token))
        {
            return RegistrationResult.Invalid;
        }
        if (existing is not null)
        {
            await requests.Where(row => row.Id == existing.Id && row.ExpiresAt <= now).ExecuteDeleteAsync(token);
        }
        if (await requests.CountAsync(token) >= RegistrationRequest.MaximumPending)
        {
            return RegistrationResult.Invalid;
        }
        var request = protection.Create(address, recipient, now);
        db.Add(request);
        var id = request.Id.ToString(IdFormat);
        await IdentityChangeAudit.SaveAsync(db, id, id, Pending, Requested, request.Id, now, token, Visitor);
        return RegistrationResult.Pending;
    }

    /// <summary>Authenticates the single-use code before reporting profile validation or name availability.</summary>
    private async Task<RegistrationResult> RedeemAsync(ProtocolStorageScope scope, PlatformDbContext db, string? code,
        string? username, string? password, CancellationToken token)
    {
        const int Separator = 32;
        if (code is not { Length: CodeLength } || code[Separator] != '.' || !Guid.TryParseExact(code[..Separator], IdFormat, out var id))
        {
            return RegistrationResult.Invalid;
        }
        var request = await db.Set<RegistrationRequest>().SingleOrDefaultAsync(row => row.Id == id, token);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (request is null || request.ExpiresAt <= now || request.ExpiresAt - RegistrationRequest.Lifetime > now)
        {
            return RegistrationResult.Invalid;
        }
        var (address, proof) = protection.Open(request);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(proof), Encoding.UTF8.GetBytes(code[(Separator + 1)..])))
        {
            return RegistrationResult.Invalid;
        }
        using var active = scope.Services.GetRequiredService<NativeOperation>().Enter(token);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(db, token);
        var normalized = manager.NormalizeEmail(address);
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalized, token))
        {
            return RegistrationResult.Invalid;
        }
        if (username is null || !UserProfileRules.IsValid(new UserProfileInput(username, address)) ||
            password is not { Length: > 0 and <= PasswordLimit })
        {
            return RegistrationResult.Credentials;
        }
        return await CreateAsync(db, manager, request, new PlatformUser { UserName = username, Email = address, EmailConfirmed = true },
            password, token);
    }

    /// <summary>Uses the native credential store in the locked transaction and consumes proof only alongside the creation audit.</summary>
    private async Task<RegistrationResult> CreateAsync(PlatformDbContext db, UserProfileManager manager, RegistrationRequest request,
        PlatformUser user, string password, CancellationToken token)
    {
        var result = await manager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return RegistrationResult.Credentials;
        }
        if (!user.LockoutEnabled || !user.EmailConfirmed || string.IsNullOrEmpty(user.PasswordHash))
        {
            throw new InvalidDataException();
        }
        // Delivery acknowledgements can advance Revision during password hashing. Consume the immutable challenge.
        var consumed = await db.Set<RegistrationRequest>().Where(row => row.Id == request.Id &&
            row.Recipient == request.Recipient && row.ExpiresAt == request.ExpiresAt && row.Envelope == request.Envelope)
            .ExecuteDeleteAsync(token);
        if (consumed != 1)
        {
            throw new InvalidDataException();
        }
        await IdentityChangeAudit.SaveAsync(db, user.Id, user.Id, Subject, Created, request.Id, clock.GetUtcNow().ToUnixTimeSeconds(), token);
        if (clock.GetUtcNow().ToUnixTimeSeconds() >= request.ExpiresAt)
        {
            throw new InvalidDataException();
        }
        return RegistrationResult.Created;
    }
}

/// <summary>Limits browser feedback to generic proof failure or a proven recipient's next action.</summary>
internal enum RegistrationResult
{
    Invalid, Pending, Credentials, Created
}
