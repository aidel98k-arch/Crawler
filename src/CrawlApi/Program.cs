using CrawlApi.Endpoints;
using CrawlApi.Messaging;
using CrawlApi.Middleware;
using CrawlApi.Validation;
using CrawlDomain.Configuration;
using CrawlDomain.Events;
using CrawlInfrastructure;
using FluentValidation;
using MassTransit;
using Microsoft.EntityFrameworkCore;

// Load the repo-root .env into process environment variables BEFORE the configuration
// system is built. TraversePath() walks up from the current working directory until it
// finds a .env, so this works whether `dotnet run` is launched from the repo root or the
// project folder. Docker Compose would normally inject these vars; since we run via
// `dotnet run`, DotNetEnv fills that role. Missing .env is not fatal (it no-ops).
DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Phase 6: emit structured JSON log lines so entries are parseable by log aggregators.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

// WebApplication.CreateBuilder already calls AddEnvironmentVariables(), so the values
// loaded above are now visible through IConfiguration. We register the strongly-typed
// options so downstream phases (DB, RabbitMQ) resolve them via DI rather than re-reading env.
var mssqlOptions = builder.Configuration.GetMssqlOptions();
var rabbitOptions = builder.Configuration.GetRabbitMqOptions();
builder.Services.AddSingleton(mssqlOptions);
builder.Services.AddSingleton(rabbitOptions);

// Register the EF Core context + repositories (CrawlInfrastructure). Phase 3 endpoints
// inject the IJobRepository/IPageRepository/IEdgeRepository this provides.
builder.Services.AddCrawlInfrastructure(mssqlOptions.ConnectionString);

// Request validation (Phase 3).
builder.Services.AddScoped<IValidator<CrawlApi.Contracts.CreateJobRequest>, CreateJobRequestValidator>();

// Phase 5: the job-event publisher is now backed by MassTransit/RabbitMQ. The API only publishes
// (it declares no consumers); the Worker subscribes. Swapping this one registration is the only
// change from the Phase 3 no-op publisher — the endpoint code is untouched.
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitOptions.Host, (ushort)rabbitOptions.Port, "/", h =>
        {
            h.Username(rabbitOptions.User);
            h.Password(rabbitOptions.Pass);
        });
    });
});
builder.Services.AddScoped<IJobEventPublisher, MassTransitJobEventPublisher>();

// OpenAPI/Swagger for exploring the endpoints added in Phase 3.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Liveness endpoint required by Phase 1. Returns 200 "Healthy" when the host is up.
builder.Services.AddHealthChecks();

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

// Apply EF Core migrations on startup so the schema exists without a manual
// `dotnet ef database update` step — this is what makes `docker compose up` a true
// one-command launch. SQL Server may still be accepting connections when the API
// boots (Compose health checks help, but the listener can lag), so we retry a few
// times before giving up. No-op in the test host, which uses its own provider.
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CrawlInfrastructure.CrawlDbContext>();
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    const int maxAttempts = 10;
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            db.Database.Migrate();
            startupLogger.LogInformation("Database migrations applied.");
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            startupLogger.LogWarning(
                "Migration attempt {Attempt}/{MaxAttempts} failed ({Message}); retrying in 3s.",
                attempt, maxAttempts, ex.Message);
            Thread.Sleep(TimeSpan.FromSeconds(3));
        }
    }
}

// First in the pipeline so it catches exceptions from everything downstream and
// returns the uniform { error, detail } body.
app.UseMiddleware<ExceptionMiddleware>();

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// GET /health -> 200 when the service is running. Kept on plain HTTP (no HTTPS redirect)
// so it is trivially reachable by curl and, later, container/orchestrator probes.
app.MapHealthChecks("/health");

// Phase 3 — Crawl API endpoints (POST/GET/GET tree/GET list/DELETE under /api/jobs).
app.MapJobEndpoints();

app.Run();

// Exposed so CrawlApi.Tests (Phase 3 of the testing plan) can drive the app via WebApplicationFactory.
public partial class Program { }
