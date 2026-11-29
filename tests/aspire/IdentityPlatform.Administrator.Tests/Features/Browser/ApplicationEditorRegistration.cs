namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Binds the saved application identity and callback to the relying party that completes its browser journey.</summary>
internal sealed class ApplicationEditorRegistration(string id, string clientId, string callback)
{
    /// <summary>Retains both observed one-time secrets for browser privacy checks and the current secret for Basic authentication.</summary>
    internal ApplicationEditorRegistration(string id, string clientId, string callback, string secret, string previous)
        : this(id, clientId, callback)
    {
        Secrets = [previous, secret];
    }

    internal string Id => id;
    internal string ClientId => clientId;
    internal string Callback => callback;
    internal string Secret => Secrets.Last();
    internal string[] Secrets { get; } = [];
}
