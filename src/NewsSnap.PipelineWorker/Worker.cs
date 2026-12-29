
using NewsSnap.Application.Retention;

namespace NewsSnap.PipelineWorker;

public sealed class Worker(
    ILogger<Worker> logger,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration) : BackgroundService
{
    private static readonly TimeSpan ExecutionInterval =
        TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var retentionDays = configuration.GetValue<int?>("RETENTION_DAYS");

        if (retentionDays is null or <= 0)
        {
            throw new InvalidOperationException(
                "RETENTION_DAYS must be configured with a positive value.");
        }

        logger.LogInformation(
            "Article retention worker started. Retention period: {RetentionDays} days.",
            retentionDays.Value);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();

                var retentionService = scope.ServiceProvider
                    .GetRequiredService<IArticleRetentionService>();

                var cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays.Value);

                var cleared = await retentionService.ClearExpiredExtractsAsync(
                    cutoff,
                    stoppingToken);

                logger.LogInformation(
                    "Article retention completed. Cleared {Count} extracts older than {Cutoff}.",
                    cleared,
                    cutoff);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Article retention execution failed.");
            }

            await Task.Delay(ExecutionInterval, stoppingToken);
        }
    }
}