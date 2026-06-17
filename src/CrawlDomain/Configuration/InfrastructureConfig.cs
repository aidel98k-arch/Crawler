using Microsoft.Extensions.Configuration;

namespace CrawlDomain.Configuration;

/// <summary>
/// Maps the flat environment-variable names used in <c>.env</c> (e.g. <c>RABBITMQ_HOST</c>)
/// onto the strongly-typed options classes.
///
/// We bind by explicit key rather than the usual <c>Configuration.GetSection().Bind()</c>
/// because the plan fixes the variable names as flat, non-nested keys. .NET's default
/// environment-variable provider expects <c>__</c> for nesting, which these names don't use,
/// so explicit reads keep the variable names identical to what's documented in <c>.env.example</c>.
/// </summary>
public static class InfrastructureConfig
{
    public static MssqlOptions GetMssqlOptions(this IConfiguration config) => new()
    {
        ConnectionString = config[MssqlOptions.EnvVar] ?? string.Empty,
    };

    public static RabbitMqOptions GetRabbitMqOptions(this IConfiguration config) => new()
    {
        Host = config["RABBITMQ_HOST"] ?? string.Empty,
        Port = int.TryParse(config["RABBITMQ_PORT"], out var port) ? port : 5672,
        User = config["RABBITMQ_USER"] ?? string.Empty,
        Pass = config["RABBITMQ_PASS"] ?? string.Empty,
    };
}
