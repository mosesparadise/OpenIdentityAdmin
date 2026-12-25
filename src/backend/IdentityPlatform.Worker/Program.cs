using IdentityPlatform.ServiceDefaults.Features.TrustedProxy;
using IdentityPlatform.Worker.Composition;

var builder = WebApplication.CreateBuilder(args);
try
{
    builder.AddConfigurations().ConfigureServices();
}
catch (TrustedProxyConfigurationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return TrustedProxyConfigurationException.ExitCode;
}
catch (ArgumentException)
{
    Console.Error.WriteLine("Invalid database configuration. Set Database:Provider and the required connection string.");
    return 2;
}

var app = builder.Build().ConfigureApplication();
await app.RunAsync();
return 0;
