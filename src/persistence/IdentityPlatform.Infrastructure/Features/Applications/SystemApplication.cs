using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Protect reserved registrations independently of provider collation or persisted system bindings.</summary>
internal static class SystemApplication
{
    private const string PilotClient = "identityplatform-pilot";

    /// <summary>Apply the same ownership boundary to edits, details and configuration reports.</summary>
    internal static bool Reserved(string clientId) =>
        string.Equals(clientId, AdministratorProtocolIdentity.ClientId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(clientId, PilotClient, StringComparison.OrdinalIgnoreCase);
}
