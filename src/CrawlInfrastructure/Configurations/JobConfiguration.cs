using CrawlDomain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrawlInfrastructure.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> b)
    {
        b.ToTable("jobs");
        b.HasKey(j => j.JobId);

        b.Property(j => j.JobId).HasColumnName("job_id").HasDefaultValueSql("NEWID()");
        b.Property(j => j.Url).HasColumnName("url").HasMaxLength(2048).IsRequired();
        b.Property(j => j.MaxDepth).HasColumnName("max_depth").HasDefaultValue(2).IsRequired();

        // Persist the enum by name (NVARCHAR(20)) rather than its int value, so the
        // status column is human-readable: Pending|Running|Completed|Failed|Canceled.
        b.Property(j => j.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasConversion<string>()
            .IsRequired();

        b.Property(j => j.CreatedAt).HasColumnName("created_at").HasConversion(UtcValueConverters.DateTime).IsRequired();
        b.Property(j => j.StartedAt).HasColumnName("started_at").HasConversion(UtcValueConverters.NullableDateTime);
        b.Property(j => j.CompletedAt).HasColumnName("completed_at").HasConversion(UtcValueConverters.NullableDateTime);
        b.Property(j => j.FailureReason).HasColumnName("failure_reason").HasMaxLength(1000);
    }
}
