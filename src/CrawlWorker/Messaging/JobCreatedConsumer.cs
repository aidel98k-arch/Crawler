using CrawlDomain.Messages;
using CrawlDomain.Models;
using CrawlDomain.Repositories;
using CrawlWorker.Crawling;
using MassTransit;

namespace CrawlWorker.Messaging;

/// <summary>
/// Consumes <see cref="JobCreated"/> and runs the crawl. Flow:
/// <list type="number">
///   <item>Load the job. If it's gone or already in a terminal state (Completed/Failed/Canceled),
///         ack and exit — this makes redelivery and duplicate messages idempotent.</item>
///   <item>Move it to <c>Running</c> and register a cancellation source so a <see cref="JobCanceled"/>
///         message can interrupt it.</item>
///   <item>Crawl via <see cref="CrawlEngine"/>, persisting pages/edges through <see cref="DbCrawlSink"/>.</item>
///   <item>On success mark <c>Completed</c>; if canceled mid-flight leave the status alone (the API
///         already set <c>Canceled</c>); on an application error mark <c>Failed</c> with the reason.</item>
/// </list>
/// Application errors (a bad page, an unreachable seed) are caught and recorded rather than rethrown,
/// so they don't bounce the message through MassTransit's retry/dead-letter machinery — that path is
/// reserved for genuine infrastructure faults (e.g. the database being unreachable), which do propagate.
/// </summary>
public sealed class JobCreatedConsumer : IConsumer<JobCreated>
{
    private readonly IJobRepository _jobs;
    private readonly IPageRepository _pages;
    private readonly IEdgeRepository _edges;
    private readonly CrawlEngine _engine;
    private readonly CrawlJobRegistry _registry;
    private readonly ILogger<JobCreatedConsumer> _logger;

    public JobCreatedConsumer(
        IJobRepository jobs,
        IPageRepository pages,
        IEdgeRepository edges,
        CrawlEngine engine,
        CrawlJobRegistry registry,
        ILogger<JobCreatedConsumer> logger)
    {
        _jobs = jobs;
        _pages = pages;
        _edges = edges;
        _engine = engine;
        _registry = registry;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<JobCreated> context)
    {
        var msg = context.Message;
        using var scope = _logger.BeginScope("Job {JobId}", msg.JobId);

        var job = await _jobs.GetByIdAsync(msg.JobId, context.CancellationToken);
        if (job is null)
        {
            _logger.LogWarning("Job not found; ignoring job.created.");
            return;
        }

        if (job.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Canceled)
        {
            _logger.LogInformation("Job already in terminal state {Status}; skipping (idempotent).", job.Status);
            return;
        }

        await _jobs.UpdateStatusAsync(msg.JobId, JobStatus.Running, startedAt: DateTime.UtcNow, ct: context.CancellationToken);
        _logger.LogInformation("Crawling {Url} (maxDepth={MaxDepth}).", msg.Url, msg.MaxDepth);

        var cts = _registry.Register(msg.JobId, context.CancellationToken);
        try
        {
            var sink = new DbCrawlSink(msg.JobId, _pages, _edges);
            var summary = await _engine.CrawlAsync(msg.Url, msg.MaxDepth, sink, cts.Token);

            // Hitting the page limit is a normal completion; we just record why it stopped early.
            var reason = summary.ReachedPageLimit ? "Page limit reached" : null;
            await _jobs.UpdateStatusAsync(msg.JobId, JobStatus.Completed, completedAt: DateTime.UtcNow, failureReason: reason);
            _logger.LogInformation("Completed: {Pages} pages crawled.", summary.PagesCrawled);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (context.CancellationToken.IsCancellationRequested)
            {
                // The worker is shutting down (not a user cancel). Rethrow so the message is NOT acked
                // and gets redelivered when the worker restarts, resuming the job (upserts are idempotent).
                _logger.LogWarning("Worker stopping mid-crawl; job.created will be redelivered.");
                throw;
            }

            // User cancellation: the API already flipped the status to Canceled, so leave it as-is
            // and ack the message. Do not mark Completed.
            _logger.LogInformation("Crawl canceled by request.");
        }
        catch (Exception ex)
        {
            await _jobs.UpdateStatusAsync(
                msg.JobId, JobStatus.Failed, completedAt: DateTime.UtcNow, failureReason: Truncate(ex.Message, 1000));
            _logger.LogError(ex, "Crawl failed.");
        }
        finally
        {
            _registry.Remove(msg.JobId);
        }
    }

    // failure_reason is NVARCHAR(1000); keep the stored message within bounds.
    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
