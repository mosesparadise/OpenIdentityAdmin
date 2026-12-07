using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinaryRecovery;

/// <summary>Registers the purpose-bound native token provider and single-use owner action only for the enabled issuer.</summary>
internal static class Setup
{
    /// <summary>Leaves existing administrator authenticator providers and protection configuration intact.</summary>
    internal static IServiceCollection AddOrdinaryRecovery(this IServiceCollection services)
    {
        services.AddIdentityCore<PlatformUser>(options =>
        {
            options.Tokens.PasswordResetTokenProvider = RecoveryTokenProvider.Name;
            options.Tokens.EmailConfirmationTokenProvider = RecoveryTokenProvider.Name;
        }).AddTokenProvider<RecoveryTokenProvider>(RecoveryTokenProvider.Name);
        services.AddScoped<UserProfileManager>();
        services.AddScoped<RecoveryRedemption>();
        services.AddScoped<OwnerVerification>();
        return services;
    }
}
