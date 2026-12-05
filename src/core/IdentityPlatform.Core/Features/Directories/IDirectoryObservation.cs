namespace IdentityPlatform.Core.Features.Directories;

/// <summary>Exposes the absolute authority deadline shared by authenticated directory pages.</summary>
/// <example><code>DateTimeOffset deadline = observation.ExpiresAt;</code></example>
public interface IDirectoryObservation
{
    DateTimeOffset ExpiresAt
    {
        get;
    }
}
