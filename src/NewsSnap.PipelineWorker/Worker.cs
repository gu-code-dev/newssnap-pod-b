using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NewsSnap.PipelineWorker.Data;
using NewsSnap.PipelineWorker.Models;
using NewsSnap.PipelineWorker.Services;

namespace NewsSnap.PipelineWorker;

public sealed class Worker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<Worker> _logger;

    public Worker(IServiceScopeFactory scopeFactory, ILogger<Worker> logger)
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
            _logger.LogInformation("Worker stopping due to cancellation.");
        }
    }

    private async Task RunIngestPassAsync(List<RssSource> sources, CancellationToken stoppingToken)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();

            var rssFeedService = scope.ServiceProvider.GetRequiredService<RssFeedService>();
            var repository = scope.ServiceProvider.GetRequiredService<PipelineDbContext>(); // Replace with your repository interface/class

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

                    // If you don't have a repository interface yet, persist via your DbContext
                    // or log the count while wiring up EF Core/repository persistence:
                    _logger.LogInformation(
                        "Fetched {Count} articles from {SourceName}.",
                        articles.Count,
                        source.Name);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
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
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RSS ingest pass failed.");
        }
    }

    private static async Task<List<RssSource>> LoadSourcesAsync(CancellationToken ct)
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "sources.json");

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"RSS sources configuration not found at '{path}'.", path);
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