using CrawlDomain.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CrawlInfrastructure;

/// <summary>
/// Lets <c>dotnet ef</c> build a <see cref="CrawlDbContext"/> at design time (for
/// <c>migrations add</c> / <c>database update</c>) without spinning up an API/Worker host.
/// It loads the repo-root <c>.env</c> the same way the apps do, then reads
/// <c>MSSQL_CONNECTION</c>. Because this factory exists, EF tools use it directly, so
/// migrations can be run with <c>--project src/CrawlInfrastructure</c> as its own startup.
/// </summary>
public sealed class CrawlDbContextFactory : IDesignTimeDbContextFactory<CrawlDbContext>
{
    public CrawlDbContext CreateDbContext(string[] args)
    {
        DotNetEnv.Env.TraversePath().Load();

        var connectionString = Environment.GetEnvironmentVariable(MssqlOptions.EnvVar);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Environment variable '{MssqlOptions.EnvVar}' is not set. " +
                "Ensure a .env file with MSSQL_CONNECTION exists at the repo root.");
        }

        var options = new DbContextOptionsBuilder<CrawlDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new CrawlDbContext(options);
    }
}
