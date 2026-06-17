using CrawlDomain.Models;

namespace CrawlDomain.Repositories;

/// <summary>Persistence operations for crawled <see cref="Page"/>s.</summary>
public interface IPageRepository
{
    /// <summary>
    /// Inserts the page, or updates it if one already exists for <c>(JobId, Url)</c>.
    /// Idempotent (implemented via MSSQL <c>MERGE</c> on the unique key).
    /// Returns the <c>page_id</c> of the inserted-or-existing row.
    /// </summary>
    Task<Guid> UpsertAsync(Page page, CancellationToken ct = default);

    /// <summary>Returns all pages for a job (used to assemble the page tree).</summary>
    Task<IReadOnlyList<Page>> GetByJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Returns how many pages have been crawled for a job (the job summary's <c>pagesCrawled</c>).</summary>
    Task<int> CountByJobAsync(Guid jobId, CancellationToken ct = default);
}
