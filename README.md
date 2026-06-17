# Crawler

A full-stack web crawler. A REST **API** accepts crawl jobs and a background **Worker**
performs the crawl asynchronously, communicating over RabbitMQ and persisting to MSSQL.

The full build plan lives in [`plans/01-backend.md`](plans/01-backend.md). This README tracks
what is actually implemented and the decisions made along the way.

---

## Status

### Backend (`plans/01-backend.md`)

| Phase | Description | State |
|-------|-------------|-------|
| **1** | Project skeleton — compilable solution, both services start and report healthy | ✅ Done |
| **2** | Database schema (EF Core / MSSQL) — tables, indexes, repositories, migration applied to VM | ✅ Done |
| **3** | Service A: Crawl API endpoints | ✅ Done |
| **4** | Service B: Worker crawl logic (`CrawlEngine`, fetcher, link extractor, DLR) + unit tests | ✅ Done |
| **5** | RabbitMQ integration via MassTransit (brought forward, built with Phase 4) | ✅ Done |
| 6 | Observability & hardening | ⬜ Partially (User-Agent, page-limit, cancellation token done) |

### Frontend (`plans/02-frontend.md`)

| Phase | Description | State |
|-------|-------------|-------|
| **1** | Project skeleton — Vite + React + Router + TanStack Query + Tailwind, nav shell | ✅ Done |
| **2** | TypeScript API contract (DTOs + typed API functions) | ✅ Done |
| **3** | New Crawl page (`/`) | ✅ Done |
| **4** | Job Details page (`/jobs/:jobId`) with live polling | ✅ Done |
| 5 | Tree View component | ⬜ Not started |
| 6 | History page (`/history`) | ⬜ Not started |
| 7 | Polish & error handling | ⬜ Not started |

---

## Frontend

The UI lives in `crawl-ui/` — a Vite + React 18 + TypeScript SPA.

```bash
cd crawl-ui
npm install
npm run dev   # http://localhost:5173
```

Requires the backend API to be running on `http://localhost:5080`.

---

## Solution layout

```
CrawlSystem.sln
global.json              # pins the .NET 8 SDK (see decisions)
.env                     # real credentials — git-ignored
.env.example             # committed template, values blanked
src/
  CrawlDomain/           # shared library: config options, models, repository interfaces. No EF dependency.
  CrawlInfrastructure/   # EF Core: DbContext, entity mappings, migrations, repository implementations.
  CrawlApi/              # ASP.NET Core 8 Web API. Exposes GET /health today; job endpoints in Phase 3.
  CrawlWorker/           # ASP.NET Core 8 Worker. Background crawl loop (Phase 4) + GET /health.
```

### What each project does today (Phase 1)

- **CrawlDomain** — holds the shared, infrastructure-agnostic types:
  - `Configuration/MssqlOptions` — MSSQL connection string, from `MSSQL_CONNECTION`.
  - `Configuration/RabbitMqOptions` — RabbitMQ host/port/user/pass, from `RABBITMQ_*`; `ToAmqpUri()` builds the AMQP URI.
  - `Configuration/InfrastructureConfig` — extension methods that read the flat env-var names into the options objects.
- **CrawlApi** — minimal web host. Loads `.env`, binds the shared options into DI, and maps `GET /health`.
- **CrawlWorker** — `WebApplication` host exposing `GET /health`. As of Phase 4/5 it hosts the
  MassTransit consumers that drive the crawl (the Phase 1 idle-heartbeat `Worker.cs` was removed).

### What was added in Phase 2 (database)

- **CrawlDomain** — now also holds the persistence contract (still EF-free):
  - `Models/` — `Job`, `Page`, `Edge` POCOs and the `JobStatus` enum.
  - `Repositories/` — `IJobRepository`, `IPageRepository`, `IEdgeRepository` interfaces.
- **CrawlInfrastructure** (new project) — all EF Core lives here so the domain stays infrastructure-agnostic:
  - `CrawlDbContext` + `Configurations/` — Fluent-API mappings to the `jobs` / `pages` / `edges` tables
    (snake_case columns, unique idempotency indexes, FKs).
  - `Repositories/` — `JobRepository` (EF), `PageRepository` / `EdgeRepository` (idempotent MSSQL `MERGE` upserts).
  - `Migrations/` — the `Initial` migration (applied to the VM `CrawlDb`).
  - `DependencyInjection.AddCrawlInfrastructure(connectionString)` — registers the context + repositories;
    called by CrawlApi (and CrawlWorker in Phase 4).
  - `CrawlDbContextFactory` — design-time factory so `dotnet ef` can build the context from `.env`.

### What was added in Phase 4 & 5 (worker crawl logic + messaging)

- **CrawlDomain** — `Messages/` now holds the shared event contracts `JobCreated` and `JobCanceled`
  (records mapped by MassTransit to RabbitMQ exchanges; shared so both services agree on routing).
- **CrawlWorker** — the core crawl logic (Phase 4) and the messaging that drives it (Phase 5):
  - `Crawling/` — broker-free, unit-testable logic:
    - `UrlNormalizer` — lowercases scheme+host, strips fragments and trailing slashes, resolves relative links.
    - `LinkExtractor` — pulls `<a href>` links via HtmlAgilityPack, normalized + de-duplicated.
    - `DomainLinkRatioCalculator` — fraction of a page's links that stay within the seed domain (subdomains count).
    - `IPageFetcher` / `HttpPageFetcher` — `HttpClient` fetch: 10 s timeout, 2 retries on transient errors, skips non-HTML.
    - `CrawlEngine` — BFS crawl honoring `maxDepth` and `maxPages` (200), with a per-job visited set; writes through `ICrawlSink`.
  - `Messaging/` — `JobCreatedConsumer` (idempotent: skips terminal jobs, runs the crawl, sets status),
    `JobCanceledConsumer` (interrupts an in-flight crawl), `CrawlJobRegistry` (job → cancellation token),
    and `DbCrawlSink` (persists each page/edge as it's crawled, so progress is visible to the polling API).
- **CrawlApi** — `MassTransitJobEventPublisher` replaces the Phase 3 no-op `IJobEventPublisher`,
  publishing `JobCreated` / `JobCanceled` to RabbitMQ. Only the DI registration changed; endpoints are untouched.
- **CrawlWorker.Tests** (new) — xUnit + FluentAssertions unit tests for the crawl logic (28 tests).

> The Worker persists status, pages, and edges directly to the shared database, so the UI sees progress
> via the existing polling endpoints — there is no separate "results" message flow. See
> [`plans/01-backend.md`](plans/01-backend.md) Phase 5 for the full messaging design and the MassTransit rationale.

### Database migrations

The connection string is read from `.env` (`MSSQL_CONNECTION`) by the design-time factory, so no flags are needed:

```bash
dotnet tool install --global dotnet-ef --version 8.0.10   # one-time
dotnet ef migrations add <Name> --project src/CrawlInfrastructure --startup-project src/CrawlInfrastructure
dotnet ef database update      --project src/CrawlInfrastructure --startup-project src/CrawlInfrastructure
```

---

## Configuration

All infrastructure values come from environment variables — **nothing is hardcoded** in
`appsettings.json`. The variables are documented in [`.env.example`](.env.example):

| Variable | Purpose |
|----------|---------|
| `MSSQL_CONNECTION` | Full MSSQL connection string (server on the VM) |
| `RABBITMQ_HOST` / `RABBITMQ_PORT` / `RABBITMQ_USER` / `RABBITMQ_PASS` | RabbitMQ connection parts (broker on the VM) |

**First-time setup:** copy `.env.example` to `.env` and fill in real values.

```bash
cp .env.example .env   # then edit .env
```

At startup each service calls `DotNetEnv.Env.TraversePath().Load()`, which walks up from the
working directory to find the repo-root `.env` and loads it into process environment variables
**before** `IConfiguration` is built. So plain `dotnet run` and a future `docker compose` both
end up reading the same env vars.

---

## Build & run

Prerequisites: .NET 8 SDK (pinned via `global.json`). Docker is **not** required.

```bash
dotnet build CrawlSystem.sln
```

Run each service. Per request, each is launched in **its own console window** so it's
visibly running. From the repo root (PowerShell):

```powershell
# API  -> http://localhost:5080
Start-Process powershell -ArgumentList '-NoExit','-Command',"Set-Location '$PWD'; dotnet run --project src\CrawlApi"

# Worker -> http://localhost:5081
Start-Process powershell -ArgumentList '-NoExit','-Command',"Set-Location '$PWD'; dotnet run --project src\CrawlWorker"
```

Or run a single service in the foreground:

```bash
dotnet run --project src/CrawlApi      # http://localhost:5080
dotnet run --project src/CrawlWorker   # http://localhost:5081
```

### Health checks

| Service | URL | Expected |
|---------|-----|----------|
| CrawlApi | `http://localhost:5080/health` | `200 Healthy` |
| CrawlWorker | `http://localhost:5081/health` | `200 Healthy` |

```bash
curl http://localhost:5080/health
curl http://localhost:5081/health
```

The API also serves Swagger UI at `http://localhost:5080/swagger` in Development.

### Tests

```bash
dotnet test                                    # whole solution
dotnet test tests/CrawlWorker.Tests            # crawl-logic unit tests only (no network/DB/broker)
```

### Running a crawl end-to-end

With both services running and RabbitMQ reachable, submit a job and poll it:

```bash
curl -X POST http://localhost:5080/api/jobs -H "Content-Type: application/json" \
     -d '{ "url": "http://localhost:8211/", "maxDepth": 1 }'      # -> { "jobId": "..." }

curl http://localhost:5080/api/jobs/<jobId>            # status + pagesCrawled (poll until Completed)
curl http://localhost:5080/api/jobs/<jobId>/tree       # hierarchical page tree with DLR per node
```

> **Crawling targets from a filtered network.** This environment sits behind a content filter that
> blocks much of the public web (e.g. `example.com` won't resolve), so a crawl of an external site may
> complete with `pagesCrawled = 0` (the seed is skipped as unreachable). To demo the full pipeline
> reliably, [`tests/local-test-site.ps1`](tests/local-test-site.ps1) serves a small interlinked site on
> `http://localhost:8211/` — run it, then crawl that URL.

---

## Decisions & trade-offs (Phase 4 & 5)

- **Phase 5 (RabbitMQ) brought forward and built with Phase 4, using MassTransit.** The Worker should
  listen to the broker — that's the real architecture — so rather than ship a throwaway DB-polling trigger
  to make Phase 4 visible, the messaging was implemented now. MassTransit (v8, the free line) was chosen
  over the plan's hand-built `crawl.topic`/`crawl.dlx`/`x-death` topology because the goal is a robust
  working system: it manages connections, serialization, retry/redelivery, and poison-message handling.
  _Trade-off:_ we use MassTransit's type-based routing and `<queue>_error` dead-letter convention instead
  of the exact names in the original plan (which was updated to match). MassTransit **v9 was avoided** — it
  moved to a commercial license.
- **Worker writes to the DB directly; no "results" message flow.** The Worker shares `CrawlInfrastructure`,
  so it persists status/pages/edges itself and the UI sees progress through the existing polling endpoints.
  _Trade-off:_ no instant push updates, but one source of truth and no dual-write races between two services.
- **Crawl logic is broker- and DB-free behind interfaces (`IPageFetcher`, `ICrawlSink`).** `CrawlEngine`
  depends only on these, so the whole BFS is unit-tested in memory with a fake fetcher and a recording sink.
  _Trade-off:_ a little extra indirection for fully isolated, fast tests (the production `DbCrawlSink` and
  `HttpPageFetcher` are the only pieces that touch I/O).
- **Application errors are caught, not rethrown.** A bad page or unreachable seed marks the job `Failed` and
  acks the message; only infrastructure faults propagate into MassTransit's retry/dead-letter path. _Trade-off:_
  a logic bug won't auto-retry, but neither will it endlessly requeue a message that can never succeed.
- **Incremental persistence.** `DbCrawlSink` upserts each page (and its edges) as it's crawled, so
  `pagesCrawled` climbs live during a run. _Trade-off:_ more, smaller DB round-trips versus one bulk write at
  the end — chosen so the UI's polling shows real progress.
- **FluentAssertions pinned to v6.** v7+ moved to a commercial license; v6 is the last free (Apache-2.0) line.

---

## Decisions & trade-offs (Phase 1)

- **Docker skipped for now.** The plan's Phase 1 acceptance was `docker compose up`, but Docker
  isn't installed in this environment. We run with `dotnet run` instead. No `docker-compose.yml`
  or `Dockerfile`s yet — they can be added later without changing application code, since config
  already comes from env vars. _Trade-off:_ the containerized path is unverified; local run is the
  source of truth for now.
- **`.env` loaded via `DotNetEnv`.** Loading a `.env` file is a Docker Compose feature, not a .NET
  one. Without Compose, plain `dotnet run` wouldn't pick up `.env`, so we load it explicitly at
  startup. _Trade-off:_ one extra small dependency (`DotNetEnv`), in exchange for identical config
  behavior whether run locally or (later) in a container.
- **Worker hosts a minimal HTTP endpoint for `/health`.** A pure Worker Service has no HTTP server.
  To expose `GET /health`, the worker uses a `WebApplication` host (`FrameworkReference` to
  `Microsoft.AspNetCore.App`) running the background loop and Kestrel in one process. _Trade-off:_
  slightly heavier than a bare worker, but gives a real HTTP liveness probe consistent with the API.
- **SDK pinned to .NET 8 via `global.json`.** The machine also has SDK 10, whose `dotnet new sln`
  emits the newer `.slnx` format that SDK 8 can't read. Pinning to `8.0` (`rollForward: latestFeature`)
  keeps a classic `CrawlSystem.sln` and a consistent `net8.0` build, matching the plan.
- **Flat env-var names bound explicitly.** The plan fixes flat names like `RABBITMQ_HOST`. .NET's
  default env-var provider expects `__` for nested keys, so `InfrastructureConfig` reads each key by
  name. _Trade-off:_ a little manual mapping, but the variable names stay exactly as documented.
- **Fixed dev ports + deterministic launch profiles.** `launchSettings.json` was trimmed to a single
  profile per service (API `5080`, Worker `5081`), no auto browser launch, so runs are reproducible
  and the health URLs are stable.
- **Options registered in DI now.** `MssqlOptions` / `RabbitMqOptions` are registered as singletons
  even though they're unused in Phase 1, so Phases 2 and 5 can inject them without touching startup.
- **CORS scoped to dev origin.** `AddCors` / `UseCors` is configured to allow `http://localhost:5173`
  (Vite's default dev port) so the frontend SPA can reach the API during local development. In production
  the origin should be tightened to the deployed domain.

---

## Decisions & trade-offs (Frontend Phase 4)

- **`refetchInterval` as a function, not a constant.** TanStack Query v5 accepts a callback that receives
  the query instance, so polling can self-terminate by returning `false` once the status enters a terminal
  state (`Completed`, `Failed`, `Canceled`). This avoids a separate `enabled` toggle and means the component
  never needs to track "did we stop polling yet" in local state. _Trade-off:_ the interval callback runs on
  every re-render, but it's a trivial Set lookup so the cost is negligible.
- **Cancel mutation invalidates via `queryKey`, not optimistic update.** On a successful cancel the query
  for the job is invalidated so the server's authoritative status is fetched immediately. Optimistic update
  (setting status to `Canceled` locally) would be faster but could mask a 409 conflict if the job finished
  between the user clicking and the DELETE arriving. _Trade-off:_ one extra network round-trip, in exchange
  for always showing the real server state.
- **Indeterminate progress bar via a custom `slide` keyframe.** The browser has no native indeterminate
  `<progress>` element that Tailwind can style uniformly across browsers, so a CSS keyframe that slides a
  narrow bar across the track gives the same visual affordance. Defined in `tailwind.config.js` so it stays
  in the design system rather than leaking into inline styles.
- **Tree rendered as a placeholder in Phase 4.** `GET /api/jobs/{jobId}/tree` is only called from Phase 5
  onward; the Completed state shows a note rather than fetching unused data. _Trade-off:_ a user finishing a
  crawl sees "Tree view — Phase 5" until Phase 5 ships, but no unnecessary API calls or dangling query keys
  are created.

---

## Decisions & trade-offs (Phase 2)

- **Separate `CrawlInfrastructure` project for EF Core.** The plan keeps `CrawlDomain` EF-free, but the
  Worker (Phase 4) also needs DB access, so the `DbContext`, entity mappings, migrations, and repository
  implementations live in a new shared project referenced by both API and Worker. `CrawlDomain` holds only
  POCOs + interfaces. _Trade-off:_ one more project and an explicit `--project`/`--startup-project` pair for
  migrations, in exchange for a clean dependency direction (no EF leaking into the domain).
- **Idempotency indexes use a hashed column, not the URL directly.** The plan's `UNIQUE(job_id, url)` and
  `UNIQUE(job_id, parent_page_id, child_url)` can't be created as-is: `NVARCHAR(2048)` = 4096 bytes, far past
  SQL Server's ~1700-byte index key limit. So each table gets a **persisted** `SHA2_256` hash column
  (`url_hash` / `child_url_hash`) and the unique index is on the hash. Full URLs are still stored; the
  idempotency guarantee is preserved. The hash columns are marked `NOT NULL` so EF emits a plain unique index
  (a *filtered* index can't reference a computed column on SQL Server).
- **`MERGE` upserts with `HOLDLOCK`.** `PageRepository`/`EdgeRepository` upsert via `MERGE ... WITH (HOLDLOCK)`
  matched on the natural key — the standard atomic upsert that survives concurrent workers. The page upsert
  uses `OUTPUT inserted.page_id` to return the row id on both the insert and update branch. _Note:_ any tool
  running this DML must have `QUOTED_IDENTIFIER ON` (the .NET SqlClient default; `sqlcmd` needs it set explicitly).
- **All FKs are `Restrict` (no cascade).** `edges` references both `jobs` and `pages`, and `pages` references
  `jobs` — cascading any of these would create multiple cascade paths, which SQL Server rejects. Jobs are
  canceled (status change), not deleted, so cascade delete isn't needed.
- **`status` stored as its string name.** `JobStatus` is mapped with `HasConversion<string>()` into
  `NVARCHAR(20)`, keeping the `status` column human-readable in the database.

---

## Decisions & trade-offs (Frontend Phase 1)

- **Tailwind CSS v3 over v4.** v4 is still in alpha/beta with a redesigned config format and no stable
  PostCSS plugin. v3 is battle-tested, has complete documentation, and every community resource (tutorials,
  component libraries, plugins) targets it. _Trade-off:_ we miss the CSS-variables-first approach and
  slightly faster build in v4, but we avoid breaking changes and missing ecosystem support for the duration
  of this project.
- **`QueryClientProvider` at app root.** The `QueryClient` is created once in `main.tsx` and wraps the
  entire tree so any page can call `useQuery` / `useMutation` without prop-drilling.
- **`ReactQueryDevtools` unconditionally imported.** Vite tree-shakes the devtools panel in production
  builds (`import.meta.env.PROD` → component returns null), so there's no need for a manual env guard.
- **Axios over `fetch`.** Axios provides automatic JSON serialisation, a consistent error shape
  (`error.response.data`), and an easy base URL abstraction (`axios.create`) — all things the backend
  integration will depend on heavily in Phases 3–6.
