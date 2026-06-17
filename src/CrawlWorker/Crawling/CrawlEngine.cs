namespace CrawlWorker.Crawling;

/// <summary>The result of a crawl run, reported back to the consumer that drives the job's status.</summary>
public sealed record CrawlSummary(int PagesCrawled, bool ReachedPageLimit);

/// <summary>
/// Breadth-first crawl of a single job. Starting from the seed URL at depth 0, it fetches each page,
/// extracts and normalizes its links, computes the Domain Link Ratio, and enqueues not-yet-seen links
/// one level deeper — stopping at <paramref name="maxDepth"/> or once <see cref="CrawlOptions.MaxPages"/>
/// pages have been crawled. A per-job <c>visited</c> set guarantees each URL is processed at most once
/// even when the site graph contains cycles. The engine has no database or broker dependency: fetching
/// is behind <see cref="IPageFetcher"/> and persistence behind <see cref="ICrawlSink"/>, so the whole
/// BFS is unit-testable in memory.
/// </summary>
public sealed class CrawlEngine
{
    private readonly IPageFetcher _fetcher;
    private readonly LinkExtractor _linkExtractor;
    private readonly DomainLinkRatioCalculator _ratioCalculator;
    private readonly CrawlOptions _options;
    private readonly ILogger<CrawlEngine> _logger;

    public CrawlEngine(
        IPageFetcher fetcher,
        LinkExtractor linkExtractor,
        DomainLinkRatioCalculator ratioCalculator,
        CrawlOptions options,
        ILogger<CrawlEngine> logger)
    {
        _fetcher = fetcher;
        _linkExtractor = linkExtractor;
        _ratioCalculator = ratioCalculator;
        _options = options;
        _logger = logger;
    }

    /// <param name="seedUrl">The job's starting URL (depth 0). Its host defines the "internal" domain for DLR.</param>
    /// <param name="maxDepth">Deepest level to follow: links on a depth-<c>maxDepth</c> page are recorded but not traversed.</param>
    /// <param name="sink">Receives each crawled page (and its links) as it is crawled.</param>
    public async Task<CrawlSummary> CrawlAsync(string seedUrl, int maxDepth, ICrawlSink sink, CancellationToken ct)
    {
        if (!UrlNormalizer.TryNormalize(seedUrl, out var normalizedSeed))
        {
            // Seed isn't a valid http(s) URL — nothing to crawl. Surface as a failure to the caller.
            throw new ArgumentException($"Seed URL is not a valid http(s) URL: '{seedUrl}'.", nameof(seedUrl));
        }

        var baseHost = UrlNormalizer.GetHost(normalizedSeed)!;

        // visited holds every URL ever enqueued, so a page is never processed (or re-enqueued) twice.
        var visited = new HashSet<string>(StringComparer.Ordinal) { normalizedSeed };
        var frontier = new Queue<(string Url, int Depth)>();
        frontier.Enqueue((normalizedSeed, 0));

        var pagesCrawled = 0;

        while (frontier.Count > 0)
        {
            ct.ThrowIfCancellationRequested();

            if (pagesCrawled >= _options.MaxPages)
            {
                _logger.LogInformation("Reached page limit of {MaxPages}; stopping crawl of {Seed}.",
                    _options.MaxPages, normalizedSeed);
                return new CrawlSummary(pagesCrawled, ReachedPageLimit: true);
            }

            var (url, depth) = frontier.Dequeue();

            var fetched = await _fetcher.FetchAsync(url, ct);
            if (fetched is null)
            {
                // Page was skipped (4xx, non-HTML, or failed). It stays in `visited` so we never
                // re-enqueue it, but it contributes no node or edges to the tree.
                continue;
            }

            // Resolve links against the final URL (after redirects) so relative hrefs are correct.
            var links = _linkExtractor.Extract(fetched.FinalUrl, fetched.Html);
            var ratio = _ratioCalculator.Calculate(baseHost, links);

            await sink.PageCrawledAsync(new CrawledPage(url, ratio, links), ct);
            pagesCrawled++;

            // Follow links only while shallower than maxDepth; at maxDepth the links are still
            // persisted as edges (above) but their targets are not traversed.
            if (depth < maxDepth)
            {
                foreach (var link in links)
                {
                    if (visited.Add(link))
                    {
                        frontier.Enqueue((link, depth + 1));
                    }
                }
            }
        }

        _logger.LogInformation("Crawl of {Seed} complete: {Count} pages.", normalizedSeed, pagesCrawled);
        return new CrawlSummary(pagesCrawled, ReachedPageLimit: false);
    }
}
