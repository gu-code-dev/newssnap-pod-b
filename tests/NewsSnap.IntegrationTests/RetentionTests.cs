using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NewsSnap.Domain.Entities;
using NewsSnap.Infrastructure.Persistence;
using NewsSnap.Infrastructure.Retention;

using Testcontainers.MsSql;

namespace NewsSnap.IntegrationTests;

public sealed class RetentionTests : IClassFixture<SqlServerFixture>
{
    private static readonly Guid SourceId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    private readonly SqlServerFixture fixture;

    public RetentionTests(SqlServerFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task ClearExpiredExtracts_PreservesArticlesLinksAndStories()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<NewsSnapDbContext>();

        await db.Database.MigrateAsync();

        var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
        var articles = CreateOldArticles(cutoff, 2500);

        var story = Story.StartFrom(articles[0]);

        foreach (var article in articles.Skip(1))
        {
            story.AddArticle(article);
        }

        db.Stories.Add(story);

        var recentArticle = Article.Ingest(
            SourceId,
            "Recent article",
            "https://example.test/articles/recent",
            "en",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        db.Articles.Add(recentArticle);

        await db.SaveChangesAsync();

        var originalLinks = articles
            .Select(article => article.Link.ToString())
            .OrderBy(link => link)
            .ToArray();

        var service = new ArticleRetentionService(db);

        var cleared = await service.ClearExpiredExtractsAsync(cutoff);

        Assert.Equal(2500, cleared);

        db.ChangeTracker.Clear();

        var storedArticles = await db.Articles
            .AsNoTracking()
            .OrderBy(article => article.PublishedAt)
            .ToListAsync();

        Assert.Equal(2501, storedArticles.Count);

        var expiredArticles = storedArticles
            .Where(article => article.PublishedAt < cutoff)
            .ToList();

        Assert.Equal(2500, expiredArticles.Count);

        Assert.All(
            expiredArticles,
            article => Assert.Null(article.Extract));

        var storedRecentArticle = Assert.Single(
            storedArticles,
            article => article.PublishedAt >= cutoff);

        Assert.NotNull(storedRecentArticle.Extract);

        var storedLinks = expiredArticles
            .Select(article => article.Link.ToString())
            .OrderBy(link => link)
            .ToArray();

        Assert.Equal(originalLinks, storedLinks);

        var storedStory = await db.Stories
            .AsNoTracking()
            .Include(story => story.Articles)
            .SingleAsync();

        Assert.Equal(2500, storedStory.Articles.Count);

        Assert.All(
            storedStory.Articles,
            article => Assert.Equal(storedStory.Id, article.StoryId));
    }

    [Fact]
    public async Task ClearExpiredExtracts_WhenSecondBatchFails_RollsBackThatBatch()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<NewsSnapDbContext>();

        await db.Database.MigrateAsync();

        var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
        var articles = CreateOldArticles(cutoff, 2500);

        var story = Story.StartFrom(articles[0]);

        foreach (var article in articles.Skip(1))
        {
            story.AddArticle(article);
        }

        db.Stories.Add(story);
        await db.SaveChangesAsync();

        var failureArticleId = articles[1500].Id;

        var triggerSql = string.Concat(
            """
            CREATE TRIGGER TR_RetentionTestFailure
            ON dbo.Articles
            AFTER UPDATE
            AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS
                (
                    SELECT 1
                    FROM inserted i
                    INNER JOIN deleted d ON d.Id = i.Id
                    WHERE i.Id = '
            """,
            failureArticleId.ToString("D"),
            """
            '
                      AND d.Extract IS NOT NULL
                      AND i.Extract IS NULL
                )
                BEGIN
                    THROW 51000, 'Intentional retention test failure', 1;
                END
            END;
            """);

        await db.Database.ExecuteSqlRawAsync(triggerSql);

        var service = new ArticleRetentionService(db);

        await Assert.ThrowsAnyAsync<Exception>(
            () => service.ClearExpiredExtractsAsync(cutoff));

        db.ChangeTracker.Clear();

        var results = await db.Articles
            .AsNoTracking()
            .OrderBy(article => article.PublishedAt)
            .ToListAsync();

        Assert.Equal(2500, results.Count);

        // The first batch was committed.
        Assert.All(
            results.Take(1000),
            article => Assert.Null(article.Extract));

        // The second batch was rolled back.
        Assert.All(
            results.Skip(1000),
            article => Assert.NotNull(article.Extract));

        await db.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER TR_RetentionTestFailure;");
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var databaseName = $"NewsSnapRetention_{Guid.NewGuid():N}";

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

                    services.AddDbContext<NewsSnapDbContext>(options =>
                        options.UseSqlServer(connectionString));
                });
            });
    }

    private static List<Article> CreateOldArticles(
        DateTimeOffset cutoff,
        int count)
    {
        return Enumerable.Range(0, count)
            .Select(index =>
            {
                var publishedAt = cutoff.AddDays(-1).AddTicks(index);

                return Article.Ingest(
                    SourceId,
                    $"Retention test article {index}",
                    $"https://example.test/articles/{index}",
                    "en",
                    publishedAt,
                    DateTimeOffset.UtcNow);
            })
            .ToList();
    }
}

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer container =
        new MsSqlBuilder("newssnap-sqlserver:2022-fts")
            .WithPassword("NewsSnap_Test_123!Secure")
            .Build();

    public string ConnectionString => container.GetConnectionString();

    public Task InitializeAsync()
    {
        return container.StartAsync();
    }

    public Task DisposeAsync()
    {
        return container.DisposeAsync().AsTask();
    }
}