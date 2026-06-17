using CrawlDomain.Models;
using CrawlDomain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CrawlInfrastructure.Repositories;

/// <summary>EF Core implementation of <see cref="IJobRepository"/>.</summary>
internal sealed class JobRepository : IJobRepository
{
    private readonly CrawlDbContext _db;

    public JobRepository(CrawlDbContext db) => _db = db;

    public async Task<Job> CreateAsync(Job job, CancellationToken ct = default)
    {
        if (job.JobId == Guid.Empty)
        {
            job.JobId = Guid.NewGuid();
        }

        if (job.CreatedAt == default)
        {
            job.CreatedAt = DateTime.UtcNow;
        }

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);
        return job;
    }

    public async Task<Job?> GetByIdAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.JobId == jobId, ct);

    public async Task<(IReadOnlyList<Job> Items, int TotalCount)> ListAsync(int page, int size, JobStatus? status = null, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (size < 1) size = 20;

        // IQueryable (not IOrderedQueryable) so the optional status filter can be reassigned.
        IQueryable<Job> query = _db.Jobs.AsNoTracking().OrderByDescending(j => j.CreatedAt);
        if (status is not null)
            query = query.Where(j => j.Status == status.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> UpdateStatusAsync(
        Guid jobId,
        JobStatus status,
        DateTime? startedAt = null,
        DateTime? completedAt = null,
        string? failureReason = null,
        CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.JobId == jobId, ct);
        if (job is null)
        {
            return false;
        }

        job.Status = status;
        if (startedAt is not null) job.StartedAt = startedAt;
        if (completedAt is not null) job.CompletedAt = completedAt;
        if (failureReason is not null) job.FailureReason = failureReason;

        await _db.SaveChangesAsync(ct);
        return true;
    }
}
