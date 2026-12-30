
using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Domain.Entities;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.IntegrationTests;

public sealed class FeedApiTests : IClassFixture<SqlServerFixture>
{
    private static readonly Guid SourceId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    private readonly SqlServerFixture fixture;

    public FeedApiTests(SqlServerFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Feed_ReturnsCorrectArticleCountAndCursorPagination()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<NewsSnapDbContext>();

            await db.Database.MigrateAsync();

            var publishedAt = DateTimeOffset.UtcNow;

            for (var index = 1; index <= 3; index++)
            {
                var article = Article.Ingest(
                    SourceId,
                    $"Feed pagination test story {index}",
                    $"https://example.test/feed-test/{Guid.NewGuid():N}",
                    "en",
                    publishedAt,
                    DateTimeOffset.UtcNow);

                var story = Story.StartFrom(article);
                story.MarkReady(DateTimeOffset.UtcNow);

                db.Stories.Add(story);
            }

            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();

        var firstResponse = await client.GetAsync(
            "/api/v1/feed?pageSize=2");

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var firstPage = await firstResponse.Content
            .ReadFromJsonAsync<FeedPageDto>();

        Assert.NotNull(firstPage);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.True(firstPage.HasMore);
        Assert.False(string.IsNullOrWhiteSpace(firstPage.NextCursor));

        Assert.All(
            firstPage.Items,
            item => Assert.Equal(1, item.ArticleCount));

        var cursor = Uri.EscapeDataString(firstPage.NextCursor!);

        var secondResponse = await client.GetAsync(
            $"/api/v1/feed?pageSize=2&cursor={cursor}");

        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var secondPage = await secondResponse.Content
            .ReadFromJsonAsync<FeedPageDto>();

        Assert.NotNull(secondPage);
        Assert.Single(secondPage.Items);
        Assert.False(secondPage.HasMore);

        var allStoryIds = firstPage.Items
            .Select(item => item.StoryId)
            .Concat(secondPage.Items.Select(item => item.StoryId))
            .ToList();

        Assert.Equal(3, allStoryIds.Count);
        Assert.Equal(3, allStoryIds.Distinct().Count());
    }

    [Fact]
    public async Task StoryDetails_ReturnsSourcesAndSnaps()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);

        Guid storyId;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<NewsSnapDbContext>();

            await db.Database.MigrateAsync();

            var article = Article.Ingest(
                SourceId,
                "Story details integration test",
                $"https://example.test/story-test/{Guid.NewGuid():N}",
                "en",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow);

            var story = Story.StartFrom(article);
            story.MarkReady(DateTimeOffset.UtcNow);

            storyId = story.Id;

            db.Stories.Add(story);

            db.Snaps.Add(
                Snap.Create(
                    storyId,
                    "hi",
                    "Yeh Hindi news summary hai."));

            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();

        var response = await client.GetAsync(
            $"/api/v1/stories/{storyId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<StoryDetailDto>();

        Assert.NotNull(result);
        Assert.Equal(storyId, result.StoryId);
        Assert.Equal(1, result.ArticleCount);
        Assert.Contains("BBC Hindi", result.Sources);

        Assert.Contains(
            result.Snaps,
            snap => snap.Language == "hi" &&
                    snap.Text == "Yeh Hindi news summary hai.");
    }

    [Fact]
    public async Task Search_WithTwoWordQuery_ReturnsOk()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<NewsSnapDbContext>();

            await db.Database.MigrateAsync();
        }

        var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/v1/search?q=heavy%20rain");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var results = await response.Content
            .ReadFromJsonAsync<List<SearchResultDto>>();

        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Fact]
    public async Task Search_HeadlineMatchAppearsBeforeExtractMatch()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);

        Guid headlineStoryId;
        Guid extractStoryId;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<NewsSnapDbContext>();

            await db.Database.MigrateAsync();

            var headlineArticle = Article.Ingest(
                SourceId,
                "Heavy rain causes flooding",
                "Weather conditions continue across the region.",
                $"https://example.test/headline/{Guid.NewGuid():N}",
                "en",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow);

            var extractArticle = Article.Ingest(
                SourceId,
                "Weather update across the region",
                "Heavy rain causes flooding in several areas.",
                $"https://example.test/extract/{Guid.NewGuid():N}",
                "en",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow);

            var headlineStory = Story.StartFrom(headlineArticle);
            headlineStory.MarkReady(DateTimeOffset.UtcNow);

            var extractStory = Story.StartFrom(extractArticle);
            extractStory.MarkReady(DateTimeOffset.UtcNow);

            headlineStoryId = headlineStory.Id;
            extractStoryId = extractStory.Id;

            db.Stories.AddRange(headlineStory, extractStory);

            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();

        List<SearchResultDto>? results = null;

        for (var attempt = 0; attempt < 30; attempt++)
        {
            var response = await client.GetAsync(
                "/api/v1/search?q=heavy%20rain");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            results = await response.Content
                .ReadFromJsonAsync<List<SearchResultDto>>();

            if (results?.Count == 2)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        Assert.NotNull(results);
        Assert.Equal(2, results.Count);

        Assert.Equal(headlineStoryId, results[0].StoryId);
        Assert.Equal(extractStoryId, results[1].StoryId);
    }

    [Fact]
    public async Task Feed_WithInvalidCursor_ReturnsBadRequest()
    {
        var connectionString = await CreateDatabaseAsync();

        using var factory = CreateFactory(connectionString);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<NewsSnapDbContext>();

            await db.Database.MigrateAsync();
        }

        var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/v1/feed?cursor=invalid");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var databaseName = $"NewsSnapFeed_{Guid.NewGuid():N}";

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
}