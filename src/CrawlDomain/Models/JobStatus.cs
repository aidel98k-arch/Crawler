namespace CrawlDomain.Models;

/// <summary>
/// Lifecycle states of a crawl job. Persisted as its string name in the
/// <c>status</c> column (NVARCHAR(20)) so the database stays human-readable.
/// </summary>
public enum JobStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Canceled,
}
