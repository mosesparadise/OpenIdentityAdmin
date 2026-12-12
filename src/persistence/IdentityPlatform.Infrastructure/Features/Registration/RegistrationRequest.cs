using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Registration;

/// <summary>Holds one encrypted recipient and single-use proof until creation or expiry.</summary>
internal sealed class RegistrationRequest
{
    internal const int Lifetime = 900, MaximumPending = 4096, DeliveryLimit = 4;
    public Guid Id
    {
        get; init;
    }
    public required string Recipient
    {
        get; init;
    }
    public required byte[] Envelope
    {
        get; init;
    }
    public long ExpiresAt
    {
        get; init;
    }
    public long NextAttempt
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }
    public bool Delivered
    {
        get; set;
    }
    public Guid Revision
    {
        get; set;
    }

    /// <summary>Indexes a fixed-size recipient fingerprint, dispatch eligibility and bounded cleanup.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        const int FingerprintLength = 64, EnvelopeLimit = 2048;
        var row = builder.Entity<RegistrationRequest>();
        row.Property(item => item.Recipient).HasMaxLength(FingerprintLength).IsUnicode(false);
        row.Property(item => item.Envelope).HasMaxLength(EnvelopeLimit);
        row.Property(item => item.Revision).IsConcurrencyToken();
        row.HasIndex(item => item.Recipient).IsUnique();
        row.HasIndex(item => item.ExpiresAt);
        row.HasIndex(item => new { item.Delivered, item.NextAttempt });
        var budget = builder.Entity<PublicRequestWindow>();
        const string OriginalTable = "RegistrationWindow";
        budget.ToTable(OriginalTable);
        budget.Property(item => item.Id).ValueGeneratedNever();
        budget.HasData(new PublicRequestWindow { Id = PublicRequestWindow.Request }, new PublicRequestWindow { Id = PublicRequestWindow.Complete },
            new PublicRequestWindow { Id = PublicRequestWindow.ResetStart }, new PublicRequestWindow { Id = PublicRequestWindow.ResetFinish });
    }
}

/// <summary>Shares fixed request and completion limits between all issuer instances.</summary>
internal sealed class PublicRequestWindow
{
    internal const int Request = 1, Complete = 2, ResetStart = 3, ResetFinish = 4;
    public int Id
    {
        get; init;
    }
    public long StartedAt
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }
}
