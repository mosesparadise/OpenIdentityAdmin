using IdentityPlatform.ServiceDefaults;
using IdentityPlatform.Worker.Features.ApplicationGrants;
using IdentityPlatform.Worker.Features.Catalogue;
using IdentityPlatform.Worker.Features.Recovery;
using IdentityPlatform.Worker.Features.Storage;
using IdentityPlatform.Worker.Features.Users;

namespace IdentityPlatform.Worker.Features;

internal static class Setup
{
    /// <summary>Composes provider storage before the bounded durable grant processor without issuer-only key services.</summary>
    internal static WebApplicationBuilder AddFeatures(this WebApplicationBuilder builder) => builder.AddStorage().AddGrantProcessing().AddCatalogueProcessing().AddAccountDeletionProcessing().AddRecoveryMail();

    /// <summary>Exposes the shared liveness and provider readiness endpoints for the ordinary Worker host.</summary>
    internal static WebApplication MapFeaturesEndpoints(this WebApplication app) => app.MapPlatformHealthEndpoints();
}
