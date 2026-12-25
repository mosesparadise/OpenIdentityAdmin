namespace IdentityPlatform.ServiceDefaults.Features.TrustedProxy;

/// <summary>Reports invalid forwarding configuration without disclosing any settings.</summary>
/// <example><code>catch (TrustedProxyConfigurationException error) { Console.Error.WriteLine(error.Message); }</code></example>
public sealed class TrustedProxyConfigurationException() : Exception("Invalid trusted proxy configuration.")
{
    public const int ExitCode = 2;
}
