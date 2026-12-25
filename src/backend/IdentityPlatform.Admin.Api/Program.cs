using IdentityPlatform.Admin.Api.Composition;
using IdentityPlatform.Core.Features.Configuration;
using IdentityPlatform.ServiceDefaults.Features.TrustedProxy;

try
{
    using var host = HostSetup.Create(args).Build();
    await host.RunAsync();
    return 0;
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
catch (LocalDemoConfigurationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 2;
}
