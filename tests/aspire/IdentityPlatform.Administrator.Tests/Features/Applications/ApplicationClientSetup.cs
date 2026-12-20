using IdentityPlatform.Admin.Bff.Features.Access;
using IdentityPlatform.Admin.Bff.Features.ApplicationGrants;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Audit;
using IdentityPlatform.Admin.Bff.Features.Catalogue;
using IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;
using IdentityPlatform.Admin.Bff.Features.KeyInventory;
using IdentityPlatform.Admin.Bff.Features.Documentation;
using IdentityPlatform.Admin.Bff.Features.Roles;
using IdentityPlatform.Admin.Bff.Features.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using BffContracts = IdentityPlatform.Admin.Bff.Features.ApiContracts.Setup;
using BffDocumentation = IdentityPlatform.Admin.Bff.Features.Documentation.Setup;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Adds only the explicitly selected real proxy to the existing HTTPS BFF fixture.</summary>
internal static class ApplicationClientSetup
{
    private const string TitleSetting = "ApiContracts:Metadata:Title";
    private const string DescriptionSetting = "ApiContracts:Metadata:Description";
    private const string Title = "Application BFF test";
    private const string Description = "Actual protected application proxy.";

    private static readonly Dictionary<string, string?> ViewerSettings = new()
    {
        ["Documentation:Viewer:PageTitle"] = "IdentityPlatform API reference",
        ["Documentation:Viewer:BrowserDocumentLabel"] = "Browser BFF v1",
        ["Documentation:Viewer:AdminDocumentLabel"] = "Downstream Admin API v1"
    };

    /// <summary>Supplies finite native metadata and a fixed trusted API destination without changing ordinary browser-session fixtures.</summary>
    internal static void Configure(IWebHostBuilder web, Uri? api, bool protectedDocuments = false)
    {
        if (api is null)
        {
            return;
        }
        web.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [TitleSetting] = Title,
            [DescriptionSetting] = Description
        }));
        if (protectedDocuments)
        {
            web.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(ViewerSettings));
            web.ConfigureServices((context, services) => BffDocumentation.AddDocumentation(services, context.Configuration));
        }
        web.ConfigureServices((context, services) =>
        {
            BffContracts.AddApiContracts(services, context.Configuration);
            services.AddApplicationProxy(api);
        });
    }

    /// <summary>Uses explicit routing after native browser middleware, preserving the existing generic-host authentication boundary.</summary>
    internal static void Use(IApplicationBuilder app, Uri? api, bool protectedDocuments = false)
    {
        if (api is null)
        {
            return;
        }
        if (protectedDocuments)
        {
            app.UseProtectedDocumentation();
        }
        app.UseRouting();
        app.UseEndpoints(routes => routes.MapApplicationProxy().MapGrantProxy().MapCatalogueProxy().MapUsersProxy().MapRolesProxy().MapAccessProxy().MapAuditProxy().MapConfigurationHealthProxy().MapKeyInventoryProxy());
    }
}
