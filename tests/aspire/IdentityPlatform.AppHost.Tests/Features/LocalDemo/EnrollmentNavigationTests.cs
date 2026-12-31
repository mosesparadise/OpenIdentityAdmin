using IdentityPlatform.Administrator.Tests.Features.Browser;

namespace IdentityPlatform.AppHost.Tests.Features.LocalDemo;

/// <summary>Exercises the same enrollment timeout boundary used by the account browser suite.</summary>
public sealed class EnrollmentNavigationTests
{
    private const string Canary = "synthetic-private-navigation";
    private const string AtTarget = "Enrollment security navigation timed out with the target URL current.";
    private const string Unknown = "Enrollment security navigation timed out with location unavailable.";
    private const string Away = "Enrollment security navigation timed out without the target URL current.";

    /// <summary>Only a timeout samples location. Neither timeout path may retry or retain private details.</summary>
    [Fact, Trait("Category", "Harness")]
    public async Task Given_PrivateTimeout_When_EnrollmentNavigationExpires_Then_OnlyTheTargetMatchIsReported()
    {
        foreach (var current in new[] { false, true })
        {
            var calls = 0;
            var probes = 0;
            var failure = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(() => EnrollmentNavigation.RequireAsync(
                () =>
                {
                    calls++;
                    return Task.FromException(new TimeoutException(Canary));
                }, () =>
                {
                    probes++;
                    return current;
                }));
            Assert.Equal(1, probes);
            Assert.Equal(1, calls);
            Assert.Equal(current ? AtTarget : Away, failure.Message);
            Assert.Null(failure.InnerException);
            Assert.DoesNotContain(Canary, failure.ToString(), StringComparison.Ordinal);
        }

        var unavailable = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(() => EnrollmentNavigation.RequireAsync(
            () => Task.FromException(new TimeoutException(Canary)), () => throw new InvalidOperationException(Canary)));
        Assert.Equal(Unknown, unavailable.Message);
        Assert.Null(unavailable.InnerException);
        Assert.DoesNotContain(Canary, unavailable.ToString(), StringComparison.Ordinal);

        await EnrollmentNavigation.RequireAsync(() => Task.CompletedTask, () => throw new InvalidOperationException());
        var cancellation = new OperationCanceledException();
        var observed = await Assert.ThrowsAsync<OperationCanceledException>(() => EnrollmentNavigation.RequireAsync(
            () => Task.FromException(cancellation), () => throw new InvalidOperationException()));
        Assert.Same(cancellation, observed);
    }
}
