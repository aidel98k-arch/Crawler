using CrawlDomain.Configuration;
using CrawlInfrastructure;
using CrawlWorker.Crawling;
using CrawlWorker.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

// Load the repo-root .env into environment variables before configuration is built
// (same rationale as CrawlApi/Program.cs).
DotNetEnv.Env.TraversePath().Load();

// WebApplication host so the worker serves GET /health alongside the MassTransit consumers,
// which run as a hosted service started by AddMassTransit. Both live in the same process.
var builder = WebApplication.CreateBuilder(args);

// Phase 6: emit structured JSON log lines so entries are parseable by log aggregators.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

var mssqlOptions = builder.Configuration.GetMssqlOptions();
var rabbitOptions = builder.Configuration.GetRabbitMqOptions();
builder.Services.AddSingleton(mssqlOptions);
builder.Services.AddSingleton(rabbitOptions);

// EF Core context + repositories (shared with the API). MassTransit opens a DI scope per message,
// so the scoped repositories resolve correctly inside the consumers.
builder.Services.AddCrawlInfrastructure(mssqlOptions.ConnectionString);

// --- Crawl engine (Phase 4) ---
// Stateless helpers are singletons; the engine is scoped so it lives within the per-message scope.
builder.Services.AddSingleton<CrawlOptions>();
builder.Services.AddSingleton<LinkExtractor>();
builder.Services.AddSingleton<DomainLinkRatioCalculator>();
builder.Services.AddScoped<CrawlEngine>();
builder.Services.AddSingleton<CrawlJobRegistry>();

// HttpClient for the page fetcher: 10s timeout and a polite, identifiable user agent. Registering
// the typed client wires HttpPageFetcher (and its HttpClient) as the IPageFetcher implementation.
builder.Services.AddHttpClient<IPageFetcher, HttpPageFetcher>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("CrawlBot/1.0");
});

// --- MassTransit / RabbitMQ (Phase 5) ---
// The Worker is the consumer side: it subscribes to job.created (to crawl) and job.canceled (to stop).
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<JobCreatedConsumer>();
    x.AddConsumer<JobCanceledConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitOptions.Host, (ushort)rabbitOptions.Port, "/", h =>
        {
            h.Username(rabbitOptions.User);
            h.Password(rabbitOptions.Pass);
        });

        // Crawl jobs get their own queue. Transient failures retry twice; a message that still fails
        // is moved to the auto-created "crawl.jobs_error" queue (MassTransit's dead-letter equivalent).
        cfg.ReceiveEndpoint("crawl.jobs", e =>
        {
            e.UseMessageRetry(r => r.Interval(2, TimeSpan.FromSeconds(5)));
            e.ConfigureConsumer<JobCreatedConsumer>(context);
        });

        // Cancellations are fast and best-effort; a separate queue keeps them from waiting behind crawls.
        cfg.ReceiveEndpoint("crawl.cancel", e =>
        {
            e.ConfigureConsumer<JobCanceledConsumer>(context);
        });
    });
});

builder.Services.AddHealthChecks();

var app = builder.Build();

// GET /health -> 200 "Healthy" while the worker process is alive.
app.MapHealthChecks("/health");

app.Run();
