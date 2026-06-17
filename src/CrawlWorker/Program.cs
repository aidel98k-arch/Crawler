using CrawlDomain.Configuration;
using CrawlWorker;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

// See CrawlApi/Program.cs for the rationale: load the repo-root .env into environment
// variables before the host (and its configuration) is built.
DotNetEnv.Env.TraversePath().Load();

// WebApplication (not the plain Worker host) so the worker can serve GET /health over HTTP
// in addition to running the background crawl loop. Both live in the same process.
var builder = WebApplication.CreateBuilder(args);

// Shared infrastructure options, bound from environment variables.
builder.Services.AddSingleton(builder.Configuration.GetMssqlOptions());
builder.Services.AddSingleton(builder.Configuration.GetRabbitMqOptions());

builder.Services.AddHostedService<Worker>();
builder.Services.AddHealthChecks();

var app = builder.Build();

// GET /health -> 200 "Healthy" while the worker process is alive.
app.MapHealthChecks("/health");

app.Run();
