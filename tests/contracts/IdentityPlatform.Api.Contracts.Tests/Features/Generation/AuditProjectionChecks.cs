using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Audit;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks the runtime cookie projection against malformed upstream responses for the advertised audit operation.</summary>
internal static class AuditProjectionChecks
{
    private const int Days = 7, Wide = 31, Size = 25, ReferenceLength = 64;
    private const string Created = "UserCreated", Accepted = "Accepted", Visitor = "Visitor", Registration = "Registration";
    private const string Raw = "private-selector", Marker = "X";
    private const string Id = "7bb441fa-d64b-407e-80a9-ff245db63c24";

    /// <summary>Reject an expanded implicit window, private selectors, hidden IDs, unexpected labels and invalid continuations.</summary>
    internal static void Require()
    {
        var query = AuditQuery.Parse([])!;
        var start = DateTimeOffset.UnixEpoch.AddDays(Days);
        var entry = new AuditEntry(start, Created, Accepted, Visitor, null, Registration, null, new string('A', ReferenceLength), null);
        var page = new AuditPage([entry], start, start.AddDays(Days), Size, null, start.AddDays(Days));
        Assert.Equal(entry, Assert.Single(Parse(page, query).Items));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Until = start.AddDays(Wide) }, query));
        Assert.Throws<InvalidDataException>(() => Parse(page with { NextCursor = Marker }, query));
        foreach (var invalid in new[] { entry with { ActorId = Id }, entry with { TargetId = Id }, entry with { Action = Raw },
            entry with { Correlation = Id }, entry with { RelatedCorrelation = Raw }, entry with { OccurredAt = page.Until } })
        {
            Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [invalid] }, query));
        }
    }

    /// <summary>Use the same strict transport as an authenticated upstream read.</summary>
    private static AuditPage Parse(AuditPage page, AuditQuery query) =>
        AuditTransport.Parse(JsonSerializer.SerializeToUtf8Bytes(page, ApplicationJson.Options), query);
}
