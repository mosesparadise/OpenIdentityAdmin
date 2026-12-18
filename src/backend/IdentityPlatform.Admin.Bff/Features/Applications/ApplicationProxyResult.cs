using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Holds only validated finite response data; default diagnostic formatting cannot disclose a one-time credential.</summary>
internal sealed class ApplicationProxyResult(int status, ApplicationDetails? details, ApplicationCredentialOutput? credential, string? version)
{
    private const int RetiredMinimumRevision = 2;

    private const int SecretBytes = 32;
    private const int RevisionStart = 66;
    internal int Status => status;
    internal ApplicationDetails? Details => details;
    internal ApplicationCredentialOutput? Credential => credential;
    internal string? Version => version;

    /// <summary>Rejects downstream schema, resource and ETag substitution before any response can be published.</summary>
    internal static ApplicationProxyResult Parse(byte[] bytes, string tag, ApplicationMutationRequest mutation, int status)
    {
        ApplicationCredentialOutput? credential = null;
        var details = mutation.Action is ApplicationProxyAction.CreateWebKey or ApplicationProxyAction.CreateMachineKey or ApplicationProxyAction.ReplaceKey or ApplicationProxyAction.CreateNative or ApplicationProxyAction.CreateBrowser or ApplicationProxyAction.CreateDevice or ApplicationProxyAction.Edit or ApplicationProxyAction.Disable or ApplicationProxyAction.Enable ? ApplicationJson.Parse<ApplicationDetails>(bytes) :
            (credential = ApplicationJson.Parse<ApplicationCredentialOutput>(bytes)).Application;
        var revision = long.Parse(tag.AsSpan(RevisionStart, tag.Length - RevisionStart - 1), System.Globalization.CultureInfo.InvariantCulture);
        if (!Valid(details) || !ApplicationVersion.Matches(tag, details.Id, revision) || !mutation.Matches(details, revision) ||
            credential is not null && !ValidSecret(credential.ClientSecret))
        {
            throw new InvalidDataException();
        }
        return new(status, details, credential, tag);
    }

    /// <summary>Accepts only the requested resource, validating managed versions or the deliberately empty protected-registration projection.</summary>
    internal static ApplicationProxyResult ParseDetails(byte[] bytes, string id, string? tag)
    {
        var details = ApplicationJson.Parse<ApplicationDetails>(bytes);
        if (details.Id != id || details.ExpiresAt.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException();
        }
        if (details.Editable || details.Retired)
        {
            if (!(details.Retired ? Terminal(details) : Valid(details)) || !ApplicationVersion.IsCanonical(tag))
            {
                throw new InvalidDataException();
            }
            var revision = long.Parse(tag!.AsSpan(RevisionStart, tag!.Length - RevisionStart - 1), System.Globalization.CultureInfo.InvariantCulture);
            if (!ApplicationVersion.Matches(tag, id, revision) || details.Retired && revision < RetiredMinimumRevision)
            {
                throw new InvalidDataException();
            }
        }
        else if (!ApplicationProjection.IsValid(new(details.Id, details.ClientId, details.DisplayName, null)) ||
            details.RedirectUris is not { Count: 0 } || details.Origins is not null || details.PostLogoutRedirectUri is not null || details.RequirePar || details.Profile is not null || details.Credential is not null || details.Enabled is not null ||
            details.Retired || details.Retirement is not null || tag is not null)
        {
            throw new InvalidDataException();
        }
        return new(StatusCodes.Status200OK, details, null, tag);
    }

    /// <summary>Requires the selected managed profile and exact finite lifecycle/presentation fields, excluding native protected state.</summary>
    internal static bool Valid(ApplicationDetails details) => Managed(details) && details.Editable && !details.Retired && details.Retirement is null;

    /// <summary>Retains managed profile/credential metadata for terminal read-only targets without accepting protected-native shapes.</summary>
    private static bool Managed(ApplicationDetails details) =>
        (details.PostLogoutRedirectUri is null || details.Profile == ApplicationEditorRules.Profile &&
            ApplicationEditorRules.IsLogoutReturn(details.PostLogoutRedirectUri, details.RedirectUris)) && (!details.RequirePar || details.Profile == ApplicationEditorRules.Profile) &&
        ApplicationEditorRules.IsText(details.Id, ApplicationProjection.IdentifierLength) &&
        ApplicationEditorRules.IsClientId(details.ClientId) && (details.Profile is ApplicationEditorRules.DeviceProfile or MachineClientRules.Profile or MachineClientRules.KeyProfile
            ? ApplicationEditorRules.IsDisplayOnlyEdit(new ApplicationEdit(details.DisplayName!, details.RedirectUris))
            : ApplicationEditorRules.Validate(new ApplicationEdit(details.DisplayName!, details.RedirectUris)).Count == 0) &&
        details.Enabled is not null && details.ExpiresAt.Offset == TimeSpan.Zero &&
        (details.Profile == ApplicationEditorRules.DeviceProfile && details.Credential is null && details.Origins is null ||
        details.Profile == ApplicationEditorRules.BrowserProfile && details.Credential is null && BrowserOriginPolicy.IsValid(details.Origins) ||
        details.Profile == ApplicationEditorRules.NativeProfile && details.Origins is null && details.Credential is null && details.RedirectUris.All(ApplicationEditorRules.IsNativeRedirect) ||
        details.Profile is ApplicationEditorRules.Profile or ApplicationEditorRules.WebKeyProfile or MachineClientRules.Profile or MachineClientRules.KeyProfile && details.Origins is null && details.Credential is { } dates && dates.IssuedAt.Offset == TimeSpan.Zero && dates.ExpiresAt.Offset == TimeSpan.Zero &&
        dates.IssuedAt.Ticks % TimeSpan.TicksPerSecond == 0 && dates.ExpiresAt.Ticks % TimeSpan.TicksPerSecond == 0 && dates.ExpiresAt > dates.IssuedAt);

    /// <summary>Accepts only a disabled irreversible managed projection and canonical bounded linked-job reference.</summary>
    private static bool Terminal(ApplicationDetails details) => Managed(details) && details.Retired && !details.Editable && details.Enabled == false &&
        details.Retirement is { } retirement && GrantRevocationRules.TryKey(retirement.JobId, out _) && retirement.RetiredAt.Offset == TimeSpan.Zero &&
        retirement.RetiredAt.Ticks % TimeSpan.TicksPerSecond == 0 && (details.Credential is null || retirement.RetiredAt >= details.Credential.IssuedAt) && retirement.RetiredAt < details.ExpiresAt;

    /// <summary>Accepts only the canonical finite native-generated secret shape, never arbitrary downstream credential text.</summary>
    private static bool ValidSecret(string secret)
    {
        Span<byte> buffer = stackalloc byte[SecretBytes];
        return Convert.TryFromBase64String(secret, buffer, out var written) && written == SecretBytes && Convert.ToBase64String(buffer) == secret;
    }
}
