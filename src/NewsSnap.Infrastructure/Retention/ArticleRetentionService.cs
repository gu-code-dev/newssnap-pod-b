
using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Retention;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Retention;

public sealed class ArticleRetentionService(
    NewsSnapDbContext dbContext) : IArticleRetentionService
{
    private const int BatchSize = 1000;

    public async Task<int> ClearExpiredExtractsAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default)
    {
        var totalCleared = 0;

        while (true)
        {
            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            var articleIds = await dbContext.Articles
                .Where(article =>
                    article.PublishedAt < cutoff &&
                    article.Extract != null)
                .OrderBy(article => article.PublishedAt)
                .ThenBy(article => article.Id)
                .Select(article => article.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (articleIds.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                break;
            }

            var cleared = await dbContext.Articles
                .Where(article =>
                    articleIds.Contains(article.Id) &&
                    article.PublishedAt < cutoff &&
                    article.Extract != null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        article => article.Extract,
                        (string?)null),
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            totalCleared += cleared;
        }

        return totalCleared;
    }
}