using System.Net;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Users;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using static IdentityPlatform.Host.Tests.Features.Users.UserDeletionProbe;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Checks exact deletion framing, strong versions and bounded subject-owned responses on the actual BFF transport.</summary>
public sealed class UserDeletionProxyTests
{
    private const string Body = "{}", Weak = "W/", Other = "other-subject", InvalidState = "unknown", Pending = "pending";
    private const string ProofPath = "/bff/api/v1/users/deletion/antiforgery/token";
    private const string End = "}", Extra = ",\"extra\":true}", Gzip = "gzip", Future = "2030-01-01T00:00:00Z", Offset = "2030-01-01T00:00:00+01:00";

    /// <summary>Admits the four exact route shapes while requiring conditional headers and proof exclusively on mutations.</summary>
    [Fact]
    public async Task Given_DeletionRoutes_When_AdmittingCanonicalRequests_Then_OnlyTheirExactBodylessOperationsAreRetained()
    {
        using var services = Services();
        foreach (var action in Actions)
        {
            var input = await UserDeletionRequest.ReadAsync(Incoming(services, action), Id, action);
            Assert.Equal(Id, input.Id);
            Assert.Equal(action, input.Action);
            Assert.Equal(action is UserDeletionAction.Delete or UserDeletionAction.Resume ? Tag : null, input.Version);
        }
        var proof = Incoming(services, UserDeletionAction.Review);
        proof.Request.Path = ProofPath;
        proof.Features.Get<IHttpRequestFeature>()!.RawTarget = ProofPath;
        await UserDeletionRequest.ProofAsync(proof);
        proof.Request.Headers[Replay] = Job;
        Assert.Equal(StatusCodes.Status400BadRequest, (await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserDeletionRequest.ProofAsync(proof))).Status);
    }

    /// <summary>Rejects aliases, foreign authority, unsupported replay keys and every body-bearing or ambiguous proof framing before a send.</summary>
    [Fact]
    public async Task Given_InvalidDeletionRequest_When_Parsing_Then_NoDownstreamOperationCanBeConstructed()
    {
        using var services = Services();
        Action<HttpContext>[] changes =
        [
            http => http.Request.Headers.Origin = IssuerOrigin,
            http => http.Request.Headers.Authorization = Credential,
            http => http.Request.ContentType = Json,
            http => http.Request.ContentLength = 1,
            http => http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(Body)),
            http => http.Request.Headers[Replay] = Job,
            http => http.Request.Headers[HeaderNames.TransferEncoding] = Gzip,
            http => http.Request.Headers[HeaderNames.ContentEncoding] = Gzip,
            http => http.Features.Get<IHttpRequestFeature>()!.RawTarget = BrowserPath + Id,
            http => http.Request.Headers.Remove(BrowserRequestPolicy.JsonAntiforgeryHeader),
            http => http.Request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader] = new[] { Proof, Proof }
        ];
        foreach (var action in new[] { UserDeletionAction.Delete, UserDeletionAction.Resume })
        {
            foreach (var change in changes)
            {
                var http = Incoming(services, action);
                change(http);
                var error = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserDeletionRequest.ReadAsync(http, Id, action));
                Assert.Equal(StatusCodes.Status400BadRequest, error.Status);
            }
            var missing = Incoming(services, action);
            missing.Request.Headers.Remove(HeaderNames.IfMatch);
            Assert.Equal(StatusCodes.Status428PreconditionRequired, (await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserDeletionRequest.ReadAsync(missing, Id, action))).Status);
            var weak = Incoming(services, action);
            weak.Request.Headers.IfMatch = Weak + Tag;
            Assert.Equal(StatusCodes.Status412PreconditionFailed, (await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserDeletionRequest.ReadAsync(weak, Id, action))).Status);
        }
    }

    /// <summary>Uses a single send per operation and validates the independent read tag or reconstructed same-subject browser receipt.</summary>
    [Fact]
    public async Task Given_ExactDeletionResponses_When_Proxying_Then_OneSendRetainsOnlyTheReviewedSubjectAndJob()
    {
        foreach (var action in Actions)
        {
            using var handler = new Handler(action, () => Response(action));
            using var client = new HttpClient(handler);
            var result = await SendAsync(client, action);
            var bounded = result.Bound(Id, Observation);
            Assert.Equal(1, handler.Sends);
            if (action is UserDeletionAction.Delete or UserDeletionAction.Resume)
            {
                var receipt = Assert.IsType<AccountDeletionReceipt>(bounded);
                Assert.Equal(Job, receipt.JobId);
                Assert.Equal(BrowserJobPath, receipt.StatusUrl);
                Assert.Equal(Observation, receipt.ExpiresAt);
                Assert.Null(result.Version);
            }
            else
            {
                Assert.Equal(Tag, result.Version);
                Assert.True(bounded is AccountStatus or AccountDeletionStatus);
            }
        }
    }

    /// <summary>Rejects foreign or ambiguous receipt destinations, forbidden versions, wrong job identities and malformed framing without a retry.</summary>
    [Fact]
    public async Task Given_UntrustedDeletionReceipt_When_Proxying_Then_NoJobOrNavigationIsReleased()
    {
        Action<HttpResponseMessage>[] changes =
        [
            response => response.Content = Content(ReceiptJson.Replace(NativeJobPath, NativeJobPath + Other, StringComparison.Ordinal)),
            response => response.Content = Content(ReceiptJson.Replace(Job, EmptyJob, StringComparison.Ordinal)),
            response => response.Content = Content(ReceiptJson.Replace(Future, Offset, StringComparison.Ordinal)),
            response => response.Content.Headers.ContentLength = 1,
            response => response.Content.Headers.ContentEncoding.Add(Gzip),
            response => response.Headers.Remove(HeaderNames.Location),
            response => response.Headers.TryAddWithoutValidation(HeaderNames.Location, NativeJobPath),
            response => response.Headers.Location = new Uri(IssuerOrigin),
            response => response.Headers.TryAddWithoutValidation(HeaderNames.ETag, Tag),
            response => response.StatusCode = HttpStatusCode.OK
        ];
        foreach (var change in changes)
        {
            using var handler = new Handler(UserDeletionAction.Delete, () =>
            {
                var response = Response(UserDeletionAction.Delete);
                change(response);
                return response;
            });
            using var client = new HttpClient(handler);
            await Assert.ThrowsAsync<InvalidDataException>(() => SendAsync(client, UserDeletionAction.Delete));
            Assert.Equal(1, handler.Sends);
        }
        using var extra = new HttpClient(new Handler(UserDeletionAction.Resume, () => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = Content(ReceiptJson.Replace(End, Extra, StringComparison.Ordinal)),
            Headers = { Location = new Uri(NativeJobPath, UriKind.Relative) }
        }));
        await Assert.ThrowsAnyAsync<JsonException>(() => SendAsync(extra, UserDeletionAction.Resume));
    }

    /// <summary>Rejects mismatched accounts, unknown retained states and malformed read versions while preserving safe finite failures.</summary>
    [Fact]
    public async Task Given_UnrelatedDeletionObservations_When_Proxying_Then_NoProfileOrJobIsReleased()
    {
        foreach (var action in new[] { UserDeletionAction.Review, UserDeletionAction.Status })
        {
            var body = action == UserDeletionAction.Review ? ReviewJson : StatusJson;
            Action<HttpResponseMessage>[] changes =
            [
                response => response.Content = Content(body.Replace(Id, Other, StringComparison.Ordinal)),
                response => response.Content = Content(body.Replace(Future, Offset, StringComparison.Ordinal)),
                response => response.Headers.Remove(HeaderNames.ETag),
                response => response.Headers.TryAddWithoutValidation(HeaderNames.ETag, Tag),
                response => response.Headers.Location = new Uri(IssuerOrigin),
                response => response.StatusCode = HttpStatusCode.Accepted
            ];
            foreach (var change in changes)
            {
                using var client = new HttpClient(new Handler(action, () =>
                {
                    var response = Response(action);
                    change(response);
                    return response;
                }));
                await Assert.ThrowsAsync<InvalidDataException>(() => SendAsync(client, action));
            }
        }
        using var unknown = new HttpClient(new Handler(UserDeletionAction.Status, () =>
        {
            var response = Response(UserDeletionAction.Status);
            response.Content = Content(StatusJson.Replace(Pending, InvalidState, StringComparison.Ordinal));
            return response;
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => SendAsync(unknown, UserDeletionAction.Status));
        using var denied = new HttpClient(new Handler(UserDeletionAction.Status, () => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = Content(StatusJson) }));
        Assert.Equal(StatusCodes.Status403Forbidden, (await Assert.ThrowsAsync<ApplicationProxyRejected>(() => SendAsync(denied, UserDeletionAction.Status))).Status);
    }
}
