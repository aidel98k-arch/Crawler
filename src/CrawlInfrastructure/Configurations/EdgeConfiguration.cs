using CrawlDomain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrawlInfrastructure.Configurations;

internal sealed class EdgeConfiguration : IEntityTypeConfiguration<Edge>
{
    public void Configure(EntityTypeBuilder<Edge> b)
    {
        b.ToTable("edges");
        b.HasKey(e => e.EdgeId);

        b.Property(e => e.EdgeId).HasColumnName("edge_id").HasDefaultValueSql("NEWID()");
        b.Property(e => e.JobId).HasColumnName("job_id").IsRequired();
        b.Property(e => e.ParentPageId).HasColumnName("parent_page_id").IsRequired();
        b.Property(e => e.ChildUrl).HasColumnName("child_url").HasMaxLength(2048).IsRequired();

        // Same index-key-size workaround as pages: hash child_url so the unique index
        // (job_id, parent_page_id, child_url_hash) stays within SQL Server's key limit.
        // IsRequired() so EF emits a plain (not filtered) unique index — see PageConfiguration.
        b.Property<byte[]>("ChildUrlHash")
            .HasColumnName("child_url_hash")
            .HasComputedColumnSql("CAST(HASHBYTES('SHA2_256', child_url) AS VARBINARY(32))", stored: true)
            .IsRequired();

        b.HasIndex("JobId", "ParentPageId", "ChildUrlHash").IsUnique().HasDatabaseName("UQ_edges");
        b.HasIndex(e => e.JobId).HasDatabaseName("IX_edges_job_id");

        // Both FKs are Restrict: edges reference jobs AND pages, and pages already reference
        // jobs — cascading any of these would create multiple cascade paths (a SQL Server error).
        b.HasOne<Job>()
            .WithMany()
            .HasForeignKey(e => e.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Page>()
            .WithMany()
            .HasForeignKey(e => e.ParentPageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
