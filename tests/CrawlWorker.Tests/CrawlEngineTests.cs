using CrawlWorker.Crawling;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CrawlWorker.Tests;

public class CrawlEngineTests
{
    // Builds an engine over a fixed page map. MaxPages defaults high so depth/visited tests aren't
    // accidentally bounded by the page cap.
    private static CrawlEngine EngineOver(IReadOnlyDictionary<string, string> pages, int maxPages = 1000) =>
        new(
            new FakePageFetcher(pages),
            new LinkExtractor(),
            new DomainLinkRatioCalculator(),
            new CrawlOptions { MaxPages = maxPages },
            NullLogger<CrawlEngine>.Instance);

    private static IEnumerable<string> Urls(RecordingSink sink) => sink.Pages.Select(p => p.Url);

    [Fact]
    public async Task Does_not_enqueue_pages_deeper_than_max_depth()
    {
        var pages = new Dictionary<string, string>
        {
            ["http://example.com"] = "<a href=\"/a\">a</a>",
            ["http://example.com/a"] = "<a href=\"/b\">b</a>",
            ["http://example.com/b"] = "<a href=\"/c\">c</a>",
        };
        var sink = new RecordingSink();

        // maxDepth 1: crawl the seed (depth 0) and its links (depth 1), but not their links (depth 2).
        await EngineOver(pages).CrawlAsync("http://example.com", maxDepth: 1, sink, CancellationToken.None);

        Urls(sink).Should().BeEquivalentTo(new[] { "http://example.com", "http://example.com/a" });
    }

    [Fact]
    public async Task Stops_after_the_max_pages_safety_limit()
    {
        var pages = new Dictionary<string, string>
        {
            ["http://example.com"] = "<a href=\"/a\">a</a><a href=\"/b\">b</a><a href=\"/c\">c</a>",
            ["http://example.com/a"] = "",
            ["http://example.com/b"] = "",
            ["http://example.com/c"] = "",
        };
        var sink = new RecordingSink();

        var summary = await EngineOver(pages, maxPages: 2)
            .CrawlAsync("http://example.com", maxDepth: 5, sink, CancellationToken.None);

        summary.PagesCrawled.Should().Be(2);
        summary.ReachedPageLimit.Should().BeTrue();
        sink.Pages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Does_not_reprocess_an_already_visited_url()
    {
        var pages = new Dictionary<string, string>
        {
            // Seed and /a link back to each other and to themselves — a cycle.
            ["http://example.com"] = "<a href=\"/a\">a</a><a href=\"/\">home</a>",
            ["http://example.com/a"] = "<a href=\"/\">home</a><a href=\"/a\">self</a>",
        };
        var sink = new RecordingSink();

        await EngineOver(pages).CrawlAsync("http://example.com", maxDepth: 5, sink, CancellationToken.None);

        // Each page crawled exactly once despite the cycle.
        Urls(sink).Should().BeEquivalentTo(new[] { "http://example.com", "http://example.com/a" });
        sink.Pages.Should().OnlyHaveUniqueItems(p => p.Url);
    }

    [Fact]
    public async Task Completes_normally_when_the_frontier_is_exhausted()
    {
        var pages = new Dictionary<string, string>
        {
            ["http://example.com"] = "<a href=\"/a\">a</a>",
            ["http://example.com/a"] = "<a href=\"/b\">b</a>",
            ["http://example.com/b"] = "no more links",
        };
        var sink = new RecordingSink();

        var summary = await EngineOver(pages).CrawlAsync("http://example.com", maxDepth: 5, sink, CancellationToken.None);

        summary.ReachedPageLimit.Should().BeFalse();
        summary.PagesCrawled.Should().Be(3);
    }

    [Fact]
    public async Task Computes_domain_link_ratio_for_a_crawled_page()
    {
        var pages = new Dictionary<string, string>
        {
            // Two internal links, two external → ratio 0.5 on the seed page.
            ["http://example.com"] =
                "<a href=\"/a\">a</a><a href=\"/b\">b</a><a href=\"http://other.com/x\">x</a><a href=\"http://other.com/y\">y</a>",
            ["http://example.com/a"] = "",
            ["http://example.com/b"] = "",
        };
        var sink = new RecordingSink();

        await EngineOver(pages).CrawlAsync("http://example.com", maxDepth: 0, sink, CancellationToken.None);

        var seed = sink.Pages.Single(p => p.Url == "http://example.com");
        seed.DomainLinkRatio.Should().Be(0.5);
    }

    [Fact]
    public async Task Invalid_seed_url_throws()
    {
        var act = () => EngineOver(new Dictionary<string, string>())
            .CrawlAsync("not-a-url", maxDepth: 1, new RecordingSink(), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
