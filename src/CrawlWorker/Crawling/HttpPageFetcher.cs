namespace CrawlWorker.Crawling;

/// <summary>
/// <see cref="IPageFetcher"/> over <see cref="HttpClient"/>. The client is configured in DI with a
/// 10-second timeout and a <c>CrawlBot/1.0</c> user agent. Transient failures (5xx, network errors,
/// timeouts) are retried up to twice with a short linear backoff; a 4xx response is treated as
/// permanent and skipped immediately. Responses that aren't <c>text/html</c> are skipped without
/// reading the body, so the crawler never tries to parse images, PDFs, or JSON as a page.
/// </summary>
public sealed class HttpPageFetcher : IPageFetcher
{
    private const int MaxRetries = 2;

    private readonly HttpClient _http;
    private readonly ILogger<HttpPageFetcher> _logger;

    public HttpPageFetcher(HttpClient http, ILogger<HttpPageFetcher> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<FetchResult?> FetchAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

                // 4xx → permanent: retrying won't make the page appear. Skip it.
                if ((int)response.StatusCode is >= 400 and < 500)
                {
                    _logger.LogWarning("Skipping {Url}: client error {Status}.", url, (int)response.StatusCode);
                    return null;
                }

                // 5xx → transient: retry while attempts remain, otherwise skip.
                if ((int)response.StatusCode >= 500)
                {
                    if (attempt < MaxRetries)
                    {
                        await DelayBeforeRetry(attempt, ct);
                        continue;
                    }
                    _logger.LogWarning("Skipping {Url}: server error {Status} after {Retries} retries.",
                        url, (int)response.StatusCode, MaxRetries);
                    return null;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Skipping {Url}: status {Status}.", url, (int)response.StatusCode);
                    return null;
                }

                // Only crawl HTML; skip images/pdf/json/etc. without downloading the body.
                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (!string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogDebug("Skipping {Url}: content type '{MediaType}' is not text/html.",
                        url, mediaType ?? "(none)");
                    return null;
                }

                var html = await response.Content.ReadAsStringAsync(ct);
                // RequestMessage.RequestUri reflects the final URL after any redirects HttpClient followed.
                var finalUrl = response.RequestMessage?.RequestUri?.ToString() ?? url;
                return new FetchResult(finalUrl, html);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // genuine cancellation (job canceled / worker shutdown) — let it propagate.
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                // Network error, or a per-request timeout (HttpClient.Timeout surfaces as TaskCanceledException
                // while ct is NOT signaled). Both are transient.
                if (attempt < MaxRetries)
                {
                    _logger.LogDebug(ex, "Transient error fetching {Url}; retry {Attempt}/{Max}.",
                        url, attempt + 1, MaxRetries);
                    await DelayBeforeRetry(attempt, ct);
                    continue;
                }
                _logger.LogWarning(ex, "Skipping {Url}: failed after {Retries} retries.", url, MaxRetries);
                return null;
            }
        }
    }

    // Linear backoff: 500ms then 1000ms — long enough to clear a blip, short enough to stay responsive.
    private static Task DelayBeforeRetry(int attempt, CancellationToken ct) =>
        Task.Delay(TimeSpan.FromMilliseconds(500 * (attempt + 1)), ct);
}
