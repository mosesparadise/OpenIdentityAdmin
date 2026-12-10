using System.Collections.Concurrent;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Issuer.Tests.Fixtures;

/// <summary>Waits after native user validation and before either independent store owns the creation gate.</summary>
public sealed class BootstrapCreationBarrier(CancellationToken deadline) : IUserValidator<PlatformUser>
{
    private const int Creators = 2;
    private readonly ConcurrentDictionary<UserManager<PlatformUser>, byte> managers = new(ReferenceEqualityComparer.Instance);
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource firstArrival = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int Arrivals => managers.Count;
    public Task FirstArrival => firstArrival.Task;

    /// <summary>Releases both validated creators together, so the native store can commit one and reject its competitor.</summary>
    public async Task<IdentityResult> ValidateAsync(UserManager<PlatformUser> manager, PlatformUser user)
    {
        if (managers.TryAdd(manager, 0))
        {
            firstArrival.TrySetResult();
            if (managers.Count == Creators)
            {
                ready.TrySetResult();
            }
            await ready.Task.WaitAsync(deadline);
        }
        return IdentityResult.Success;
    }
}
