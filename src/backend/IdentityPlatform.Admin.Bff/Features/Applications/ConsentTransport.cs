using System.Net;
using System.Net.Http.Headers;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Sends exactly one fixed consent policy request and validates the bounded policy response before browser publication.</summary>
internal static class ConsentTransport
{
    private const string Separator = "/";
    private const string Bearer = "Bearer";
    private const string JsonType = "application/json";
    private const string IfMatch = "If-Match";
    private const int RevisionStart = 66;

    /// <summary>Retains only the server credential, canonical precondition and validated bytes; no redirects, cookies or mutation retries are introduced.</summary>
    internal static async Task<ConsentResult> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access,
        string id, ApplicationMutationRequest? mutation, bool accessPolicy, CancellationToken token)
    {
        using var request = new HttpRequestMessage(mutation?.Method ?? HttpMethod.Get,
            new Uri(target.AbsoluteUri + Separator + Uri.EscapeDataString(id) + (accessPolicy ? ConsentRules.AccessSuffix : ConsentRules.Suffix)));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        if (mutation is not null)
        {
            if (mutation.Action is not (ApplicationProxyAction.ReviewConsent or ApplicationProxyAction.ChangeConsent) || mutation.Id != id)
            {
                throw new InvalidDataException();
            }
            request.Headers.TryAddWithoutValidation(IfMatch, mutation.Version);
            request.Content = new ReadOnlyMemoryContent(mutation.Body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonType);
        }
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or
            HttpStatusCode.Conflict || mutation is not null && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            return new((int)response.StatusCode, null, null);
        }
        return await ParseAsync(response, id, mutation, accessPolicy, token);
    }

    /// <summary>Rejects malformed framing, foreign resource tags, account substitution and anything other than the exact successor version.</summary>
    private static async Task<ConsentResult> ParseAsync(HttpResponseMessage response, string id, ApplicationMutationRequest? mutation, bool accessPolicy, CancellationToken token)
    {
        var tag = response.Headers.ETag?.ToString();
        if (response.StatusCode != HttpStatusCode.OK || response.Headers.Location is not null || !ApplicationVersion.IsCanonical(tag) ||
            response.Content.Headers.ContentType?.MediaType != JsonType || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        if (response.Content.Headers.ContentLength is { } length && bytes.Length != length)
        {
            throw new InvalidDataException();
        }
        var output = ApplicationJson.Parse<ConsentReview>(bytes);
        if (!accessPolicy && output.Mode == ConsentRules.Offline || !Valid(output, id, mutation, tag!))
        {
            throw new InvalidDataException();
        }
        return new(StatusCodes.Status200OK, output, tag);
    }

    /// <summary>Bind the response to this exact application, requested population and both aggregate versions.</summary>
    private static bool Valid(ConsentReview output, string id, ApplicationMutationRequest? request, string tag)
    {
        var details = output.Application;
        if (details is null || details.Id != id || !ApplicationProxyResult.Valid(details) || details.ExpiresAt != output.ExpiresAt ||
            details.Profile is not (ApplicationEditorRules.Profile or ApplicationEditorRules.WebKeyProfile) ||
            !CatalogueRules.IsAssignment(output.AdditionalScopes) || !ConsentRules.Population(output.Mode, output.Subjects) ||
            !ApplicationVersion.Matches(tag, id, Revision(tag)) || !ApplicationVersion.IsCanonical(output.PolicyVersion) ||
            !ApplicationVersion.Matches(output.PolicyVersion, id, Revision(output.PolicyVersion)))
        {
            return false;
        }
        if (request?.Consent is { Confirmed: false } preview)
        {
            return request.Version == tag && preview.PolicyVersion == output.PolicyVersion && preview.Mode == output.ProposedMode &&
                output.ResolvedSubjects is not null && preview.Subjects.SequenceEqual(output.ResolvedSubjects, StringComparer.Ordinal) &&
                ConsentRules.Valid(preview with
                {
                    Confirmed = true,
                    Review = output.Review
                }, true);
        }
        return output.Review == string.Empty && output.ProposedMode == string.Empty && output.ResolvedSubjects is { Length: 0 } &&
            (request is null || request.Consent is { Confirmed: true } change && output.Current && output.Mode == change.Mode &&
            output.Subjects.SequenceEqual(change.Subjects, StringComparer.Ordinal) &&
            ApplicationVersion.Matches(request.Version, id, Revision(tag) - 1) &&
            ApplicationVersion.Matches(change.PolicyVersion, id, Revision(output.PolicyVersion) - 1));
    }

    /// <summary>Read only the suffix of an already validated strong tag.</summary>
    private static long Revision(string tag) =>
        long.Parse(tag.AsSpan(RevisionStart, tag.Length - RevisionStart - 1), System.Globalization.CultureInfo.InvariantCulture);
}

internal sealed record ConsentResult(int Status, ConsentReview? Output, string? Version);
