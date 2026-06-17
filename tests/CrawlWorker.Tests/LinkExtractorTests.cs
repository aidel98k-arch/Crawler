using CrawlWorker.Crawling;
using FluentAssertions;

namespace CrawlWorker.Tests;

public class LinkExtractorTests
{
    private readonly LinkExtractor _extractor = new();

    [Fact]
    public void Resolves_relative_links_against_the_page_url()
    {
        var links = _extractor.Extract("http://example.com/dir/", "<a href=\"page\">p</a><a href=\"/root\">r</a>");
        links.Should().BeEquivalentTo(new[] { "http://example.com/dir/page", "http://example.com/root" });
    }

    [Fact]
    public void Strips_fragments()
    {
        var links = _extractor.Extract("http://example.com", "<a href=\"/a#top\">a</a>");
        links.Should().ContainSingle().Which.Should().Be("http://example.com/a");
    }

    [Fact]
    public void Ignores_mailto_tel_and_non_http_links()
    {
        const string html = "<a href=\"mailto:x@y.com\">m</a><a href=\"tel:123\">t</a><a href=\"javascript:void(0)\">j</a>";
        _extractor.Extract("http://example.com", html).Should().BeEmpty();
    }

    [Fact]
    public void Deduplicates_links_within_a_page()
    {
        const string html = "<a href=\"/a\">one</a><a href=\"/a\">two</a><a href=\"/a#frag\">three</a>";
        _extractor.Extract("http://example.com", html).Should().ContainSingle().Which.Should().Be("http://example.com/a");
    }

    [Fact]
    public void Handles_malformed_html_without_throwing()
    {
        const string html = "<html><body><a href=\"/a\">oops<div><a href=\"/b\" <p>broken";
        var act = () => _extractor.Extract("http://example.com", html);
        act.Should().NotThrow();
        act().Should().Contain("http://example.com/a");
    }

    [Fact]
    public void Returns_empty_for_html_with_no_anchors()
    {
        _extractor.Extract("http://example.com", "<p>no links here</p>").Should().BeEmpty();
    }
}
