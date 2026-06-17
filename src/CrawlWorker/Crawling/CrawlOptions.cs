namespace CrawlWorker.Crawling;

/// <summary>
/// Safety limits for the crawl engine. <see cref="MaxPages"/> is a hard cap on how many pages a single
/// job will crawl regardless of depth, protecting the worker (and the target site) from a runaway
/// crawl on a very large or cyclic site graph. Registered as a singleton; defaults to 200 per the plan.
/// </summary>
public sealed class CrawlOptions
{
    public int MaxPages { get; set; } = 200;
}
