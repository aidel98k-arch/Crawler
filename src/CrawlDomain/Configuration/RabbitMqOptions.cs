namespace CrawlDomain.Configuration;

/// <summary>
/// Strongly-typed RabbitMQ connection settings.
/// Sourced from the <c>RABBITMQ_*</c> environment variables (see <c>.env.example</c>).
/// Defined in CrawlDomain so both services share one definition; wired into DI as
/// <c>IOptions&lt;RabbitMqOptions&gt;</c> in Phase 5.
/// </summary>
public sealed class RabbitMqOptions
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 5672;

    public string User { get; set; } = string.Empty;

    public string Pass { get; set; } = string.Empty;

    /// <summary>Builds the AMQP URI from the individual parts, e.g. <c>amqp://user:pass@host:5672/</c>.</summary>
    public string ToAmqpUri() => $"amqp://{User}:{Pass}@{Host}:{Port}/";
}
