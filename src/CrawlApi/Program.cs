using CrawlDomain.Configuration;
using CrawlInfrastructure;

// Load the repo-root .env into process environment variables BEFORE the configuration
// system is built. TraversePath() walks up from the current working directory until it
// finds a .env, so this works whether `dotnet run` is launched from the repo root or the
// project folder. Docker Compose would normally inject these vars; since we run via
// `dotnet run`, DotNetEnv fills that role. Missing .env is not fatal (it no-ops).
DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// WebApplication.CreateBuilder already calls AddEnvironmentVariables(), so the values
// loaded above are now visible through IConfiguration. We register the strongly-typed
// options so downstream phases (DB, RabbitMQ) resolve them via DI rather than re-reading env.
var mssqlOptions = builder.Configuration.GetMssqlOptions();
builder.Services.AddSingleton(mssqlOptions);
builder.Services.AddSingleton(builder.Configuration.GetRabbitMqOptions());

// Register the EF Core context + repositories (CrawlInfrastructure). Phase 3 endpoints
// inject the IJobRepository/IPageRepository/IEdgeRepository this provides.
builder.Services.AddCrawlInfrastructure(mssqlOptions.ConnectionString);

// OpenAPI/Swagger for exploring the endpoints added in Phase 3.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Liveness endpoint required by Phase 1. Returns 200 "Healthy" when the host is up.
builder.Services.AddHealthChecks();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// GET /health -> 200 when the service is running. Kept on plain HTTP (no HTTPS redirect)
// so it is trivially reachable by curl and, later, container/orchestrator probes.
app.MapHealthChecks("/health");

app.Run();
