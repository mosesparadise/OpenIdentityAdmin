namespace IdentityPlatform.Infrastructure.Features.Identity.Persistence;

/// <summary>Holds one protected Identity credential binding and replay cutoff per administrator.</summary>
internal sealed class AdministratorPasskey
{
    public required string UserId
    {
        get; init;
    }
    /// <summary>Revocation can advance this cutoff even when an optional credential cannot be decrypted.</summary>
    public long InvalidatedThrough
    {
        get; set;
    }
    public required string Binding
    {
        get; set;
    }
}
