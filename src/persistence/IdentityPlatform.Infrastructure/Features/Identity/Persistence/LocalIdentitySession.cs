namespace IdentityPlatform.Infrastructure.Features.Identity.Persistence;

/// <summary>Records a revocable issuer-local login for one exact subject and credential generation with a fixed expiry.</summary>
/// <example><code>var active = database.Set&lt;LocalIdentitySession&gt;().Where(row =&gt; row.UserId == subjectId &amp;&amp; !row.Revoked &amp;&amp; row.ExpiresAt &gt; now);</code></example>
public sealed class LocalIdentitySession
{
    public required string Id
    {
        get; set;
    }
    public required string UserId
    {
        get; set;
    }
    public required string SecurityStamp
    {
        get; set;
    }
    public long AuthenticatedAt
    {
        get; set;
    }
    public long ExpiresAt
    {
        get; set;
    }
    /// <summary>UTC Unix seconds when the ordinary session ended early, used with its original expiry for retention.</summary>
    public long? EndedAt
    {
        get; set;
    }
    public bool Revoked
    {
        get; set;
    }
}
