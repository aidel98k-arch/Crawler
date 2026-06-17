namespace CrawlDomain.Events;

/// <summary>
/// Publishes job lifecycle events to the message broker. The API raises
/// <c>job.created</c> when a job is submitted and <c>job.canceled</c> when one is canceled;
/// the Worker consumes them.
/// <para>
/// Phase 3 ships a no-op implementation so the REST endpoints are fully functional and
/// testable without a broker. Phase 5 replaces it with a MassTransit-backed RabbitMQ
/// publisher — endpoints depend only on this abstraction, so that swap touches no endpoint code.
/// </para>
/// </summary>
public interface IJobEventPublisher
{
    /// <summary>Announces a newly created job so the Worker can begin crawling.</summary>
    Task PublishJobCreatedAsync(Guid jobId, string url, int maxDepth, CancellationToken ct = default);

    /// <summary>Signals that a job was canceled so the Worker stops processing it.</summary>
    Task PublishJobCanceledAsync(Guid jobId, CancellationToken ct = default);
}
