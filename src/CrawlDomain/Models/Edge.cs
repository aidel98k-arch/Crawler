namespace CrawlDomain.Models;

/// <summary>
/// A directed link from a crawled page (<see cref="ParentPageId"/>) to a child URL.
/// Maps to the <c>edges</c> table. <c>(JobId, ParentPageId, ChildUrl)</c> is unique —
/// the idempotency key for edge upserts.
/// </summary>
public sealed class Edge
{
    public Guid EdgeId { get; set; }

    public Guid JobId { get; set; }

    public Guid ParentPageId { get; set; }

    public string ChildUrl { get; set; } = string.Empty;
}
