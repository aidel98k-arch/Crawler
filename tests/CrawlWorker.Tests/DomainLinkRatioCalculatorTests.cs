using CrawlWorker.Crawling;
using FluentAssertions;

namespace CrawlWorker.Tests;

public class DomainLinkRatioCalculatorTests
{
    private readonly DomainLinkRatioCalculator _calc = new();

    [Fact]
    public void All_internal_links_give_ratio_of_one()
    {
        var links = new[] { "http://example.com/a", "http://example.com/b" };
        _calc.Calculate("example.com", links).Should().Be(1.0);
    }

    [Fact]
    public void All_external_links_give_ratio_of_zero()
    {
        var links = new[] { "http://other.com/a", "http://elsewhere.org/b" };
        _calc.Calculate("example.com", links).Should().Be(0.0);
    }

    [Fact]
    public void Mixed_links_give_the_internal_fraction()
    {
        var links = new[]
        {
            "http://example.com/a",   // internal
            "http://example.com/b",   // internal
            "http://other.com/c",     // external
            "http://other.com/d",     // external
        };
        _calc.Calculate("example.com", links).Should().Be(0.5);
    }

    [Fact]
    public void No_links_gives_ratio_of_zero()
    {
        _calc.Calculate("example.com", Array.Empty<string>()).Should().Be(0.0);
    }

    [Fact]
    public void Subdomain_of_base_host_counts_as_internal()
    {
        var links = new[] { "http://docs.example.com/a", "http://example.com/b" };
        _calc.Calculate("example.com", links).Should().Be(1.0);
    }
}
