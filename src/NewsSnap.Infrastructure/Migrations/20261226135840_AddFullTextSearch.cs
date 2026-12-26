
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewsSnap.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFullTextSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FULLTEXT CATALOG [FTC_Articles] AS DEFAULT;
                """,
                suppressTransaction: true);

            migrationBuilder.Sql(
                """
                CREATE FULLTEXT INDEX ON [dbo].[Articles]
                (
                    [Headline] LANGUAGE 1033,
                    [Extract] LANGUAGE 1033
                )
                KEY INDEX [PK_Articles]
                ON [FTC_Articles]
                WITH CHANGE_TRACKING AUTO;
                """,
                suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FULLTEXT INDEX ON [dbo].[Articles];
                """,
                suppressTransaction: true);

            migrationBuilder.Sql(
                """
                DROP FULLTEXT CATALOG [FTC_Articles];
                """,
                suppressTransaction: true);
        }
    }
}
