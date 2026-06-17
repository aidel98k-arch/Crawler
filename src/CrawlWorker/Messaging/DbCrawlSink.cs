using CrawlDomain.Models;
using CrawlDomain.Repositories;
using CrawlWorker.Crawling;

namespace CrawlWorker.Messaging;

/// <summary>
/// <see cref="ICrawlSink"/> that persists each crawled page to the database as it arrives: it upserts
/// the page (idempotent MERGE on <c>(job_id, url)</c>) and then upserts one edge per discovered link.
/// Because it writes incrementally, the API's polling endpoints see <c>pagesCrawled</c> climb in real
/// time. Constructed per job (it closes over the job id), so a fresh instance is made for each message.
/// </summary>
internal sealed class DbCrawlSink : ICrawlSink
{
    private readonly Guid _jobId;
    private readonly IPageRepository _pages;
    private readonly IEdgeRepository _edges;

    public DbCrawlSink(Guid jobId, IPageRepository pages, IEdgeRepository edges)
    {
        _jobId = jobId;
        _pages = pages;
        _edges = edges;
    }

    public async Task PageCrawledAsync(CrawledPage page, CancellationToken ct)
    {
        // Upsert the page first to obtain its id, which the edges reference as their parent.
        var pageId = await _pages.UpsertAsync(new Page
        {
            JobId = _jobId,
            Url = page.Url,
            DomainLinkRatio = page.DomainLinkRatio,
            CrawledAt = DateTime.UtcNow,
        }, ct);

        foreach (var childUrl in page.ChildUrls)
        {
            await _edges.UpsertAsync(new Edge
            {
                JobId = _jobId,
                ParentPageId = pageId,
                ChildUrl = childUrl,
            }, ct);
        }
    }
}
