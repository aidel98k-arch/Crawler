namespace CrawlWorker.Crawling;

/// <summary>A crawled page plus the links discovered on it, handed to an <see cref="ICrawlSink"/>.</summary>
public sealed record CrawledPage(string Url, double DomainLinkRatio, IReadOnlyList<string> ChildUrls);

/// <summary>
/// Receives pages as the engine crawls them. Abstracting persistence behind this interface keeps
/// <see cref="CrawlEngine"/> free of any database dependency (so it unit-tests with a recording sink),
/// and lets the production sink upsert each page the moment it's crawled — which is what makes
/// progress visible to the polling API in real time rather than only at the end of the job.
/// </summary>
public interface ICrawlSink
{
    Task PageCrawledAsync(CrawledPage page, CancellationToken ct);
}
