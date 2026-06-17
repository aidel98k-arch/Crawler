namespace CrawlWorker.Crawling;

/// <summary>
/// Computes a page's Domain Link Ratio (DLR): of all valid links on the page, the fraction that point
/// back inside the job's starting domain. <c>1.0</c> means every link is internal, <c>0.0</c> means
/// none are (or the page has no valid links at all). A link counts as internal when its host equals
/// the base host or is a subdomain of it (e.g. <c>docs.example.com</c> is internal to <c>example.com</c>).
/// </summary>
public sealed class DomainLinkRatioCalculator
{
    /// <param name="baseHost">Lowercased host of the job's starting URL (see <see cref="UrlNormalizer.GetHost"/>).</param>
    /// <param name="links">Already-normalized absolute http(s) links found on the page.</param>
    public double Calculate(string baseHost, IReadOnlyCollection<string> links)
    {
        if (links.Count == 0) return 0d;

        var internalCount = 0;
        foreach (var link in links)
        {
            var host = UrlNormalizer.GetHost(link);
            if (host is null) continue;

            // Exact host or a subdomain of the base host both count as "within the domain".
            if (host == baseHost || host.EndsWith("." + baseHost, StringComparison.Ordinal))
            {
                internalCount++;
            }
        }

        return (double)internalCount / links.Count;
    }
}
