using CrawlDomain.Models;
using Microsoft.EntityFrameworkCore;

namespace CrawlInfrastructure;

/// <summary>
/// EF Core context for the crawl database (<c>CrawlDb</c> on the VM MSSQL instance).
/// All mapping is done via <see cref="Microsoft.EntityFrameworkCore.IEntityTypeConfiguration{T}"/>
/// classes in the <c>Configurations</c> folder, so the domain POCOs stay attribute-free.
/// </summary>
public sealed class CrawlDbContext : DbContext
{
    public CrawlDbContext(DbContextOptions<CrawlDbContext> options) : base(options)
    {
    }

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<Page> Pages => Set<Page>();

    public DbSet<Edge> Edges => Set<Edge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrawlDbContext).Assembly);
    }
}
