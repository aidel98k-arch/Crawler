# Crawler

A full-stack web crawler. A REST **API** accepts crawl jobs and a background **Worker**
performs the crawl asynchronously, communicating over RabbitMQ and persisting to MSSQL.

The full build plan lives in [`plans/01-backend.md`](plans/01-backend.md). This README tracks
what is actually implemented and the decisions made along the way.

---

## Status

| Phase | Description | State |
|-------|-------------|-------|
| **1** | Project skeleton — compilable solution, both services start and report healthy | ✅ Done |
| 2 | Database schema (EF Core / MSSQL) | ⬜ Not started |
| 3 | Service A: Crawl API endpoints | ⬜ Not started |
| 4 | Service B: Worker crawl logic | ⬜ Not started |
| 5 | RabbitMQ integration | ⬜ Not started |
| 6 | Observability & hardening | ⬜ Not started |

---

## Solution layout

```
CrawlSystem.sln
global.json              # pins the .NET 8 SDK (see decisions)
.env                     # real credentials — git-ignored
.env.example             # committed template, values blanked
src/
  CrawlDomain/           # shared library: config options, (later) models/DTOs/interfaces. No EF dependency.
  CrawlApi/              # ASP.NET Core 8 Web API. Exposes GET /health today; job endpoints in Phase 3.
  CrawlWorker/           # ASP.NET Core 8 Worker. Background crawl loop (Phase 4) + GET /health.
```

### What each project does today (Phase 1)

- **CrawlDomain** — holds the shared, infrastructure-agnostic types:
  - `Configuration/MssqlOptions` — MSSQL connection string, from `MSSQL_CONNECTION`.
  - `Configuration/RabbitMqOptions` — RabbitMQ host/port/user/pass, from `RABBITMQ_*`; `ToAmqpUri()` builds the AMQP URI.
  - `Configuration/InfrastructureConfig` — extension methods that read the flat env-var names into the options objects.
- **CrawlApi** — minimal web host. Loads `.env`, binds the shared options into DI, and maps `GET /health`.
- **CrawlWorker** — `WebApplication` host running a `BackgroundService` (`Worker.cs`) that logs a
  startup line and an idle heartbeat, plus `GET /health`. The real crawl loop comes in Phase 4.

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
