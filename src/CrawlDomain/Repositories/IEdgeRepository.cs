using CrawlDomain.Models;

namespace CrawlDomain.Repositories;

/// <summary>Persistence operations for link <see cref="Edge"/>s between pages.</summary>
public interface IEdgeRepository
{
    /// <summary>
    /// Inserts the edge, or no-ops if one already exists for
    /// <c>(JobId, ParentPageId, ChildUrl)</c>. Idempotent (MSSQL <c>MERGE</c> on the unique key).
    /// </summary>
    Task UpsertAsync(Edge edge, CancellationToken ct = default);

    /// <summary>Returns all edges for a job (used to assemble the page tree).</summary>
    Task<IReadOnlyList<Edge>> GetByJobAsync(Guid jobId, CancellationToken ct = default);
}
