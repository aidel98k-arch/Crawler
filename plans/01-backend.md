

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

> **Implementation note (decision):** This phase was brought forward and built together with Phase 4,
> and uses **MassTransit** (v8, the free line) over RabbitMQ rather than a hand-built topology. The
> goal stated for the project was a robust working system, and MassTransit provides connection/channel
> management, serialization, retry/redelivery, and poison-message handling out of the box. The sections
> below describe the model **as implemented**; it deliberately replaces the earlier raw-`x-death`/manual-DLX
> design (see "Why MassTransit instead of the raw client" at the end). The Worker's crawl logic
> (`CrawlEngine` etc.) has no broker dependency, so it remains unit-testable in isolation per Phase 4.

### Connection
```
amqp://rabbituser:rabbit123@10.0.0.6:5672/
```
Read from env vars into `RabbitMqOptions`; both services call `cfg.Host(host, port, "/", …)` in
`AddMassTransit(...).UsingRabbitMq(...)`.

### Message Contracts (shared types in `CrawlDomain/Messages`)

MassTransit routes by **message type**, so the contract is the C# record itself (its namespace+name maps
to an exchange). Both services share these types via `CrawlDomain`:

```csharp
// API → Worker
public sealed record JobCreated(Guid JobId, string Url, int MaxDepth);
public sealed record JobCanceled(Guid JobId);
```

**Job progress / completion are not separate result messages.** Because the Worker has direct database
access (it shares `CrawlInfrastructure`), it persists status transitions and pages/edges itself, and the
API's existing polling endpoints (`GET /api/jobs/{id}`, `…/tree`) expose progress in real time. This avoids
a second message flow and the dual-write races it would invite. (A `JobProgress`/`JobCompleted` push flow
could be added later for live updates without polling.)

### Topology (managed by MassTransit)

| Receive endpoint (queue) | Consumer             | Bound to message type exchange |
|--------------------------|----------------------|--------------------------------|
| `crawl.jobs`             | `JobCreatedConsumer` | `JobCreated`                   |
| `crawl.cancel`           | `JobCanceledConsumer`| `JobCanceled`                  |

- MassTransit declares the exchanges, queues, and bindings on startup — no manual `queue.declare`.
- **Dead-lettering:** when a message exhausts retries, MassTransit moves it to an auto-created
  `<queue>_error` queue (e.g. `crawl.jobs_error`). That is the DLQ; no manual `x-dead-letter-exchange` /
  `x-death` bookkeeping.

### Idempotency Strategy
- Worker checks job status before starting: if already `Completed`/`Failed`/`Canceled` → ack and exit.
- Page insert: `MERGE INTO pages … WHEN NOT MATCHED THEN INSERT` on `(job_id, url)`.
- Edge insert: same `MERGE` pattern on `(job_id, parent_page_id, child_url)`.
- Because both upserts are idempotent, a redelivered `JobCreated` simply re-crawls and overwrites — safe.

### Retry Policy
| Failure type                          | Handling                                                            |
|---------------------------------------|---------------------------------------------------------------------|
| HTTP 5xx, timeout, network (one page) | Transient — `HttpPageFetcher` retries up to 2× with backoff         |
| HTTP 4xx / non-HTML / malformed page  | Non-transient — skip that page, log warn, keep crawling             |
| Application error consuming a job     | Caught in the consumer → job marked `Failed`; message is **acked**  |
| Infrastructure fault (e.g. DB down)   | Propagates → MassTransit `UseMessageRetry` (2×), then `_error` queue |

Application-level failures are deliberately **not** rethrown, so a bad page or unreachable seed never
bounces a message into retry/DLQ — that path is reserved for genuine infrastructure faults.

### Cancellation
- API `DELETE` sets status `Canceled` in the DB, then publishes `JobCanceled`.
- `JobCanceledConsumer` cancels the in-flight crawl's `CancellationToken` via a singleton
  `CrawlJobRegistry` (job id → linked `CancellationTokenSource`); a job not running locally is a no-op.
- On worker shutdown mid-crawl, the consumer rethrows so the message is redelivered and the job resumes.

### Why MassTransit instead of the raw client
The original plan specified a hand-built topology (`crawl.topic`, `crawl.dlx`, `x-death` retry counting).
MassTransit supplies equivalent (and more robust) behavior — retry, redelivery, error queues, serialization,
consumer concurrency — for far less code, at the cost of using its type-based routing and `_error`-queue
conventions rather than those exact names. Given the "robust working system" goal, that trade was worth it.

---

## Phase 6 — Observability & Hardening

**Goal:** Production-readiness signals.

- Structured logging via `Microsoft.Extensions.Logging` with console JSON formatter — include `jobId` in all scopes via `ILogger.BeginScope`.
- `maxPages` limit enforced: when hit, job completes normally; `failure_reason` = `"Page limit reached"`.
- HTTP client sets `User-Agent: CrawlBot/1.0`.
- `CancellationToken` propagated through crawl loop — honors cancel signal from API.
- Serilog (optional upgrade) for file sink + log levels per namespace.
