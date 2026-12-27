using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Validate a cookie-only BFF read against the actual seeded identifiers without copying a bearer to the client.</summary>
internal sealed class CapacityCatalogue
{
    internal const string Path = ApplicationHttpFixture.Collection + "?search=" + CapacityApplications.Prefix;
    private const string Json = "application/json";
    private const int Size = ApplicationListQuery.DefaultSize;
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private readonly HttpClient[] clients;
    private readonly ApplicationSummary[] expected;

    /// <summary>Retain only projected fixture metadata and the two cookie clients owned by the caller.</summary>
    private CapacityCatalogue(HttpClient primary, HttpClient peer, ApplicationSummary[] expected)
    {
        clients = [primary, peer];
        this.expected = expected;
    }

    /// <summary>Read the committed ID mapping outside the timed path and establish an independent ordinal page oracle.</summary>
    internal static async Task<CapacityCatalogue> LoadAsync(IServiceProvider runtime, HttpClient primary, HttpClient peer, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rows = await db.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking()
            .Where(row => row.ClientId!.StartsWith(CapacityApplications.Prefix))
            .Select(row => new { row.ClientId, row.Id }).ToDictionaryAsync(row => row.ClientId!, token);
        Assert.True(rows.Count > Size);
        var expected = Enumerable.Range(1, Size).Select(CapacityApplications.ClientId)
            .Select(client => new ApplicationSummary(rows[client].Id!, client, client, OpenIddictConstants.ClientTypes.Public)).ToArray();
        return new(primary, peer, expected);
    }

    /// <summary>Read one bounded response and keep only a fixed outcome. A data mismatch blocks security acceptance.</summary>
    internal async Task<CapacityOutcome> ReadAsync(CapacityOffer offer, CancellationToken token)
    {
        using var response = await clients[offer.Node].GetAsync(Path, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => CapacityOutcome.Throttled,
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable => CapacityOutcome.Denied,
                _ => CapacityOutcome.Fault
            };
        }
        if (response.Headers.CacheControl?.NoStore != true || response.Content.Headers.ContentType?.MediaType != Json)
        {
            return CapacityOutcome.SecurityFailure;
        }
        try
        {
            await response.Content.LoadIntoBufferAsync(ApplicationProjection.MaximumResponseBytes, token);
            var page = JsonSerializer.Deserialize<ApplicationPage>(await response.Content.ReadAsByteArrayAsync(token), Strict);
            return page is { Page: 1, PageSize: Size, HasNextPage: true } && page.ExpiresAt > DateTimeOffset.UtcNow &&
                page.Items.SequenceEqual(expected) ? CapacityOutcome.Success : CapacityOutcome.SecurityFailure;
        }
        catch (JsonException)
        {
            return CapacityOutcome.Malformed;
        }
    }
}
