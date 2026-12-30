
using System.Data;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NewsSnap.Domain.Entities;
using NewsSnap.Domain.Enums;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.IntegrationTests;

public sealed class TrendingAndReaderCategoryTests
    : IClassFixture<SqlServerFixture>
{
    private static readonly Guid SourceOneId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    private static readonly Guid SourceTwoId =
        Guid.Parse("10000000-0000-0000-0000-000000000002");

    private readonly SqlServerFixture fixture;

    public TrendingAndReaderCategoryTests(SqlServerFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task TrendingViewAndReaderCategories_MatchEquivalentLinqQueries()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<NewsSnapDbContext>();

        await db.Database.MigrateAsync();

        var technology = Category.Create("Technology");
        var world = Category.Create("World");

        var readerOne = Reader.Create("Reader One", "en");
        var readerTwo = Reader.Create("Reader Two", "en");

        var publishedAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        var occurredAt = DateTimeOffset.UtcNow.AddMinutes(-1);

        var articleOne = Article.Ingest(
            SourceOneId,
            "Technology story",
            "Technology article extract",
            "https://example.test/trending/article-one",
            "en",
            publishedAt,
            occurredAt);

        var articleTwo = Article.Ingest(
            SourceTwoId,
            "Technology story",
            "Another technology article extract",
            "https://example.test/trending/article-two",
            "en",
            publishedAt,
            occurredAt);

        var storyOne = Story.StartFrom(articleOne);
        storyOne.AddArticle(articleTwo);
        storyOne.AssignCategory(technology.Id);

        var articleThree = Article.Ingest(
            SourceOneId,
            "Another technology story",
            "Another article extract",
            "https://example.test/trending/article-three",
            "en",
            publishedAt,
            occurredAt);

        var storyTwo = Story.StartFrom(articleThree);
        storyTwo.AssignCategory(technology.Id);

        var articleFour = Article.Ingest(
            SourceOneId,
            "World story",
            "World article extract",
            "https://example.test/trending/article-four",
            "en",
            publishedAt,
            occurredAt);

        var storyThree = Story.StartFrom(articleFour);
        storyThree.AssignCategory(world.Id);

        db.Categories.AddRange(technology, world);
        db.Readers.AddRange(readerOne, readerTwo);

        db.Stories.AddRange(storyOne, storyTwo, storyThree);

        db.Interactions.AddRange(
            Interaction.Record(
                readerOne.Id,
                storyOne.Id,
                InteractionType.View,
                occurredAt),

            Interaction.Record(
                readerTwo.Id,
                storyOne.Id,
                InteractionType.View,
                occurredAt),

            Interaction.Record(
                readerOne.Id,
                storyTwo.Id,
                InteractionType.View,
                occurredAt),

            Interaction.Record(
                readerOne.Id,
                storyThree.Id,
                InteractionType.View,
                occurredAt),

            Interaction.Record(
                readerOne.Id,
                storyThree.Id,
                InteractionType.Like,
                occurredAt));

        await db.SaveChangesAsync();

        // Compare vw_TrendingStories with an equivalent LINQ query.
        var viewResults = await ReadTrendingViewAsync(db);

        var sixHoursAgo = DateTimeOffset.UtcNow.AddHours(-6);

        var recentArticles = await db.Articles
            .AsNoTracking()
            .Where(article =>
                article.PublishedAt >= sixHoursAgo &&
                article.StoryId != null)
            .GroupBy(article => article.StoryId)
            .Select(group => new
            {
                StoryId = group.Key!.Value,
                SourceCount = group
                    .Select(article => article.SourceId)
                    .Distinct()
                    .Count(),
                LatestPublishedAt = group.Max(
                    article => article.PublishedAt)
            })
            .ToListAsync();

        var recentReads = await db.Interactions
            .AsNoTracking()
            .Where(interaction =>
                interaction.Type == InteractionType.View &&
                interaction.OccurredAt >= sixHoursAgo)
            .GroupBy(interaction => interaction.StoryId)
            .Select(group => new
            {
                StoryId = group.Key,
                ReadCount = group.LongCount()
            })
            .ToListAsync();

        var expectedTrending = await db.Stories
            .AsNoTracking()
            .Select(story => new
            {
                story.Id,
                Headline = story.Headline.Value,
                story.CategoryId
            })
            .ToListAsync();

        var expectedViewResults = expectedTrending
            .Select(story =>
            {
                var articles = recentArticles
                    .SingleOrDefault(item => item.StoryId == story.Id);

                var reads = recentReads
                    .SingleOrDefault(item => item.StoryId == story.Id);

                return new
                {
                    StoryId = story.Id,
                    story.Headline,
                    story.CategoryId,
                    SourceCount = articles?.SourceCount ?? 0,
                    ReadCount = reads?.ReadCount ?? 0L,
                    LatestPublishedAt = articles?.LatestPublishedAt
                };
            })
            .Where(story =>
                recentArticles.Any(item => item.StoryId == story.StoryId) ||
                recentReads.Any(item => item.StoryId == story.StoryId))
            .OrderBy(story => story.StoryId)
            .ToList();

        var actualViewResults = viewResults
            .OrderBy(story => story.StoryId)
            .ToList();

        Assert.Equal(expectedViewResults.Count, actualViewResults.Count);

        for (var index = 0; index < expectedViewResults.Count; index++)
        {
            Assert.Equal(
                expectedViewResults[index].StoryId,
                actualViewResults[index].StoryId);

            Assert.Equal(
                expectedViewResults[index].Headline,
                actualViewResults[index].Headline);

            Assert.Equal(
                expectedViewResults[index].CategoryId,
                actualViewResults[index].CategoryId);

            Assert.Equal(
                expectedViewResults[index].SourceCount,
                actualViewResults[index].SourceCount);

            Assert.Equal(
                expectedViewResults[index].ReadCount,
                actualViewResults[index].ReadCount);

            Assert.Equal(
                expectedViewResults[index].LatestPublishedAt,
                actualViewResults[index].LatestPublishedAt);
        }

        // Compare sp_ReaderTopCategories with an equivalent LINQ query.
        var procedureResults = await ReadReaderTopCategoriesAsync(
            db,
            readerOne.Id);

        var expectedCategories = await db.Interactions
            .AsNoTracking()
            .Where(interaction =>
                interaction.ReaderId == readerOne.Id &&
                interaction.Type == InteractionType.View)
            .Join(
                db.Stories.AsNoTracking(),
                interaction => interaction.StoryId,
                story => story.Id,
                (interaction, story) => story.CategoryId)
            .Where(categoryId => categoryId != null)
            .Join(
                db.Categories.AsNoTracking(),
                categoryId => categoryId!.Value,
                category => category.Id,
                (_, category) => category)
            .GroupBy(category => new
            {
                category.Id,
                category.Name
            })
            .Select(group => new
            {
                CategoryId = group.Key.Id,
                CategoryName = group.Key.Name,
                ViewCount = group.LongCount()
            })
            .OrderByDescending(category => category.ViewCount)
            .ThenBy(category => category.CategoryName)
            .ToListAsync();

        Assert.Equal(expectedCategories.Count, procedureResults.Count);

        for (var index = 0; index < expectedCategories.Count; index++)
        {
            Assert.Equal(
                expectedCategories[index].CategoryId,
                procedureResults[index].CategoryId);

            Assert.Equal(
                expectedCategories[index].CategoryName,
                procedureResults[index].CategoryName);

            Assert.Equal(
                expectedCategories[index].ViewCount,
                procedureResults[index].ViewCount);
        }
    }

    private static async Task<List<TrendingRow>> ReadTrendingViewAsync(
        NewsSnapDbContext db)
    {
        var results = new List<TrendingRow>();
        var connection = db.Database.GetDbConnection();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT StoryId, Headline, CategoryId,
                   SourceCount, ReadCount, LatestPublishedAt
            FROM dbo.vw_TrendingStories;
            """;

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new TrendingRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.GetInt32(3),
                reader.GetInt64(4),
                reader.IsDBNull(5)
                    ? null
                    : reader.GetFieldValue<DateTimeOffset>(5)));
        }

        return results;
    }

    private static async Task<List<CategoryRow>>
        ReadReaderTopCategoriesAsync(
            NewsSnapDbContext db,
            Guid readerId)
    {
        var results = new List<CategoryRow>();
        var connection = db.Database.GetDbConnection();

        await using var command = connection.CreateCommand();
        command.CommandText = "dbo.sp_ReaderTopCategories";
        command.CommandType = CommandType.StoredProcedure;

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@ReaderId";
        parameter.Value = readerId;
        parameter.DbType = DbType.Guid;
        command.Parameters.Add(parameter);

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new CategoryRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetInt64(2)));
        }

        return results;
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var databaseName = $"NewsSnapTrending_{Guid.NewGuid():N}";

        var masterBuilder = new SqlConnectionStringBuilder(
            fixture.ConnectionString)
        {
            InitialCatalog = "master"
        };

        await using (var connection = new SqlConnection(
            masterBuilder.ConnectionString))
        {
            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";

            await command.ExecuteNonQueryAsync();
        }

        var databaseBuilder = new SqlConnectionStringBuilder(
            fixture.ConnectionString)
        {
            InitialCatalog = databaseName
        };

        return databaseBuilder.ConnectionString;
    }

    private static WebApplicationFactory<Program> CreateFactory(
        string connectionString)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Default"] = connectionString,
                            ["Llm:Provider"] = "Fake"
                        });
                });

                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<NewsSnapDbContext>();
                    services.RemoveAll<DbContextOptions<NewsSnapDbContext>>();

                    services.AddDbContext<NewsSnapDbContext>(
                        options => options.UseSqlServer(connectionString));
                });
            });
    }

    private sealed record TrendingRow(
        Guid StoryId,
        string Headline,
        Guid? CategoryId,
        int SourceCount,
        long ReadCount,
        DateTimeOffset? LatestPublishedAt);

    private sealed record CategoryRow(
        Guid CategoryId,
        string CategoryName,
        long ViewCount);
}