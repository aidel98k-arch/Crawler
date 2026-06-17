using System.Text;

namespace CrawlWorker.Crawling;

/// <summary>
/// Canonicalizes URLs so the crawler treats trivially-different spellings of the same page as one.
/// Applies the Phase-4 rules: resolve relative links against the page they were found on, lowercase
/// the scheme and host, drop the <c>#fragment</c>, and strip a trailing slash from the path. Only
/// absolute http/https URLs survive; everything else (<c>mailto:</c>, <c>tel:</c>, <c>javascript:</c>,
/// data URIs, relative links that can't be resolved, malformed input) is rejected so it never
/// enters the crawl frontier.
/// </summary>
public static class UrlNormalizer
{
    /// <summary>
    /// Resolves <paramref name="href"/> (possibly relative) against <paramref name="pageUrl"/> and
    /// normalizes the result. Returns <c>false</c> — leaving <paramref name="normalized"/> empty —
    /// when the link is not an absolute http(s) URL once resolved.
    /// </summary>
    public static bool TryResolve(string pageUrl, string? href, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(href)) return false;

        // A bare "#section" link is same-document navigation, not a new resource — drop it so it
        // never becomes a self-referential edge or an extra entry in the crawl frontier.
        if (href.TrimStart().StartsWith('#')) return false;

        // A usable base is required to resolve relative hrefs; if the page URL itself is bad, bail.
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var baseUri)) return false;
        if (!Uri.TryCreate(baseUri, href, out var resolved)) return false;

        return TryNormalize(resolved, out normalized);
    }

    /// <summary>Normalizes an already-absolute URL string; <c>false</c> if it is not absolute http(s).</summary>
    public static bool TryNormalize(string url, out string normalized)
    {
        normalized = string.Empty;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && TryNormalize(uri, out normalized);
    }

    private static bool TryNormalize(Uri uri, out string normalized)
    {
        normalized = string.Empty;

        // http(s) only — drops mailto:, tel:, javascript:, ftp:, data:, etc.
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;

        var scheme = uri.Scheme.ToLowerInvariant();
        var host = uri.Host.ToLowerInvariant();

        // Strip a trailing slash on the path; the root path collapses to empty so that
        // "http://a.com/" and "http://a.com" canonicalize to the same string.
        var path = uri.AbsolutePath;
        if (path.Length > 1 && path.EndsWith('/')) path = path.TrimEnd('/');
        if (path == "/") path = string.Empty;

        var sb = new StringBuilder().Append(scheme).Append("://").Append(host);

        // Keep a non-default port so :8080 isn't silently merged with :80 / :443.
        if (!uri.IsDefaultPort) sb.Append(':').Append(uri.Port);

        // Query is preserved (distinct query = distinct page); the fragment is deliberately dropped.
        sb.Append(path).Append(uri.Query);

        normalized = sb.ToString();
        return true;
    }

    /// <summary>Lowercased host of an absolute URL, or <c>null</c> if it cannot be parsed.</summary>
    public static string? GetHost(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host.ToLowerInvariant() : null;
}
