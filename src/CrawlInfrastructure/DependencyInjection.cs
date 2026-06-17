using CrawlDomain.Repositories;
using CrawlInfrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CrawlInfrastructure;

/// <summary>
/// Registers the EF Core context and repository implementations. Both CrawlApi and
/// (from Phase 4) CrawlWorker call this so they share one persistence configuration.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddCrawlInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<CrawlDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IPageRepository, PageRepository>();
        services.AddScoped<IEdgeRepository, EdgeRepository>();

        return services;
    }
}
