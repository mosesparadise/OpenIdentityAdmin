using System.Net;
using System.Text;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Roles;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Host.Tests.Features.Roles;

/// <summary>Checks the actual BFF preparation transport before it can publish an issuer confirmation link.</summary>
public sealed class RolePermissionTransportTests
{
    private const string Origin = "https://management.example.test", Subject = "role-id", Permission = "audit.read", Credential = "synthetic-test";
    private const string Handle = "0123456789abcdef0123456789abcdef", Json = "application/json", ETag = "ETag", Location = "Location";
    private const string Tag = "\"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\"";
    private const string Receipt = "{\"handle\":\"" + Handle + "\",\"expiresAt\":\"2030-01-01T00:00:00Z\"}";

    /// <summary>Accepts a plain pending receipt and rejects either an upstream navigation destination or a version pretending the change committed.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(ETag)]
    [InlineData(Location)]
    public async Task Given_AConditionalPreparation_When_TheApiReturnsPending_Then_OnlyThePlainReceiptCanReachTheBrowser(string? header)
    {
        using var client = new HttpClient(new PendingResponse(header));
        var now = DateTimeOffset.UtcNow;
        var source = BrowserAccessCredential.Capture(Credential, now.AddMinutes(1), now)!;
        var request = new RolePermissionRequest(Subject, new RolePermissionChange(Permission, false), Tag);
        var send = RolePermissionTransport.SendAsync(client, new Uri(Origin), source, request, TestContext.Current.CancellationToken);
        if (header is not null)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => send);
            return;
        }
        var result = await send;
        Assert.Equal(Handle, result.Pending!.Handle);
        Assert.Null(result.Version);
        Assert.Null(result.Review);
    }

    private sealed class PendingResponse(string? header) : HttpMessageHandler
    {
        /// <summary>Returns the same 202 payload on the reviewed PUT with only the selected response header varied.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal(Tag, Assert.Single(request.Headers.IfMatch).ToString());
            var response = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(Receipt, Encoding.UTF8, Json) };
            if (header is not null)
            {
                response.Headers.Add(header, header == ETag ? Tag : Origin);
            }
            return Task.FromResult(response);
        }
    }
}
