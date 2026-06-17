using CrawlWorker.Crawling;

namespace CrawlWorker.Tests;

/// <summary>
/// In-memory <see cref="IPageFetcher"/> for engine tests: returns canned HTML for known URLs and
/// <c>null</c> (skip) for anything else — no network involved. Keys must be normalized URLs, since
/// that is the form the engine fetches with.
/// </summary>
internal sealed class FakePageFetcher : IPageFetcher
{
    private readonly IReadOnlyDictionary<string, string> _pages;

    public FakePageFetcher(IReadOnlyDictionary<string, string> pages) => _pages = pages;

    public Task<FetchResult?> FetchAsync(string url, CancellationToken ct) =>
        Task.FromResult(_pages.TryGetValue(url, out var html) ? new FetchResult(url, html) : null);
}

/// <summary>Records every page handed to it, so a test can assert what (and how often) was crawled.</summary>
internal sealed class RecordingSink : ICrawlSink
{
    public List<CrawledPage> Pages { get; } = new();

    public Task PageCrawledAsync(CrawledPage page, CancellationToken ct)
    {
        Pages.Add(page);
        return Task.CompletedTask;
    }
}
