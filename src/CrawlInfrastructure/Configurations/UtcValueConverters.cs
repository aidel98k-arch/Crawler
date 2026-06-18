using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CrawlInfrastructure.Configurations;

// SQL Server datetime2 columns carry no timezone. EF reads them back with Kind=Unspecified,
// which System.Text.Json serializes WITHOUT a trailing 'Z', causing browsers to interpret the
// value as local time (e.g. "3h ago" for a job created moments ago in UTC+3). Re-tagging on
// read ensures the JSON wire format always carries 'Z'.
internal static class UtcValueConverters
{
    internal static readonly ValueConverter<DateTime, DateTime> DateTime =
        new(v => v, v => System.DateTime.SpecifyKind(v, DateTimeKind.Utc));

    internal static readonly ValueConverter<DateTime?, DateTime?> NullableDateTime =
        new(v => v, v => v.HasValue ? System.DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
}
