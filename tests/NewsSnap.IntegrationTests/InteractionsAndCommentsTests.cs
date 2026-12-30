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

using NewsSnap.Application.Comments;
using NewsSnap.Application.Interactions;
using NewsSnap.Domain.Entities;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.IntegrationTests;

public sealed class InteractionsAndCommentsTests : IClassFixture<SqlServerFixture>
{
    private static readonly Guid SourceId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    private readonly SqlServerFixture fixture;

    public InteractionsAndCommentsTests(SqlServerFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Like_Twice_ChangesNothing()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        var body = new InteractionRequest(readerId, storyId);

        var first = await client.PostAsJsonAsync("/api/v1/interactions/like", body);
        var second = await client.PostAsJsonAsync("/api/v1/interactions/like", body);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        var counts = await GetCountsAsync(client, storyId);
        Assert.Equal(1, counts.Likes);
    }

    [Fact]
    public async Task Unlike_Twice_ChangesNothing()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/interactions/like", new InteractionRequest(readerId, storyId));

        var url = $"/api/v1/interactions/like?readerId={readerId}&storyId={storyId}";
        var first = await client.DeleteAsync(url);
        var second = await client.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        var counts = await GetCountsAsync(client, storyId);
        Assert.Equal(0, counts.Likes);
    }

    [Fact]
    public async Task LikeAndBookmark_AreCountedSeparately()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        var body = new InteractionRequest(readerId, storyId);
        await client.PostAsJsonAsync("/api/v1/interactions/like", body);
        await client.PostAsJsonAsync("/api/v1/interactions/bookmark", body);

        var counts = await GetCountsAsync(client, storyId);
        Assert.Equal(1, counts.Likes);
        Assert.Equal(1, counts.Bookmarks);
    }

    [Fact]
    public async Task Like_UnknownStory_Returns404()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, _) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/interactions/like",
            new InteractionRequest(readerId, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemovedComment_DisappearsEverywhere()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        var good = await CreateCommentAsync(client, storyId, readerId, "good summary");
        var spam = await CreateCommentAsync(client, storyId, readerId, "buy cheap followers");

        var remove = await client.DeleteAsync($"/api/v1/comments/{spam.Id}");
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        var page = await client.GetFromJsonAsync<CommentPageDto>(
            $"/api/v1/stories/{storyId}/comments?page=1&pageSize=20");
        var only = Assert.Single(page!.Items);
        Assert.Equal(good.Id, only.Id);
        Assert.Equal(1, page.TotalCount);

        var getRemoved = await client.GetAsync($"/api/v1/comments/{spam.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getRemoved.StatusCode);

        var removeAgain = await client.DeleteAsync($"/api/v1/comments/{spam.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removeAgain.StatusCode);
    }

    [Fact]
    public async Task Comments_ArePaged()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        for (var i = 1; i <= 3; i++)
            await CreateCommentAsync(client, storyId, readerId, $"comment {i}");

        var page1 = await client.GetFromJsonAsync<CommentPageDto>(
            $"/api/v1/stories/{storyId}/comments?page=1&pageSize=2");
        var page2 = await client.GetFromJsonAsync<CommentPageDto>(
            $"/api/v1/stories/{storyId}/comments?page=2&pageSize=2");

        Assert.Equal(2, page1!.Items.Count);
        Assert.Single(page2!.Items);
        Assert.Equal(3, page1.TotalCount);
    }

    [Fact]
    public async Task EmptyComment_Returns400()
    {
        using var factory = CreateFactory(await CreateDatabaseAsync());
        var (readerId, storyId) = await SeedAsync(factory);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/stories/{storyId}/comments",
            new CreateCommentRequest(readerId, ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<InteractionCountsDto> GetCountsAsync(HttpClient client, Guid storyId)
    {
        var counts = await client.GetFromJsonAsync<InteractionCountsDto>(
            $"/api/v1/interactions/counts?storyId={storyId}");
        return counts!;
    }

    private static async Task<CommentDto> CreateCommentAsync(
        HttpClient client, Guid storyId, Guid readerId, string text)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/stories/{storyId}/comments",
            new CreateCommentRequest(readerId, text));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CommentDto>())!;
    }

    private static async Task<(Guid ReaderId, Guid StoryId)> SeedAsync(
        WebApplicationFactory<Program> factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NewsSnapDbContext>();

        await db.Database.MigrateAsync();

        var reader = Reader.Create("Asha", "en");
        var article = Article.Ingest(
            SourceId,
            "RBI holds rates",
            $"https://example.test/articles/{Guid.NewGuid():N}",
            "en",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var story = Story.StartFrom(article);

        db.Readers.Add(reader);
        db.Stories.Add(story);
        await db.SaveChangesAsync();

        return (reader.Id, story.Id);
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var databaseName = $"NewsSnapInteractions_{Guid.NewGuid():N}";

        var masterBuilder = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = "master"
        };

        await using (var connection = new SqlConnection(masterBuilder.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync();
        }

        var databaseBuilder = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = databaseName
        };

        return databaseBuilder.ConnectionString;
    }

    private static WebApplicationFactory<Program> CreateFactory(string connectionString)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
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