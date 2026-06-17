namespace CrawlWorker.Crawling;

/// <summary>The outcome of fetching one page: its final URL (after any redirects) and the HTML body.</summary>
public sealed record FetchResult(string FinalUrl, string Html);

/// <summary>
/// Fetches a single page's HTML. Abstracted behind an interface so <see cref="CrawlEngine"/> can be
/// unit-tested with a canned in-memory fetcher — no network required — while production uses
/// <see cref="HttpPageFetcher"/>.
/// </summary>
public interface IPageFetcher
{
    /// <summary>
    /// Fetches <paramref name="url"/>. Returns <c>null</c> when the page should be skipped rather than
    /// crawled: a non-success status after retries, a non-HTML content type, or an unrecoverable
    /// network error. Implementations log the reason; the engine simply moves on to the next URL.
    /// </summary>
    Task<FetchResult?> FetchAsync(string url, CancellationToken ct);
}
