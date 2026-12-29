
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewsSnap.Infrastructure.Migrations
{
    public partial class UpdateNewsSourceLanguages : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Sources",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                columns: new[] { "FeedUrl", "Language", "Name" },
                values: new object[]
                {
                    "https://feeds.bbci.co.uk/hindi/rss.xml",
                    "hi",
                    "BBC Hindi"
                });

            migrationBuilder.UpdateData(
                table: "Sources",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000009"),
                columns: new[] { "FeedUrl", "Language", "Name" },
                values: new object[]
                {
                    "https://www.france24.com/fr/rss",
                    "fr",
                    "France 24 Français"
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Sources",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                columns: new[] { "FeedUrl", "Language", "Name" },
                values: new object[]
                {
                    "https://feeds.bbci.co.uk/news/world/rss.xml",
                    "en",
                    "BBC World"
                });

            migrationBuilder.UpdateData(
                table: "Sources",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000009"),
                columns: new[] { "FeedUrl", "Language", "Name" },
                values: new object[]
                {
                    "http://rss.cnn.com/rss/edition_technology.rss",
                    "en",
                    "CNN Technology"
                });
        }
    }
}

