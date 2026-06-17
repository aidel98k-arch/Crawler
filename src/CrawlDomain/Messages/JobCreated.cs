namespace CrawlDomain.Messages;

/// <summary>
/// Published by the API when a crawl job is created; consumed by the Worker to start crawling.
/// <para>
/// This is the on-the-wire contract, so it lives in <c>CrawlDomain</c> (referenced by both
/// services) and MassTransit maps the <b>type</b> — namespace + name — to a RabbitMQ exchange.
/// Both sides therefore agree on routing simply by sharing this type. Keep it a stable,
/// additive-only record: renaming it or moving its namespace changes the exchange name.
/// </para>
/// </summary>
public sealed record JobCreated(Guid JobId, string Url, int MaxDepth);
