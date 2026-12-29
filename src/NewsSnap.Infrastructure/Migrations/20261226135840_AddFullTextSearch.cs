

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewsSnap.Infrastructure.Migrations
{
    public partial class AddFullTextSearch : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM sys.fulltext_catalogs
                        WHERE name = 'FTC_Articles'
                    )
                    BEGIN
                        EXEC(N'CREATE FULLTEXT CATALOG [FTC_Articles] AS DEFAULT');
                    END;

                    IF NOT EXISTS (
                        SELECT 1
                        FROM sys.fulltext_indexes
                        WHERE object_id = OBJECT_ID('dbo.Articles')
                    )
                    BEGIN
                        EXEC(N'
                            CREATE FULLTEXT INDEX ON [dbo].[Articles]
                            (
                                [Headline] LANGUAGE 1033,
                                [Extract] LANGUAGE 1033
                            )
                            KEY INDEX [PK_Articles]
                            ON [FTC_Articles]
                            WITH CHANGE_TRACKING AUTO
                        ');
                    END;
                END;
                """,
                suppressTransaction: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM sys.fulltext_indexes
                        WHERE object_id = OBJECT_ID('dbo.Articles')
                    )
                    BEGIN
                        EXEC(N'DROP FULLTEXT INDEX ON [dbo].[Articles]');
                    END;

                    IF EXISTS (
                        SELECT 1
                        FROM sys.fulltext_catalogs
                        WHERE name = 'FTC_Articles'
                    )
                    BEGIN
                        EXEC(N'DROP FULLTEXT CATALOG [FTC_Articles]');
                    END;
                END;
                """,
                suppressTransaction: true);
        }
    }
}
