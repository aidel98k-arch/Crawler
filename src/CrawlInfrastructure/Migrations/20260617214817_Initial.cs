using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrawlInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "jobs",
                columns: table => new
                {
                    job_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    max_depth = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    started_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    failure_reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jobs", x => x.job_id);
                });

            migrationBuilder.CreateTable(
                name: "pages",
                columns: table => new
                {
                    page_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    job_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    domain_link_ratio = table.Column<double>(type: "float", nullable: false, defaultValue: 0.0),
                    crawled_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    url_hash = table.Column<byte[]>(type: "varbinary(900)", nullable: false, computedColumnSql: "CAST(HASHBYTES('SHA2_256', url) AS VARBINARY(32))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pages", x => x.page_id);
                    table.ForeignKey(
                        name: "FK_pages_jobs_job_id",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "job_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "edges",
                columns: table => new
                {
                    edge_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    job_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    parent_page_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    child_url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    child_url_hash = table.Column<byte[]>(type: "varbinary(900)", nullable: false, computedColumnSql: "CAST(HASHBYTES('SHA2_256', child_url) AS VARBINARY(32))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edges", x => x.edge_id);
                    table.ForeignKey(
                        name: "FK_edges_jobs_job_id",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "job_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_edges_pages_parent_page_id",
                        column: x => x.parent_page_id,
                        principalTable: "pages",
                        principalColumn: "page_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_edges_job_id",
                table: "edges",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "IX_edges_parent_page_id",
                table: "edges",
                column: "parent_page_id");

            migrationBuilder.CreateIndex(
                name: "UQ_edges",
                table: "edges",
                columns: new[] { "job_id", "parent_page_id", "child_url_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pages_job_id",
                table: "pages",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "UQ_pages_job_url",
                table: "pages",
                columns: new[] { "job_id", "url_hash" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "edges");

            migrationBuilder.DropTable(
                name: "pages");

            migrationBuilder.DropTable(
                name: "jobs");
        }
    }
}
