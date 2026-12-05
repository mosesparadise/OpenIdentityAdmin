using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Roles;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Host.Tests.Features.Roles;

/// <summary>Verifies role-specific downstream projection rules before a server-held read reaches the authenticated browser.</summary>
public sealed class RoleDirectoryTransportTests
{
    private const string Search = "search", Prefix = "aud", Auditor = "Auditor", Alias = "auditor", Custom = "Audiences", Other = "Reports";
    private const string Id = "role-id", Expiry = "2030-01-01T00:00:00Z", Private = "private-claim";
    private const int DefaultSize = 25;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Retains valid custom and reserved names while rejecting ambiguous classifications, unrelated names and malformed records.</summary>
    [Fact]
    public void Given_UpstreamRoleRows_When_A_BrowserPageIsProjected_Then_OnlyMatchingCompleteClassifiedRecordsAreRetained()
    {
        var query = ApplicationListQuery.Parse(new Dictionary<string, string[]> { [Search] = [Prefix] })!;
        var reserved = new
        {
            id = Id,
            name = Auditor,
            reserved = true
        };
        var custom = reserved with
        {
            name = Custom,
            reserved = false
        };
        Assert.True(Assert.Single(RoleDirectoryTransport.Parse(Page(reserved), query).Items).Reserved);
        Assert.False(Assert.Single(RoleDirectoryTransport.Parse(Page(custom), query).Items).Reserved);
        foreach (var row in new[] { reserved with { reserved = false }, custom with { reserved = true }, custom with { name = Alias }, custom with { name = Other } })
        {
            Assert.Throws<InvalidDataException>(() => RoleDirectoryTransport.Parse(Page(row), query));
        }
        Assert.Throws<InvalidDataException>(() => RoleDirectoryTransport.Parse(Page(reserved, reserved), query));
        Assert.ThrowsAny<JsonException>(() => RoleDirectoryTransport.Parse(Page(new { reserved.id, reserved.name, reserved.reserved, claim = Private }), query));
    }

    /// <summary>Builds independently shaped wire data with the expected paging envelope.</summary>
    private static byte[] Page(params object[] items) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            items,
            page = 1,
            pageSize = DefaultSize,
            hasMore = false,
            expiresAt = Expiry
        }, Json);
}
