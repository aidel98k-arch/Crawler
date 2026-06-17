namespace CrawlDomain.Models;

/// <summary>
/// A single page discovered and crawled within a job. Maps to the <c>pages</c> table.
/// <c>(JobId, Url)</c> is unique — it is the idempotency key for page upserts.
/// </summary>
public sealed class Page
{
    public Guid PageId { get; set; }

    public Guid JobId { get; set; }

    public string Url { get; set; } = string.Empty;

    /// <summary>Fraction of this page's valid links that point within the job's starting domain (0–1).</summary>
    public double DomainLinkRatio { get; set; }

    public DateTime CrawledAt { get; set; }
}
