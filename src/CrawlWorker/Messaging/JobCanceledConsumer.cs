using CrawlDomain.Messages;
using CrawlDomain.Models;
using CrawlDomain.Repositories;
using MassTransit;

namespace CrawlWorker.Messaging;

/// <summary>
/// Consumes <see cref="JobCanceled"/> and interrupts the crawl if it is running on this worker.
/// The API has already persisted the <c>Canceled</c> status before publishing, so this consumer is
/// chiefly about stopping in-flight work: it signals the job's cancellation token via
/// <see cref="CrawlJobRegistry"/>. If the job isn't running here (already finished, never started, or
/// running on another instance) that's a harmless no-op. As a safety net it also flips a still-active
/// status to <c>Canceled</c>, so the message keeps the database consistent even if processed in isolation.
/// </summary>
public sealed class JobCanceledConsumer : IConsumer<JobCanceled>
{
    private readonly CrawlJobRegistry _registry;
    private readonly IJobRepository _jobs;
    private readonly ILogger<JobCanceledConsumer> _logger;

    public JobCanceledConsumer(CrawlJobRegistry registry, IJobRepository jobs, ILogger<JobCanceledConsumer> logger)
    {
        _registry = registry;
        _jobs = jobs;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<JobCanceled> context)
    {
        var jobId = context.Message.JobId;

        using var scope = _logger.BeginScope("Job {JobId}", jobId);
        var signaled = _registry.Cancel(jobId);
        _logger.LogInformation("job.canceled received; in-flight crawl {State}.",
            signaled ? "signaled to stop" : "not running here");

        // Safety net: if the job is still non-terminal, mark it Canceled. Normally the API has already
        // done this, but consuming the message standalone keeps the database consistent regardless.
        var job = await _jobs.GetByIdAsync(jobId, context.CancellationToken);
        if (job is not null && job.Status is JobStatus.Pending or JobStatus.Running)
        {
            await _jobs.UpdateStatusAsync(jobId, JobStatus.Canceled, completedAt: DateTime.UtcNow, ct: context.CancellationToken);
        }
    }
}
