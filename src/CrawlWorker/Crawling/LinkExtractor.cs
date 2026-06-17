using HtmlAgilityPack;

namespace CrawlWorker.Crawling;

/// <summary>
/// Extracts outbound links from a page's HTML. Reads every <c>&lt;a href&gt;</c>, resolves it against
/// the page URL, keeps only absolute http(s) links, normalizes them (see <see cref="UrlNormalizer"/>),
/// and de-duplicates within the page. Malformed HTML is parsed leniently rather than throwing —
/// HtmlAgilityPack tolerates broken markup, and any individual link that fails to resolve is skipped.
/// </summary>
public sealed class LinkExtractor
{
    /// <returns>Distinct normalized http(s) links in first-seen order, for deterministic crawling.</returns>
    public IReadOnlyList<string> Extract(string pageUrl, string html)
    {
        var results = new List<string>();
        if (string.IsNullOrEmpty(html)) return results;

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var anchors = doc.DocumentNode.SelectNodes("//a[@href]");
        if (anchors is null) return results;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var anchor in anchors)
        {
            // Decode HTML entities (e.g. "&amp;") so "?a=1&amp;b=2" resolves to the real URL.
            var href = HtmlEntity.DeEntitize(anchor.GetAttributeValue("href", string.Empty));

            if (UrlNormalizer.TryResolve(pageUrl, href, out var normalized) && seen.Add(normalized))
            {
                results.Add(normalized);
            }
        }

        return results;
    }
}
