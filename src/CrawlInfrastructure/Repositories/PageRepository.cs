using System.Data;
using CrawlDomain.Models;
using CrawlDomain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CrawlInfrastructure.Repositories;

/// <summary>
/// <see cref="IPageRepository"/> backed by EF Core for reads and a MSSQL <c>MERGE</c>
/// for the idempotent upsert (matched on the <c>(job_id, url)</c> unique key).
/// </summary>
internal sealed class PageRepository : IPageRepository
{
    private readonly CrawlDbContext _db;

    public PageRepository(CrawlDbContext db) => _db = db;

    // HOLDLOCK makes the MERGE atomic under concurrency (the standard upsert pattern):
    // it serializes the existence check + insert so two callers can't both insert.
    // OUTPUT returns page_id for both the matched (update) and not-matched (insert) branch.
    private const string MergeSql = """
        MERGE INTO pages WITH (HOLDLOCK) AS target
        USING (SELECT @JobId AS job_id, @Url AS url) AS source
            ON target.job_id = source.job_id AND target.url = source.url
        WHEN MATCHED THEN
            UPDATE SET domain_link_ratio = @DomainLinkRatio, crawled_at = @CrawledAt
        WHEN NOT MATCHED THEN
            INSERT (page_id, job_id, url, domain_link_ratio, crawled_at)
            VALUES (@PageId, @JobId, @Url, @DomainLinkRatio, @CrawledAt)
        OUTPUT inserted.page_id;
        """;

    public async Task<Guid> UpsertAsync(Page page, CancellationToken ct = default)
    {
        var pageId = page.PageId == Guid.Empty ? Guid.NewGuid() : page.PageId;
        var crawledAt = page.CrawledAt == default ? DateTime.UtcNow : page.CrawledAt;

        var connection = _db.Database.GetDbConnection();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = MergeSql;
        AddParam(cmd, "@PageId", pageId);
        AddParam(cmd, "@JobId", page.JobId);
        AddParam(cmd, "@Url", page.Url);
        AddParam(cmd, "@DomainLinkRatio", page.DomainLinkRatio);
        AddParam(cmd, "@CrawledAt", crawledAt);

        var opened = false;
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(ct);
            opened = true;
        }

        try
        {
            var result = await cmd.ExecuteScalarAsync(ct);
            return (Guid)result!;
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }

    public async Task<IReadOnlyList<Page>> GetByJobAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.Pages.AsNoTracking()
            .Where(p => p.JobId == jobId)
            .OrderBy(p => p.CrawledAt)
            .ToListAsync(ct);

    public async Task<int> CountByJobAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.Pages.AsNoTracking().CountAsync(p => p.JobId == jobId, ct);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
