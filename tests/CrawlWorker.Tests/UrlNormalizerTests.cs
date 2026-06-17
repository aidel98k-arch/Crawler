using CrawlWorker.Crawling;
using FluentAssertions;

namespace CrawlWorker.Tests;

public class UrlNormalizerTests
{
    [Fact]
    public void Lowercases_scheme_and_host_but_preserves_path_case()
    {
        UrlNormalizer.TryNormalize("HTTP://EXAMPLE.COM/Path", out var normalized).Should().BeTrue();
        normalized.Should().Be("http://example.com/Path");
    }

    [Fact]
    public void Strips_trailing_slash_from_path()
    {
        UrlNormalizer.TryNormalize("http://example.com/foo/", out var normalized).Should().BeTrue();
        normalized.Should().Be("http://example.com/foo");
    }

    [Fact]
    public void Root_path_collapses_so_slash_and_no_slash_are_equal()
    {
        UrlNormalizer.TryNormalize("http://example.com/", out var withSlash);
        UrlNormalizer.TryNormalize("http://example.com", out var without);
        withSlash.Should().Be(without).And.Be("http://example.com");
    }

    [Fact]
    public void Strips_fragment()
    {
        UrlNormalizer.TryNormalize("http://example.com/foo#section", out var normalized).Should().BeTrue();
        normalized.Should().Be("http://example.com/foo");
    }

    [Fact]
    public void Preserves_query_string()
    {
        UrlNormalizer.TryNormalize("http://example.com/search?q=cats&p=2", out var normalized).Should().BeTrue();
        normalized.Should().Be("http://example.com/search?q=cats&p=2");
    }

    [Fact]
    public void Resolves_relative_link_against_the_page_url()
    {
        UrlNormalizer.TryResolve("http://example.com/dir/page", "../other", out var normalized).Should().BeTrue();
        normalized.Should().Be("http://example.com/other");
    }

    [Theory]
    [InlineData("mailto:someone@example.com")]
    [InlineData("tel:+15555550123")]
    [InlineData("javascript:void(0)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("#in-page-anchor")]
    public void Rejects_non_http_links(string href)
    {
        UrlNormalizer.TryResolve("http://example.com", href, out var normalized).Should().BeFalse();
        normalized.Should().BeEmpty();
    }
}
