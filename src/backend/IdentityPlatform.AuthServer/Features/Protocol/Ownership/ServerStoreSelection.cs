using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Pilot;
using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Ownership;

/// <summary>Chooses immutable scope storage after native extraction and before validation can resolve its first manager.</summary>
internal sealed class ServerStoreSelection(ProtocolStorageSelection selection, ProtocolProfiles? profiles = null, ProtocolHostRequest? host = null)
    : IOpenIddictServerHandler<OpenIddictServerEvents.ProcessRequestContext>
{
    internal const int AfterExtraction = 500;

    /// <summary>Only an exact extracted pilot client on its approved protocol endpoints may select the explicit legacy mode.</summary>
    public ValueTask HandleAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        if (context.EndpointType == OpenIddictServerEndpointType.Unknown)
        {
            return ValueTask.CompletedTask;
        }
        var pilotEndpoint = context.EndpointType is OpenIddictServerEndpointType.Authorization or OpenIddictServerEndpointType.Token;
        var client = (JsonElement)context.Transaction.Request?.GetParameter(OpenIddictConstants.Parameters.ClientId);
        var pilot = pilotEndpoint && client.ValueKind == JsonValueKind.String &&
            string.Equals(client.GetString(), PilotProfile.ClientId, StringComparison.Ordinal);
        if (profiles is not null)
        {
            if (profiles.Pilot && pilot && host?.IsPilot == true)
            {
                host.RequirePilotExtraction(context);
                selection.Require(ProtocolStorageMode.LegacyPilot);
                return ValueTask.CompletedTask;
            }
            selection.Select(ProtocolStorageMode.Owned);
            if (context.EndpointType is not (OpenIddictServerEndpointType.Configuration or OpenIddictServerEndpointType.JsonWebKeySet) &&
                !(profiles.Managed && (context.EndpointType is OpenIddictServerEndpointType.Introspection or OpenIddictServerEndpointType.Revocation or OpenIddictServerEndpointType.UserInfo || context.EndpointType == OpenIddictServerEndpointType.Authorization && client.ValueKind == JsonValueKind.String && ManagedDemand.Candidate(client.GetString()) ||
                    ManagedPushTransport.Candidate(context) && client.ValueKind == JsonValueKind.String && ManagedDemand.Candidate(client.GetString()) ||
                    ManagedTokenTransport.Candidate(context) || client.ValueKind == JsonValueKind.String && (NativeTokenTransport.Matches(context.Transaction, client.GetString()) || ManagedAssertionTransport.Matches(context.Transaction, client.GetString())))) &&
                (profiles.Administrator is null || client.ValueKind != JsonValueKind.String || client.GetString() != AdministratorProtocolIdentity.ClientId))
            {
                context.Reject(OpenIddictConstants.Errors.InvalidClient);
            }
        }
        else
        {
            selection.Select(pilot ? ProtocolStorageMode.LegacyPilot : ProtocolStorageMode.Owned);
        }
        return ValueTask.CompletedTask;
    }
}
