using CrawlApi.Contracts;
using CrawlDomain.Events;
using CrawlDomain.Models;
using CrawlDomain.Repositories;
using FluentValidation;

namespace CrawlApi.Endpoints;

/// <summary>
/// The Phase 3 Crawl API surface. All five endpoints are grouped under <c>/api/jobs</c>
/// and map directly to the repository layer; response shapes mirror the frontend's
/// <c>types.ts</c>. Event publishing goes through <see cref="IJobEventPublisher"/>
/// (a no-op until Phase 5 wires in MassTransit/RabbitMQ).
/// </summary>
public static class JobEndpoints
{
    public static IEndpointRouteBuilder MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        var jobs = app.MapGroup("/api/jobs").WithTags("Jobs");

        jobs.MapPost("/", CreateJob);
        jobs.MapGet("/{jobId:guid}", GetJob);
        jobs.MapGet("/{jobId:guid}/tree", GetJobTree);
        jobs.MapGet("/", ListJobs);
        jobs.MapDelete("/{jobId:guid}", CancelJob);

        return app;
    }

    // POST /api/jobs — persist a Pending job and announce job.created.
    private static async Task<IResult> CreateJob(
        CreateJobRequest request,
        IValidator<CreateJobRequest> validator,
        IJobRepository jobs,
        IJobEventPublisher publisher,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            var detail = string.Join(" ", validation.Errors.Select(e => e.ErrorMessage));
            return Results.BadRequest(new ErrorResponse("Validation failed.", detail));
        }

        var job = new Job
        {
            Url = request.Url,
            MaxDepth = request.MaxDepth ?? 2,
            Status = JobStatus.Pending,
        };

        var created = await jobs.CreateAsync(job, ct);
        await publisher.PublishJobCreatedAsync(created.JobId, created.Url, created.MaxDepth, ct);

        return Results.Created($"/api/jobs/{created.JobId}", new CreateJobResponse(created.JobId));
    }

    // GET /api/jobs/{jobId} — status + summary (including pagesCrawled).
    private static async Task<IResult> GetJob(
        Guid jobId, IJobRepository jobs, IPageRepository pages, CancellationToken ct)
    {
        var job = await jobs.GetByIdAsync(jobId, ct);
        if (job is null)
        {
            return Results.NotFound(new ErrorResponse("Job not found.", $"No job with id {jobId}."));
        }

        var pagesCrawled = await pages.CountByJobAsync(jobId, ct);
        return Results.Ok(ToSummary(job, pagesCrawled));
    }

    // GET /api/jobs/{jobId}/tree — hierarchical page tree assembled from pages + edges.
    private static async Task<IResult> GetJobTree(
        Guid jobId,
        IJobRepository jobs,
        IPageRepository pages,
        IEdgeRepository edges,
        CancellationToken ct)
    {
        var job = await jobs.GetByIdAsync(jobId, ct);
        if (job is null)
        {
            return Results.NotFound(new ErrorResponse("Job not found.", $"No job with id {jobId}."));
        }

        var pageList = await pages.GetByJobAsync(jobId, ct);
        var edgeList = await edges.GetByJobAsync(jobId, ct);
        var root = BuildTree(job, pageList, edgeList);

        return Results.Ok(new JobTreeResponse(job.JobId, root));
    }

    // GET /api/jobs?page=1&size=20&status=Completed — paginated history, most recent first.
    private static async Task<IResult> ListJobs(
        IJobRepository jobs, IPageRepository pages, int? page, int? size, string? status, CancellationToken ct)
    {
        var p = page ?? 1;
        var s = size ?? 20;

        JobStatus? statusFilter = null;
        if (status is not null && Enum.TryParse<JobStatus>(status, ignoreCase: true, out var parsed))
            statusFilter = parsed;

        var (items, totalCount) = await jobs.ListAsync(p, s, statusFilter, ct);

        var summaries = new List<JobSummaryResponse>(items.Count);
        foreach (var job in items)
        {
            var pagesCrawled = await pages.CountByJobAsync(job.JobId, ct);
            summaries.Add(ToSummary(job, pagesCrawled));
        }

        return Results.Ok(new JobHistoryResponse(summaries, totalCount, p, s));
    }

    // DELETE /api/jobs/{jobId} — cancel a Pending/Running job; terminal jobs return 409.
    private static async Task<IResult> CancelJob(
        Guid jobId, IJobRepository jobs, IJobEventPublisher publisher, CancellationToken ct)
    {
        var job = await jobs.GetByIdAsync(jobId, ct);
        if (job is null)
        {
            return Results.NotFound(new ErrorResponse("Job not found.", $"No job with id {jobId}."));
        }

        if (job.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Canceled)
        {
            return Results.Conflict(new ErrorResponse(
                "Job cannot be canceled.",
                $"Job is already in terminal state '{job.Status}'."));
        }

        await jobs.UpdateStatusAsync(jobId, JobStatus.Canceled, completedAt: DateTime.UtcNow, ct: ct);
        await publisher.PublishJobCanceledAsync(jobId, ct);

        return Results.Ok();
    }

    private static JobSummaryResponse ToSummary(Job job, int pagesCrawled) => new(
        job.JobId, job.Url, job.Status.ToString(),
        job.CreatedAt, job.StartedAt, job.CompletedAt, job.FailureReason, pagesCrawled);

    /// <summary>
    /// Assembles the parent→child page hierarchy. Edges whose <c>ChildUrl</c> resolves to a
    /// crawled page become tree links; the root is the one crawled page with no incoming edge
    /// (falling back to the earliest-crawled page). A shared <c>visited</c> set guarantees each
    /// page appears once even when edges form a cycle. With no crawled pages yet, a synthetic
    /// root carrying the job's starting URL is returned so the contract's <c>root</c> is non-null.
    /// </summary>
    private static PageNodeResponse BuildTree(
        Job job, IReadOnlyList<Page> pages, IReadOnlyList<Edge> edges)
    {
        if (pages.Count == 0)
        {
            return new PageNodeResponse(Guid.Empty, job.Url, 0, new List<PageNodeResponse>());
        }

        var pageById = pages.ToDictionary(p => p.PageId);
        var pageIdByUrl = new Dictionary<string, Guid>();
        foreach (var p in pages)
        {
            pageIdByUrl.TryAdd(p.Url, p.PageId);
        }

        // Adjacency parent→children, resolving each edge's child URL to a crawled page.
        // Ordered by the child page's crawl time for deterministic output.
        var adjacency = new Dictionary<Guid, List<Guid>>();
        var hasIncoming = new HashSet<Guid>();
        foreach (var edge in edges.OrderBy(e => pageById.TryGetValue(pageIdByUrl.GetValueOrDefault(e.ChildUrl), out var cp) ? cp.CrawledAt : DateTime.MaxValue))
        {
            if (!pageById.ContainsKey(edge.ParentPageId)) continue;
            if (!pageIdByUrl.TryGetValue(edge.ChildUrl, out var childId)) continue;
            if (childId == edge.ParentPageId) continue; // self-loop

            adjacency.TryAdd(edge.ParentPageId, new List<Guid>());
            if (!adjacency[edge.ParentPageId].Contains(childId))
            {
                adjacency[edge.ParentPageId].Add(childId);
                hasIncoming.Add(childId);
            }
        }

        var rootPage = pages.FirstOrDefault(p => !hasIncoming.Contains(p.PageId)) ?? pages[0];

        var visited = new HashSet<Guid> { rootPage.PageId };
        return Build(rootPage.PageId);

        PageNodeResponse Build(Guid pageId)
        {
            var page = pageById[pageId];
            var children = new List<PageNodeResponse>();
            if (adjacency.TryGetValue(pageId, out var childIds))
            {
                foreach (var childId in childIds)
                {
                    // visited owns each page exactly once; skip any already placed (cycle-safe).
                    if (!visited.Add(childId)) continue;
                    children.Add(Build(childId));
                }
            }
            return new PageNodeResponse(page.PageId, page.Url, page.DomainLinkRatio, children);
        }
    }
}
