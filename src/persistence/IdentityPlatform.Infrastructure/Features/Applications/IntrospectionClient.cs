using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Dedicated confidential resource registration. The resource name is the native client ID, never a presenter permission.</summary>
internal sealed record IntrospectionClient(string ApplicationId, string Resource, string AudienceId, long Revision, long ExpiresAt)
{
    private const string Binding = "introspection_audience_id", Version = "introspection_revision", Deadline = "introspection_expiry";
    private const int PropertyCount = 3;

    /// <summary>Construct the entire least-privilege descriptor for an operator-supplied credential.</summary>
    internal static OpenIddictApplicationDescriptor Describe(CatalogueAudience audience, long revision, long expires, string secret)
    {
        return new OpenIddictApplicationDescriptor
        {
            ApplicationType = ApplicationTypes.Web,
            ClientType = ClientTypes.Confidential,
            ConsentType = ConsentTypes.Explicit,
            ClientId = audience.Resource,
            DisplayName = audience.DisplayName,
            ClientSecret = secret,
            Permissions = { Permissions.Endpoints.Introspection },
            Properties =
            {
                [Binding] = JsonSerializer.SerializeToElement(audience.Id),
                [Version] = JsonSerializer.SerializeToElement(revision),
                [Deadline] = JsonSerializer.SerializeToElement(expires)
            }
        };
    }

    /// <summary>Re-read native authority under governance and reject aliases, managed registrations and replaced catalogue identities.</summary>
    internal static async ValueTask<IntrospectionClient?> ReadAsync(ProtocolStorageScope scope, string client, CancellationToken token, bool provisioning = false)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        var app = await manager.FindByClientIdAsync(client, token);
        if (app is null || !await ProtocolStorageRows.ReloadAsync(scope, app, token) || await manager.GetIdAsync(app, token) is not { } id)
        {
            return null;
        }
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, app, token);
        var properties = descriptor.Properties;
        if (descriptor.ClientId != client || !Dedicated(descriptor) || properties.Count != PropertyCount ||
            !properties.TryGetValue(Binding, out var audience) || audience.ValueKind != JsonValueKind.String || audience.GetString() is not { } key ||
            !properties.TryGetValue(Version, out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt64(out var revision) || revision <= 0 ||
            !properties.TryGetValue(Deadline, out var deadline) || deadline.ValueKind != JsonValueKind.Number || !deadline.TryGetInt64(out var expires) ||
            expires < 0 || expires > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            return null;
        }
        await ApplicationMutationWriter.RequireMutableAsync(scope, id, client, token);
        if (await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ApplicationPolicy>().AsNoTracking()
            .AnyAsync(row => row.ApplicationId == id, current), token))
        {
            return null;
        }
        var row = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ApiAudience>().AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == key, current), token);
        return row is not null && (provisioning || row.Enabled) && row.Id == key && CatalogueAudience.Capture(row).Resource == client
            ? new(id, client, key, revision, expires) : null;
    }

    /// <summary>No alternate authentication methods, callbacks, grants, scopes or other endpoints are accepted.</summary>
    private static bool Dedicated(OpenIddictApplicationDescriptor value) =>
        ApplicationEditorRules.IsClientId(value.ClientId) && value.ApplicationType == ApplicationTypes.Web &&
        value.ClientType == ClientTypes.Confidential && value.ConsentType == ConsentTypes.Explicit &&
        !string.IsNullOrEmpty(value.ClientSecret) && value.JsonWebKeySet is null && value.Permissions.SetEquals([Permissions.Endpoints.Introspection]) &&
        value.Requirements.Count == 0 && value.RedirectUris.Count == 0 && value.PostLogoutRedirectUris.Count == 0 && value.Settings.Count == 0;
}
