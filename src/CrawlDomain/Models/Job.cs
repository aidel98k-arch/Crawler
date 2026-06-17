namespace CrawlDomain.Models;

/// <summary>
/// A crawl job: one submitted URL crawled up to <see cref="MaxDepth"/>.
/// Plain POCO — no EF attributes; the database mapping lives in CrawlInfrastructure
/// so this domain library stays infrastructure-agnostic. Maps to the <c>jobs</c> table.
/// </summary>
public sealed class Job
{
    public Guid JobId { get; set; }

    public string Url { get; set; } = string.Empty;

    public int MaxDepth { get; set; } = 2;

    public JobStatus Status { get; set; } = JobStatus.Pending;

    public DateTime CreatedAt { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? FailureReason { get; set; }
}
