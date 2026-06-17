# README Plan

## Phase 1 — Message Schemas

Full JSON for each message type with field descriptions:
- `job.created` (API → Worker)
- `job.progress` (Worker → API)
- `job.completed` (Worker → API)
- `job.failed` (Worker → API)
- `job.canceled` (API → Worker)

## Phase 2 — Idempotency Strategy

- Page upsert: MSSQL `MERGE` on unique key `(job_id, url)` — duplicate delivery inserts nothing
- Edge upsert: MSSQL `MERGE` on unique key `(job_id, parent_page_id, child_url)`
- Job status: forward-only guard — re-delivery of `job.created` when status is already `Running`/`Completed` is a no-op

## Phase 3 — Retry Policy

- What is transient: HTTP 5xx, network timeout, connection error → retry up to 2× with backoff
- What is non-transient: HTTP 4xx, malformed HTML → ack immediately, skip page, log warning

## Phase 4 — DLQ Handling

- Queue: `crawl.dlq` via `crawl.dlx` dead-letter exchange
- Trigger: message `x-death` header count ≥ 3
- On arrival: logged with full payload (jobId, routing key, death reason)
- No automatic replay — manual investigation required
