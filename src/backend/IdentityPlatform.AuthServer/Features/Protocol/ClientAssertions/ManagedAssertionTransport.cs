using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Core.Features.Applications;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;

/// <summary>Retains the client and grant selected from an exact server-to-server assertion form before native extraction.</summary>
internal sealed class ManagedAssertionTransport(string clientId)
{
    private const int MaximumCodeLength = 4096;
    private static readonly string[] MachineFields = [OpenIddictConstants.Parameters.ClientId, OpenIddictConstants.Parameters.GrantType,
        OpenIddictConstants.Parameters.Scope, OpenIddictConstants.Parameters.ClientAssertion, OpenIddictConstants.Parameters.ClientAssertionType];
    private static readonly string[] CodeFields = [OpenIddictConstants.Parameters.ClientId, OpenIddictConstants.Parameters.GrantType,
        OpenIddictConstants.Parameters.Code, OpenIddictConstants.Parameters.RedirectUri, OpenIddictConstants.Parameters.CodeVerifier,
        OpenIddictConstants.Parameters.ClientAssertion, OpenIddictConstants.Parameters.ClientAssertionType];

    /// <summary>Checks exact form keys and multiplicity before the library validates the signature, redirect and S256 proof.</summary>
    internal static bool Valid(IFormCollection form)
    {
        if (form.Files.Count != 0 || form.Any(field => field.Value.Count != 1) ||
            form[OpenIddictConstants.Parameters.ClientAssertionType] != OpenIddictConstants.ClientAssertionTypes.JwtBearer ||
            form[OpenIddictConstants.Parameters.ClientAssertion].ToString() is not { Length: > 0 and <= ClientAssertionShape.MaximumBytes } proof || !proof.All(char.IsAscii))
        {
            return false;
        }
        var keys = form.Keys.ToHashSet(StringComparer.Ordinal);
        return form[OpenIddictConstants.Parameters.GrantType].ToString() switch
        {
            OpenIddictConstants.GrantTypes.ClientCredentials => keys.SetEquals(MachineFields) &&
                MachineClientRules.ReadScopes(form[OpenIddictConstants.Parameters.Scope]) is not null,
            OpenIddictConstants.GrantTypes.RefreshToken => ManagedApplications.ManagedTokenTransport.Renewal(form, assertion: true),
            OpenIddictConstants.GrantTypes.AuthorizationCode => keys.SetEquals(CodeFields) &&
                form[OpenIddictConstants.Parameters.Code][0] is { Length: > 0 and <= MaximumCodeLength } &&
                ApplicationEditorRules.IsRedirect(form[OpenIddictConstants.Parameters.RedirectUri]) &&
                ProofKeyPolicy.IsVerifier(form[OpenIddictConstants.Parameters.CodeVerifier]),
            _ => false
        };
    }

    /// <summary>Binds the accepted raw form to its original client and grant before native extraction.</summary>
    internal static void Bind(OpenIddictServerTransaction transaction, string client, string grant) =>
        transaction.SetProperty(typeof(ManagedAssertionTransport).FullName!, new ManagedAssertionTransport(client) { Grant = grant });

    /// <summary>Checks the originally selected client before using the owned native managers.</summary>
    internal static bool Matches(OpenIddictServerTransaction transaction, string? client) =>
        transaction.GetProperty<ManagedAssertionTransport>(typeof(ManagedAssertionTransport).FullName!) is { } receipt &&
        receipt.Client == client;

    /// <summary>Requires the native request and the original assertion form to agree on both client and grant.</summary>
    internal static bool MatchesGrant(OpenIddictServerTransaction transaction, string? client, string grant) =>
        transaction.GetProperty<ManagedAssertionTransport>(typeof(ManagedAssertionTransport).FullName!) is { } receipt &&
        receipt.Client == client && receipt.Grant == grant && transaction.Request?.GrantType == grant;

    private string Client => clientId;
    private string? Grant
    {
        get; init;
    }
}
