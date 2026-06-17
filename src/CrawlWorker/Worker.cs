namespace CrawlWorker;

/// <summary>
/// Phase 1 skeleton worker. It only proves the host starts and stays healthy; the real
/// crawl loop (BFS, link extraction, RabbitMQ consumption) arrives in Phases 4–5.
///
/// The worker runs inside a WebApplication host (see Program.cs) so it exposes
/// <c>GET /health</c> over HTTP alongside this background loop.
/// </summary>
public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("CrawlWorker started and healthy.");

        // Idle heartbeat until there is real work to consume from the broker.
        while (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogDebug("CrawlWorker heartbeat at {Time}", DateTimeOffset.Now);
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
