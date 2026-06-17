using CrawlDomain.Models;

namespace CrawlDomain.Repositories;

/// <summary>Persistence operations for crawl <see cref="Job"/>s.</summary>
public interface IJobRepository
{
    /// <summary>Inserts a new job. Assigns <see cref="Job.JobId"/> and <see cref="Job.CreatedAt"/> if unset.</summary>
    Task<Job> CreateAsync(Job job, CancellationToken ct = default);

    /// <summary>Returns the job by id, or <c>null</c> if it does not exist.</summary>
    Task<Job?> GetByIdAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Returns one page of jobs (most recent first) plus the total count. Optionally filtered by status.</summary>
    Task<(IReadOnlyList<Job> Items, int TotalCount)> ListAsync(int page, int size, JobStatus? status = null, CancellationToken ct = default);

    /// <summary>
    /// Updates a job's status and the relevant timestamps/failure reason.
    /// Returns <c>true</c> if a row was updated, <c>false</c> if the job was not found.
    /// </summary>
    Task<bool> UpdateStatusAsync(
        Guid jobId,
        JobStatus status,
        DateTime? startedAt = null,
        DateTime? completedAt = null,
        string? failureReason = null,
        CancellationToken ct = default);
}
