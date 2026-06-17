# Testing Plan

## Strategy Overview

| Layer | What's tested | Tool |
|---|---|---|
| Unit | CrawlEngine, LinkExtractor, DomainLinkRatioCalculator, URL normalizer | xUnit + FluentAssertions |
| Integration | Repositories against real MSSQL on VM | xUnit + EF Core |
| Integration | RabbitMQ publish/consume round-trip | xUnit + real broker on VM |
| API | HTTP contract (status codes, response shapes) | xUnit + `WebApplicationFactory` |
| E2E (optional) | Full flow: POST job → worker crawls → GET tree | xUnit orchestrating both services |
| Frontend | Component rendering + user interactions | Vitest + React Testing Library |

No mocks for the database or broker — the VM instances are used directly, matching the backend plan's philosophy.

---

## Phase 1 — Backend Unit Tests (`CrawlDomain.Tests`)

**Goal:** Pure logic tested in isolation, no I/O.

### `LinkExtractorTests`
- Resolves relative URLs correctly
- Strips `#fragment`
- Ignores `mailto:`, `tel:`, non-http(s)
- Deduplicates within a page
- Handles malformed HTML without throwing

### `DomainLinkRatioCalculatorTests`
- All links internal → ratio 1.0
- All links external → ratio 0.0
- Mixed set → correct fraction
- Zero valid links → ratio 0.0
- Ignores non-http(s) in denominator

### `UrlNormalizerTests`
- Lowercases scheme + host
- Strips trailing slash
- Strips fragment
- Resolves relative against base

### `CrawlEngineTests`
- Respects `maxDepth` — does not enqueue pages deeper than limit
- Respects `maxPages` — stops after safety limit
- Does not reprocess already-visited URL within job
- Marks job as complete when BFS queue exhausted

---

## Phase 2 — Repository Integration Tests (`CrawlInfrastructure.Tests`)

**Goal:** EF Core + MSSQL behaviour verified against VM.

Setup: each test class creates a unique `jobId`; teardown deletes rows for that `jobId`.

### `JobRepositoryTests`
- Create → read back all fields
- Update status forward-only (e.g., `Pending→Running` succeeds; `Completed→Running` is rejected)
- List paginated returns most recent first

### `PageRepositoryTests`
- Upsert inserts on first call
- Upsert on same `(job_id, url)` does **not** create duplicate (idempotency)
- `GetTreeByJob` returns correct parent→child structure

### `EdgeRepositoryTests`
- Upsert inserts on first call
- Upsert on same `(job_id, parent_page_id, child_url)` does **not** create duplicate

---

## Phase 3 — API Contract Tests (`CrawlApi.Tests`)

**Goal:** HTTP layer behaves correctly end-to-end (uses `WebApplicationFactory` with real DB).

### `POST /api/jobs`
- Valid body → 201 with `{ jobId }`
- Invalid URL format → 400 with error detail
- `maxDepth` out of range → 400

### `GET /api/jobs/{jobId}`
- Known jobId → 200 with full summary
- Unknown jobId → 404

### `GET /api/jobs/{jobId}/tree`
- Completed job → 200 with nested tree
- Job with no pages → 200 with empty root

### `GET /api/jobs`
- Returns paginated list, most recent first
- `page` and `size` query params respected

### `DELETE /api/jobs/{jobId}`
- Running job → 200, status becomes `Canceled`
- Already completed → 409

---

## Phase 4 — Messaging Integration Tests (`CrawlMessaging.Tests`)

**Goal:** Verify RabbitMQ publish/consume round-trip against VM broker.

- Publish `job.created` → consumer receives it within timeout
- Dead-letter routing: message with `x-death` count ≥ 3 lands in `crawl.dlq`
- Idempotent consumption: duplicate `job.created` for same jobId does not double-start

---

## Phase 5 — Frontend Component Tests

**Goal:** Key UI behaviours verified without a real backend.

Tool: **Vitest** + **React Testing Library** + **MSW** (Mock Service Worker) for API interception.

### `NewCrawlPage`
- Empty submit shows validation error
- Non-URL string shows validation error
- Valid submit calls `POST /api/jobs` and navigates to `/jobs/:id`

### `JobDetailsPage`
- Renders status badge correctly for each `JobStatus` value
- Polling stops when status is terminal (`Completed`, `Failed`, `Canceled`)
- Cancel button appears only for `Pending` / `Running`
- Tree renders when status is `Completed`

### `TreeView`
- Renders root node
- Children hidden by default beyond depth 1; click expands
- DLR badge color correct (green/yellow/red thresholds)

### `HistoryPage`
- Renders rows from mocked list response
- Clicking a row navigates to `/jobs/:id`
- Pagination controls call API with correct `page` param

---

## Phase 6 — Test Infrastructure & CI Mindset

- All backend test projects reference a `TestSettings` class reading VM credentials from env vars (same `.env` format as main services) — no hardcoded credentials in test code
- Each test assembly can run with `dotnet test` independently
- Frontend tests run with `npm test` (Vitest)
- Tests are tagged: `[Trait("Category", "Unit")]` / `"Integration"` so unit tests can run without VM access
