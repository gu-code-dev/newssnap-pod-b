
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NewsSnap.Domain.Entities;
using NewsSnap.Infrastructure.Persistence;
using NewsSnap.PipelineWorker.Models;
using NewsSnap.PipelineWorker.Services;

namespace NewsSnap.PipelineWorker;

public sealed class RssIngestWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RssIngestWorker> _logger;

    public RssIngestWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<RssIngestWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        List<RssSource> sources;

        try
        {
            sources = await LoadSourcesAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to load RSS sources on startup.");
            throw;
        }

        _logger.LogInformation(
            "Loaded {SourceCount} RSS sources. Running initial ingest pass.",
            sources.Count);

        await RunIngestPassAsync(sources, stoppingToken);

        using var timer = new PeriodicTimer(PollInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunIngestPassAsync(sources, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("RssIngestWorker stopping due to cancellation.");
        }
    }

    private async Task RunIngestPassAsync(
        List<RssSource> sources,
        CancellationToken stoppingToken)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();

            var rssFeedService =
                scope.ServiceProvider.GetRequiredService<RssFeedService>();

            var dbContext =
                scope.ServiceProvider.GetRequiredService<NewsSnapDbContext>();

            var allSources = await dbContext.Sources
                .AsNoTracking()
                .ToListAsync(stoppingToken);

            foreach (var source in sources)
            {
                stoppingToken.ThrowIfCancellationRequested();

                try
                {
                    var articles = await rssFeedService.FetchAsync(
                        source.Name,
                        source.Url,
                        source.Language,
                        source.Category,
                        stoppingToken);

                    var hasFeedUri = Uri.TryCreate(
                        source.Url,
                        UriKind.Absolute,
                        out var feedUri);

                    var sourceEntity = allSources.FirstOrDefault(s =>
                        string.Equals(
                            s.Name,
                            source.Name,
                            StringComparison.OrdinalIgnoreCase) ||
                        (hasFeedUri && s.FeedUrl == feedUri));

                    if (sourceEntity is null)
                    {
                        throw new InvalidOperationException(
                            $"Source '{source.Name}' ({source.Url}) was not found in dbo.Sources.");
                    }

                    var savedCount = 0;
                    var skippedCount = 0;

                    foreach (var fetchedArticle in articles)
                    {
                        stoppingToken.ThrowIfCancellationRequested();

                        var rawLink = fetchedArticle.Link?.Trim();

                        if (string.IsNullOrWhiteSpace(rawLink) ||
                            !Uri.TryCreate(
                                rawLink,
                                UriKind.Absolute,
                                out var parsedUri) ||
                            (parsedUri.Scheme != Uri.UriSchemeHttp &&
                             parsedUri.Scheme != Uri.UriSchemeHttps))
                        {
                            skippedCount++;
                            continue;
                        }

                        var exists = await dbContext.Articles
                            .AsNoTracking()
                            .AnyAsync(
                                a => a.Link == parsedUri,
                                stoppingToken);

                        if (exists)
                        {
                            skippedCount++;
                            continue;
                        }

                        var title = string.IsNullOrWhiteSpace(
                            fetchedArticle.Headline)
                            ? source.Name
                            : fetchedArticle.Headline.Trim();

                        var language = string.IsNullOrWhiteSpace(
                            fetchedArticle.Language)
                            ? (string.IsNullOrWhiteSpace(source.Language)
                                ? "en"
                                : source.Language)
                            : fetchedArticle.Language.Trim();

                        var publishedAt = fetchedArticle.PublishedAt == default
                            ? DateTimeOffset.UtcNow
                            : fetchedArticle.PublishedAt;

                        // Use the cleaned extract received from RssFeedService.
                        var cleanedText = fetchedArticle.Extract ?? string.Empty;

                        var normalizedText = string.Join(
                            " ",
                            cleanedText.Split(
                                (char[]?)null,
                                StringSplitOptions.RemoveEmptyEntries));

                        // Use the title as a fallback when the RSS feed has no summary.
                        var extract = string.IsNullOrWhiteSpace(normalizedText)
                            ? title
                            : normalizedText;

                        // Keep the extract within 300 characters.
                        if (extract.Length > 300)
                        {
                            extract = extract[..300].TrimEnd();
                        }

                        var entity = Article.Ingest(
                            sourceEntity.Id,
                            title,
                            extract,
                            parsedUri.AbsoluteUri,
                            language,
                            publishedAt,
                            DateTimeOffset.UtcNow);

                        dbContext.Articles.Add(entity);

                        await dbContext.SaveChangesAsync(stoppingToken);

                        savedCount++;
                    }

                    _logger.LogInformation(
                        "Fetched {FetchedCount} articles from {SourceName} (saved {SavedCount}, skipped {SkippedCount}).",
                        articles.Count,
                        source.Name,
                        savedCount,
                        skippedCount);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to ingest source {SourceName} ({SourceUrl}).",
                        source.Name,
                        source.Url);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RSS ingest pass failed.");
        }
    }

    private static async Task<List<RssSource>> LoadSourcesAsync(
        CancellationToken ct)
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "sources.json");

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"RSS sources configuration not found at '{path}'.",
                path);
        }

        var json = await File.ReadAllTextAsync(path, ct);

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        return JsonSerializer.Deserialize<List<RssSource>>(json, options)
               ?? new List<RssSource>();
    }
}