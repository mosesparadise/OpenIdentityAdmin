namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Classifies the final enrollment navigation without retaining URLs or browser exception details.</summary>
internal static class EnrollmentNavigation
{
    private const string AtTarget = "Enrollment security navigation timed out with the target URL current.";
    private const string Unknown = "Enrollment security navigation timed out with location unavailable.";
    private const string Away = "Enrollment security navigation timed out without the target URL current.";

    /// <summary>Keep the original wait and deadline. Sample only the current URL match when the wait expires.</summary>
    internal static async Task RequireAsync(Func<Task> wait, Func<bool> matchesTarget)
    {
        try
        {
            await wait();
        }
        catch (TimeoutException)
        {
            bool current;
            try
            {
                current = matchesTarget();
            }
            catch (Exception)
            {
                // A failed diagnostic must never expose private page information.
                throw new Xunit.Sdk.XunitException(Unknown);
            }

            throw new Xunit.Sdk.XunitException(current ? AtTarget : Away);
        }
    }
}
