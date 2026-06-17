using CrawlDomain.Events;
using CrawlDomain.Messages;
using MassTransit;

namespace CrawlApi.Messaging;

/// <summary>
/// <see cref="IJobEventPublisher"/> backed by MassTransit/RabbitMQ — the Phase 5 replacement for
/// <see cref="NoOpJobEventPublisher"/>. Publishing <em>by message type</em> lets MassTransit route to
/// that type's exchange, which the Worker's receive endpoints are bound to, so the API needs no
/// knowledge of queue names. The endpoint code is unchanged: only the DI registration differs.
/// </summary>
public sealed class MassTransitJobEventPublisher : IJobEventPublisher
{
    private readonly IPublishEndpoint _publishEndpoint;

    public MassTransitJobEventPublisher(IPublishEndpoint publishEndpoint) => _publishEndpoint = publishEndpoint;

    public Task PublishJobCreatedAsync(Guid jobId, string url, int maxDepth, CancellationToken ct = default) =>
        _publishEndpoint.Publish(new JobCreated(jobId, url, maxDepth), ct);

    public Task PublishJobCanceledAsync(Guid jobId, CancellationToken ct = default) =>
        _publishEndpoint.Publish(new JobCanceled(jobId), ct);
}
