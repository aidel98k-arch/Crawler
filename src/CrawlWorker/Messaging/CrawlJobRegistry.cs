using System.Collections.Concurrent;

namespace CrawlWorker.Messaging;

/// <summary>
/// Tracks the <see cref="CancellationTokenSource"/> of each crawl currently running in this worker,
/// keyed by job id. <see cref="JobCreatedConsumer"/> registers a job when it starts and removes it
/// when done; <see cref="JobCanceledConsumer"/> looks the job up and cancels it so an in-flight crawl
/// stops promptly. Registered as a singleton so both consumers share one map. A job not present here
/// simply isn't running on this instance, so cancelling it is a harmless no-op.
/// </summary>
public sealed class CrawlJobRegistry
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _running = new();

    /// <summary>
    /// Registers a running job and returns a token source linked to <paramref name="linkedTo"/> (the
    /// message's cancellation token), so the crawl stops on either a cancel request or worker shutdown.
    /// </summary>
    public CancellationTokenSource Register(Guid jobId, CancellationToken linkedTo)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(linkedTo);
        _running[jobId] = cts;
        return cts;
    }

    /// <summary>Removes and disposes a job's token source once its crawl has finished.</summary>
    public void Remove(Guid jobId)
    {
        if (_running.TryRemove(jobId, out var cts)) cts.Dispose();
    }

    /// <summary>Cancels an in-flight crawl if it is running here. Returns <c>true</c> if one was signaled.</summary>
    public bool Cancel(Guid jobId)
    {
        if (_running.TryGetValue(jobId, out var cts))
        {
            cts.Cancel();
            return true;
        }
        return false;
    }
}
