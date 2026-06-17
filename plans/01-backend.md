

# Backend Plan

## Infrastructure

| Service    | Host       | Port  | Credentials                        |
|------------|------------|-------|------------------------------------|
| MSSQL      | 10.0.0.6   | 1433  | user: `sa` / pass: `AidelSqlPass2026!` |
| RabbitMQ   | 10.0.0.6   | 5672  | user: `rabbituser` / pass: `rabbit123` |

> **Security note:** Store credentials in a `.env` file at the repo root and add `.env` to `.gitignore`.
> Never commit raw credentials.

### .env (git-ignored)
```
MSSQL_CONNECTION=Server=10.0.0.6,1433;Database=CrawlDb;User Id=sa;Password=AidelSqlPass2026!;TrustServerCertificate=True;
RABBITMQ_HOST=10.0.0.6
RABBITMQ_PORT=5672
RABBITMQ_USER=rabbituser
RABBITMQ_PASS=rabbit123
```

---

## Phase 1 — Project Skeleton

**Goal:** Compilable solution; both services start and reach healthy state against the VM.

- Solution structure:
  ```
  /src
    CrawlApi/       (ASP.NET Core 8 Web API)
    CrawlWorker/    (ASP.NET Core 8 Worker Service)
    CrawlDomain/    (shared: models, interfaces, DTOs, no EF dependency)
  CrawlSystem.sln
  docker-compose.yml
  .env              ← git-ignored
  .env.example      ← committed, values blanked
  ```
- `docker-compose.yml` runs **only the two .NET services** (MSSQL + RabbitMQ are on the VM).
  Services read connection strings from env vars injected by Docker Compose via the `.env` file.
- Health check endpoints on both services (`GET /health`).
- `appsettings.json` reads from env vars via `IConfiguration`; no hardcoded values.
- Verified: `docker compose up` starts both services, `/health` returns 200.

---

## Phase 2 — Database Schema (MSSQL)

**Goal:** All tables created via EF Core migration against the VM MSSQL instance.

**EF Core package:** `Microsoft.EntityFrameworkCore.SqlServer`

### Tables

```sql
-- jobs
job_id        UNIQUEIDENTIFIER  PRIMARY KEY DEFAULT NEWID()
url           NVARCHAR(2048)    NOT NULL
max_depth     INT               NOT NULL DEFAULT 2
status        NVARCHAR(20)      NOT NULL  -- Pending|Running|Completed|Failed|Canceled
created_at    DATETIME2         NOT NULL
started_at    DATETIME2         NULL
completed_at  DATETIME2         NULL
failure_reason NVARCHAR(1000)   NULL

-- pages
page_id       UNIQUEIDENTIFIER  PRIMARY KEY DEFAULT NEWID()
job_id        UNIQUEIDENTIFIER  NOT NULL REFERENCES jobs(job_id)
url           NVARCHAR(2048)    NOT NULL
domain_link_ratio FLOAT         NOT NULL DEFAULT 0
crawled_at    DATETIME2         NOT NULL
CONSTRAINT UQ_pages_job_url UNIQUE (job_id, url)   -- idempotency key

-- edges
edge_id       UNIQUEIDENTIFIER  PRIMARY KEY DEFAULT NEWID()
job_id        UNIQUEIDENTIFIER  NOT NULL REFERENCES jobs(job_id)
parent_page_id UNIQUEIDENTIFIER NOT NULL REFERENCES pages(page_id)
child_url     NVARCHAR(2048)    NOT NULL
CONSTRAINT UQ_edges UNIQUE (job_id, parent_page_id, child_url)  -- idempotency key
```

**Indexes:** `IX_pages_job_id`, `IX_edges_job_id`

### Repositories (interfaces in `CrawlDomain`)
- `IJobRepository` — create, get by id, list paginated, update status/timestamps
- `IPageRepository` — upsert page (MSSQL `MERGE` on unique key), get tree by job
- `IEdgeRepository` — upsert edge (`MERGE` on unique key)

**Migration command:**
```bash
dotnet ef migrations add Initial --project src/CrawlApi
dotnet ef database update --project src/CrawlApi
```

---

## Phase 3 — Service A: Crawl API

**Goal:** All REST endpoints functional.

### Endpoints

| Method   | Path                        | Description                        |
|----------|-----------------------------|------------------------------------|
| `POST`   | `/api/jobs`                 | Create job → publish `job.created` |
| `GET`    | `/api/jobs/{jobId}`         | Status + summary                   |
| `GET`    | `/api/jobs/{jobId}/tree`    | Hierarchical page tree             |
| `GET`    | `/api/jobs`                 | Paginated history (most recent first) |
| `DELETE` | `/api/jobs/{jobId}`         | Cancel job (optional)              |

### Details
- `POST /api/jobs` body: `{ url: string, maxDepth?: int }` → persists `Pending` job → publishes event → returns `{ jobId }`.
- `GET /api/jobs/{jobId}/tree` assembles parent→child hierarchy from `pages` + `edges`.
- `GET /api/jobs?page=1&size=20` returns `{ items[], totalCount, page, size }`.
- Cancel: sets status `Canceled`, publishes `job.canceled` event; worker ignores further processing for that jobId.
- Global exception middleware → consistent `{ error, detail }` JSON responses.
- Input validation via `FluentValidation` (URL format, maxDepth range 1–5).

---

## Phase 4 — Service B: Crawl Worker — Core Crawl Logic

**Goal:** Worker crawls a URL, parses links, computes Domain Link Ratio — fully testable independent of the message broker.

### Components
- **`CrawlEngine`** — BFS queue, tracks visited URLs per job, enforces `maxDepth` and `maxPages` (default 200).
- **`HttpPageFetcher`** — `HttpClient` with 10 s timeout, 2 retries on transient failures (5xx, network error), skips non-`text/html` responses.
- **`LinkExtractor`** — parses `<a href>` with HtmlAgilityPack, resolves relative URLs, strips fragments, ignores `mailto:`, `tel:`, non-http(s).
- **`DomainLinkRatioCalculator`** — for a page: `(links within starting domain) / (total valid links)`; 0 if no valid links.

### URL Normalization Rules
1. Lowercase scheme + host
2. Strip trailing slash on path
3. Strip `#fragment`
4. Resolve relative to current page URL

---

## Phase 5 — Message Broker Integration (RabbitMQ on 10.0.0.6)

**Goal:** End-to-end async processing.

### Connection
```
amqp://rabbituser:rabbit123@10.0.0.6:5672/
```
Read from env vars; configured via `IOptions<RabbitMqOptions>`.

### Message Schemas

```json
// job.created  (API → Worker)
{ "jobId": "uuid", "url": "https://...", "maxDepth": 2 }

// job.progress  (Worker → API, periodic)
{ "jobId": "uuid", "pagesCrawled": 12 }

// job.completed  (Worker → API)
{ "jobId": "uuid", "completedAt": "2026-06-17T10:00:00Z" }

// job.failed  (Worker → API)
{ "jobId": "uuid", "reason": "string" }

// job.canceled  (API → Worker)
{ "jobId": "uuid" }
```

### RabbitMQ Topology

| Exchange          | Type  | Queue           | Consumer  |
|-------------------|-------|-----------------|-----------|
| `crawl.topic`     | topic | `crawl.jobs`    | Worker    |
| `crawl.topic`     | topic | `crawl.results` | API       |
| `crawl.dlx`       | fanout| `crawl.dlq`     | (manual)  |

- `crawl.jobs` and `crawl.results` declared with `x-dead-letter-exchange: crawl.dlx`.
- Message TTL / max retry tracked via `x-death` header count.

### Idempotency Strategy
- Worker checks job status before starting: if already `Completed`/`Canceled` → ack and exit.
- Page insert: `MERGE INTO pages ... WHEN NOT MATCHED THEN INSERT` on `(job_id, url)`.
- Edge insert: same `MERGE` pattern on `(job_id, parent_page_id, child_url)`.
- Job status transitions: forward-only guard (`Pending→Running`, `Running→Completed/Failed`).

### Retry Policy
| Failure type                  | Handling                                   |
|-------------------------------|--------------------------------------------|
| HTTP 5xx, timeout, network    | Transient — retry up to 2× with backoff   |
| HTTP 4xx on target page       | Non-transient — ack, skip page, log warn  |
| Malformed HTML                | Non-transient — ack, skip page, log warn  |
| Message `x-death` count ≥ 3  | Route to DLQ via dead-letter exchange      |

### DLQ Handling
- Messages in `crawl.dlq` are logged with full payload (jobId, original routing key, death reason).
- No automatic reprocessing; manual replay after investigation.

---

## Phase 6 — Observability & Hardening

**Goal:** Production-readiness signals.

- Structured logging via `Microsoft.Extensions.Logging` with console JSON formatter — include `jobId` in all scopes via `ILogger.BeginScope`.
- `maxPages` limit enforced: when hit, job completes normally; `failure_reason` = `"Page limit reached"`.
- HTTP client sets `User-Agent: CrawlBot/1.0`.
- `CancellationToken` propagated through crawl loop — honors cancel signal from API.
- Serilog (optional upgrade) for file sink + log levels per namespace.
