using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Limits active recovery work to one row per subject and indexes bounded dispatch and redemption.</summary>
internal static class RecoveryModel
{
    /// <summary>Uses the provider's native identity key semantics with a portable conditional-write generation.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        var row = builder.Entity<RecoveryRequest>();
        row.HasKey(request => request.UserId);
        row.Property(request => request.SelfService).HasDefaultValue(false);
        var cooldown = builder.Entity<ResetCooldown>();
        cooldown.HasKey(entry => entry.Subject);
        cooldown.Property(entry => entry.Subject).HasMaxLength(RecoveryRequest.BindingLength).IsUnicode(false);
        cooldown.Property(entry => entry.Recipient).HasMaxLength(RecoveryRequest.BindingLength).IsUnicode(false);
        cooldown.HasIndex(entry => entry.Recipient).IsUnique();
        cooldown.HasIndex(entry => entry.ExpiresAt);
        row.HasIndex(request => request.Id).IsUnique();
        row.HasIndex(request => new { request.Consumed, request.Delivered, request.NextAttemptAt });
        row.Property(request => request.Binding).HasMaxLength(RecoveryRequest.BindingLength).IsUnicode(false);
        row.Property(request => request.Verifier).HasMaxLength(RecoveryRequest.BindingLength).IsUnicode(false);
        row.Property(request => request.Revision).IsConcurrencyToken();
        row.HasOne<PlatformUser>().WithMany().HasForeignKey(request => request.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Coalesces public resets even after a mailbox is reassigned or an administrator takes over.</summary>
internal sealed class ResetCooldown
{
    public required string Subject
    {
        get; init;
    }
    public required string Recipient
    {
        get; init;
    }
    public long ExpiresAt
    {
        get; init;
    }
}
