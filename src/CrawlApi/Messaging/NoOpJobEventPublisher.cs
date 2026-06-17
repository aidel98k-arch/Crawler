using CrawlDomain.Events;

namespace CrawlApi.Messaging;

/// <summary>
/// Phase 3 placeholder for <see cref="IJobEventPublisher"/>: logs the intent and returns.
/// No broker is contacted, so the API runs and is testable without RabbitMQ. Phase 5 swaps
/// this for the MassTransit-backed publisher via DI — no endpoint code changes.
/// </summary>
public sealed class NoOpJobEventPublisher : IJobEventPublisher
{
    private readonly ILogger<NoOpJobEventPublisher> _logger;

    public NoOpJobEventPublisher(ILogger<NoOpJobEventPublisher> logger) => _logger = logger;

    public Task PublishJobCreatedAsync(Guid jobId, string url, int maxDepth, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "job.created not published (Phase 3 no-op publisher). JobId={JobId} Url={Url} MaxDepth={MaxDepth}",
            jobId, url, maxDepth);
        return Task.CompletedTask;
    }

    public Task PublishJobCanceledAsync(Guid jobId, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "job.canceled not published (Phase 3 no-op publisher). JobId={JobId}", jobId);
        return Task.CompletedTask;
    }
}
