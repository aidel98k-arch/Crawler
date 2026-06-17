namespace CrawlDomain.Messages;

/// <summary>
/// Published by the API when a job is canceled; consumed by the Worker so it can stop an
/// in-flight crawl. The API has already flipped the job's status to <c>Canceled</c> in the
/// database before publishing, so this message's only job is to interrupt work in progress —
/// the Worker treats it as advisory and never resurrects a job from it.
/// </summary>
public sealed record JobCanceled(Guid JobId);
