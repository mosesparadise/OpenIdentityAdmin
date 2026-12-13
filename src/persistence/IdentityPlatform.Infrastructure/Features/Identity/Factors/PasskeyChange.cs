namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Holds sensitive input only for the lifetime of the single POST.</summary>
internal sealed class PasskeyChange(string password, string code, string credential, bool remove)
{
    internal string Password => password;
    internal string AppCode => code;
    internal string Credential => credential;
    internal bool Remove => remove;
}
