using System.Data;
using CrawlDomain.Models;
using CrawlDomain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CrawlInfrastructure.Repositories;

/// <summary>
/// <see cref="IEdgeRepository"/> backed by EF Core for reads and a MSSQL <c>MERGE</c>
/// for the idempotent upsert (matched on the <c>(job_id, parent_page_id, child_url)</c> key).
/// </summary>
internal sealed class EdgeRepository : IEdgeRepository
{
    private readonly CrawlDbContext _db;

    public EdgeRepository(CrawlDbContext db) => _db = db;

    // Insert-if-absent; an existing edge is left untouched (nothing about it changes).
    private const string MergeSql = """
        MERGE INTO edges WITH (HOLDLOCK) AS target
        USING (SELECT @JobId AS job_id, @ParentPageId AS parent_page_id, @ChildUrl AS child_url) AS source
            ON target.job_id = source.job_id
               AND target.parent_page_id = source.parent_page_id
               AND target.child_url = source.child_url
        WHEN NOT MATCHED THEN
            INSERT (edge_id, job_id, parent_page_id, child_url)
            VALUES (@EdgeId, @JobId, @ParentPageId, @ChildUrl);
        """;

    public async Task UpsertAsync(Edge edge, CancellationToken ct = default)
    {
        var edgeId = edge.EdgeId == Guid.Empty ? Guid.NewGuid() : edge.EdgeId;

        var connection = _db.Database.GetDbConnection();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = MergeSql;
        AddParam(cmd, "@EdgeId", edgeId);
        AddParam(cmd, "@JobId", edge.JobId);
        AddParam(cmd, "@ParentPageId", edge.ParentPageId);
        AddParam(cmd, "@ChildUrl", edge.ChildUrl);

        var opened = false;
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(ct);
            opened = true;
        }

        try
        {
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }

    public async Task<IReadOnlyList<Edge>> GetByJobAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.Edges.AsNoTracking()
            .Where(e => e.JobId == jobId)
            .ToListAsync(ct);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
