
using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewsSnap.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFeedHealthTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConsecutiveFailures",
                table: "Sources",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSuccessfulFetchAt",
                table: "Sources",
                type: "datetimeoffset",
                nullable: true);

            // Seed data updates.
            for (int i = 1; i <= 20; i++)
            {
                migrationBuilder.UpdateData(
                    table: "Sources",
                    keyColumn: "Id",
                    keyValue: new Guid($"10000000-0000-0000-0000-{i:D12}"),
                    column: "LastSuccessfulFetchAt",
                    value: null);
            }

            // Indexes for trending and feed health queries.
            migrationBuilder.CreateIndex(
                name: "IX_Articles_PublishedAt_StoryId_SourceId",
                table: "Articles",
                columns: new[] { "PublishedAt", "StoryId", "SourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_Articles_SourceId_PublishedAt",
                table: "Articles",
                columns: new[] { "SourceId", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Interactions_OccurredAt_Kind_StoryId",
                table: "Interactions",
                columns: new[] { "OccurredAt", "Kind", "StoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_Interactions_ReaderId_Kind_StoryId",
                table: "Interactions",
                columns: new[] { "ReaderId", "Kind", "StoryId" });

            // Trending stories view.
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE OR ALTER VIEW dbo.vw_TrendingStories
                AS
                WITH RecentArticles AS
                (
                    SELECT
                        a.StoryId,
                        COUNT(DISTINCT a.SourceId) AS SourceCount,
                        MAX(a.PublishedAt) AS LatestPublishedAt
                    FROM dbo.Articles AS a
                    WHERE a.PublishedAt >= DATEADD(HOUR, -6, SYSDATETIMEOFFSET())
                      AND a.StoryId IS NOT NULL
                    GROUP BY a.StoryId
                ),
                RecentReads AS
                (
                    SELECT
                        i.StoryId,
                        COUNT_BIG(*) AS ReadCount
                    FROM dbo.Interactions AS i
                    WHERE i.Kind = ''View''
                      AND i.OccurredAt >= DATEADD(HOUR, -6, SYSDATETIMEOFFSET())
                    GROUP BY i.StoryId
                )
                SELECT
                    s.Id AS StoryId,
                    s.Headline,
                    s.CategoryId,
                    COALESCE(a.SourceCount, 0) AS SourceCount,
                    COALESCE(r.ReadCount, 0) AS ReadCount,
                    a.LatestPublishedAt
                FROM dbo.Stories AS s
                LEFT JOIN RecentArticles AS a ON a.StoryId = s.Id
                LEFT JOIN RecentReads AS r ON r.StoryId = s.Id
                WHERE a.StoryId IS NOT NULL
                   OR r.StoryId IS NOT NULL;
                ');
                """);

            // Feed health view.
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE OR ALTER VIEW dbo.vw_FeedHealth
                AS
                SELECT
                    s.Id AS SourceId,
                    s.Name,
                    s.Health,
                    s.LastSuccessfulFetchAt,
                    s.ConsecutiveFailures,
                    COUNT(a.Id) AS ItemsLast24Hours
                FROM dbo.Sources AS s
                LEFT JOIN dbo.Articles AS a
                    ON a.SourceId = s.Id
                   AND a.PublishedAt >= DATEADD(DAY, -1, SYSDATETIMEOFFSET())
                GROUP BY
                    s.Id,
                    s.Name,
                    s.Health,
                    s.LastSuccessfulFetchAt,
                    s.ConsecutiveFailures;
                ');
                """);

            // Reader top categories stored procedure.
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE OR ALTER PROCEDURE dbo.sp_ReaderTopCategories
                    @ReaderId uniqueidentifier
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT
                        c.Id AS CategoryId,
                        c.Name AS CategoryName,
                        COUNT_BIG(*) AS ViewCount
                    FROM dbo.Interactions AS i
                    INNER JOIN dbo.Stories AS s
                        ON s.Id = i.StoryId
                    INNER JOIN dbo.Categories AS c
                        ON c.Id = s.CategoryId
                    WHERE i.ReaderId = @ReaderId
                      AND i.Kind = ''View''
                    GROUP BY c.Id, c.Name
                    ORDER BY ViewCount DESC, c.Name ASC;
                END;
                ');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DROP PROCEDURE IF EXISTS dbo.sp_ReaderTopCategories;");

            migrationBuilder.Sql(
                "DROP VIEW IF EXISTS dbo.vw_FeedHealth;");

            migrationBuilder.Sql(
                "DROP VIEW IF EXISTS dbo.vw_TrendingStories;");

            migrationBuilder.DropIndex(
                name: "IX_Interactions_ReaderId_Kind_StoryId",
                table: "Interactions");

            migrationBuilder.DropIndex(
                name: "IX_Interactions_OccurredAt_Kind_StoryId",
                table: "Interactions");

            migrationBuilder.DropIndex(
                name: "IX_Articles_SourceId_PublishedAt",
                table: "Articles");

            migrationBuilder.DropIndex(
                name: "IX_Articles_PublishedAt_StoryId_SourceId",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ConsecutiveFailures",
                table: "Sources");

            migrationBuilder.DropColumn(
                name: "LastSuccessfulFetchAt",
                table: "Sources");
        }
    }
}