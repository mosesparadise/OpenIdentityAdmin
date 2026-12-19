using System.Net;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditForwarding;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Validate the restricted transport contract independently of the test receiver.</summary>
public sealed class AuditForwardingTests
{
    private const string Tag = "\"digest\"", Header = "ETag", Defer = "Retry-After", Delay = "60";
    private const string Known = "abc", EventId = "11111111-1111-1111-1111-111111111111";
    private const string ExpectedTag = "\"BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD\"";
    private const string ExpectedPath = "v1/audit/Platform/8266EDC6281BB125D92EE4B539CCA1325726BD1E57F44F45080FC4EC15DAC6D5";
    private const int Maximum = 8192;

    /// <summary>Freeze the independent event address and SHA-256 vector. Reject empty and oversized documents.</summary>
    [Fact]
    public void Given_StagingLimits_When_Collecting_Then_OnlyBoundedCanonicalBytesAreAddressable()
    {
        var dispatch = new AuditDispatch { Journal = AuditJournal.Platform, EventId = Guid.Parse(EventId) };
        var item = ForwardDocument.Stage(dispatch, Encoding.ASCII.GetBytes(Known));
        Assert.NotNull(item);
        Assert.Equal(ExpectedTag, item.Tag);
        Assert.Equal(ExpectedPath, item.Path);
        Assert.Null(ForwardDocument.Stage(dispatch, []));
        Assert.NotNull(ForwardDocument.Stage(dispatch, new byte[Maximum]));
        Assert.Null(ForwardDocument.Stage(dispatch, new byte[Maximum + 1]));
    }

    /// <summary>Matching tags cannot turn unrelated statuses into successful custody or authorize a retry.</summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, false, (int)ReceiptState.Confirmed)]
    [InlineData(HttpStatusCode.NoContent, true, (int)ReceiptState.Confirmed)]
    [InlineData(HttpStatusCode.OK, true, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.NoContent, false, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.Accepted, true, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, false, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, true, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.NotFound, false, (int)ReceiptState.Missing)]
    [InlineData(HttpStatusCode.NotFound, true, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.TemporaryRedirect, true, (int)ReceiptState.Rejected)]
    [InlineData(HttpStatusCode.Conflict, true, (int)ReceiptState.Conflict)]
    [InlineData(HttpStatusCode.BadGateway, true, (int)ReceiptState.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, true, (int)ReceiptState.Deferred)]
    public void Given_ReceiptStatus_When_Matched_Then_OnlyTheExpectedOperationIsConfirmed(HttpStatusCode status, bool publish, int expected)
    {
        using var response = new HttpResponseMessage(status);
        response.Headers.Add(Header, Tag);
        Assert.Equal((ReceiptState)expected, ReceiptClient.Classify(response, publish, Tag));
    }

    /// <summary>Require one unambiguous strong response validator. Reject weak, missing and repeated tags.</summary>
    [Fact]
    public void Given_AmbiguousValidator_When_Probing_Then_CustodyRemainsUnconfirmed()
    {
        const string Weak = "W/" + Tag;
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        Assert.Equal(ReceiptState.Rejected, ReceiptClient.Classify(response, false, Tag));
        Assert.True(response.Headers.TryAddWithoutValidation(Header, Weak));
        Assert.Equal(ReceiptState.Conflict, ReceiptClient.Classify(response, false, Tag));
        response.Headers.Clear();
        Assert.True(response.Headers.TryAddWithoutValidation(Header, new[] { Tag, Tag }));
        Assert.Equal(ReceiptState.Rejected, ReceiptClient.Classify(response, false, Tag));
    }

    /// <summary>Respect receiver backpressure even if an untrusted delay value cannot be parsed.</summary>
    [Fact]
    public void Given_ReceiverDelay_When_Unavailable_Then_NoImmediateReplayIsPermitted()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        Assert.Equal(ReceiptState.Unavailable, ReceiptClient.Classify(response, true, Tag));
        response.Headers.Add(Defer, Delay);
        Assert.Equal(ReceiptState.Deferred, ReceiptClient.Classify(response, true, Tag));
        response.Headers.Clear();
        Assert.True(response.Headers.TryAddWithoutValidation(Defer, Known));
        Assert.Equal(ReceiptState.Deferred, ReceiptClient.Classify(response, true, Tag));
    }
}
