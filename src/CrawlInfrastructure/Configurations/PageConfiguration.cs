using CrawlDomain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrawlInfrastructure.Configurations;

internal sealed class PageConfiguration : IEntityTypeConfiguration<Page>
{
    public void Configure(EntityTypeBuilder<Page> b)
    {
        b.ToTable("pages");
        b.HasKey(p => p.PageId);

        b.Property(p => p.PageId).HasColumnName("page_id").HasDefaultValueSql("NEWID()");
        b.Property(p => p.JobId).HasColumnName("job_id").IsRequired();
        b.Property(p => p.Url).HasColumnName("url").HasMaxLength(2048).IsRequired();
        b.Property(p => p.DomainLinkRatio).HasColumnName("domain_link_ratio").HasDefaultValue(0d).IsRequired();
        b.Property(p => p.CrawledAt).HasColumnName("crawled_at").HasConversion(UtcValueConverters.DateTime).IsRequired();

        // A unique index on (job_id, url) is the idempotency key in the plan. But url is
        // NVARCHAR(2048) = 4096 bytes, which blows past SQL Server's ~1700-byte index key
        // limit. So we hash the url into a persisted 32-byte SHA2_256 column and make the
        // unique index (job_id, url_hash) instead — same idempotency guarantee, full url kept.
        // IsRequired() so EF emits a plain (not filtered) unique index. A filtered
        // "WHERE url_hash IS NOT NULL" index is illegal on a computed column in SQL Server,
        // and the value is never null anyway (url is NOT NULL, so HASHBYTES is non-null).
        b.Property<byte[]>("UrlHash")
            .HasColumnName("url_hash")
            .HasComputedColumnSql("CAST(HASHBYTES('SHA2_256', url) AS VARBINARY(32))", stored: true)
            .IsRequired();

        b.HasIndex("JobId", "UrlHash").IsUnique().HasDatabaseName("UQ_pages_job_url");
        b.HasIndex(p => p.JobId).HasDatabaseName("IX_pages_job_id");

        // FK pages.job_id -> jobs.job_id. Restrict (no cascade) keeps the migration free of
        // multiple-cascade-path errors once edges add their own FKs to both jobs and pages.
        b.HasOne<Job>()
            .WithMany()
            .HasForeignKey(p => p.JobId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
