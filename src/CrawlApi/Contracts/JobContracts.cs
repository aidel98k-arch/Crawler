namespace CrawlApi.Contracts;

/// <summary>
/// Request/response DTOs for the Crawl API. These mirror the frontend's <c>types.ts</c>
/// one-to-one: System.Text.Json (web defaults) emits PascalCase properties as camelCase,
/// so <c>JobId</c> → <c>jobId</c>, matching the TypeScript interfaces exactly.
/// Status is sent as its string name ("Pending", "Running", …) rather than a number.
/// </summary>
public sealed record CreateJobRequest(string Url, int? MaxDepth);

public sealed record CreateJobResponse(Guid JobId);

public sealed record JobSummaryResponse(
    Guid JobId,
    string Url,
    string Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    string? FailureReason,
    int PagesCrawled);

public sealed record PageNodeResponse(
    Guid PageId,
    string Url,
    double DomainLinkRatio,
    List<PageNodeResponse> Children);

public sealed record JobTreeResponse(Guid JobId, PageNodeResponse Root);

public sealed record JobHistoryResponse(
    IReadOnlyList<JobSummaryResponse> Items,
    int TotalCount,
    int Page,
    int Size);

/// <summary>Uniform error body returned by validation failures and the exception middleware.</summary>
public sealed record ErrorResponse(string Error, string? Detail);
