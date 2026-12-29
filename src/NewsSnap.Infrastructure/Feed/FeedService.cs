
using Microsoft.EntityFrameworkCore;
using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;
using NewsSnap.Domain.Enums;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Feed;

public sealed class FeedService : IFeedService
{
    private readonly NewsSnapDbContext _dbContext;

    public FeedService(NewsSnapDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<FeedPageDto> GetFeedAsync(
        Guid? categoryId,
        string? language,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            language = language.Trim().ToLowerInvariant();
        }

        // Find the latest publication date for each story.
        var latestArticles = _dbContext.Articles
            .AsNoTracking()
            .Where(article => article.StoryId != null)
            .GroupBy(article => article.StoryId!.Value)
            .Select(group => new
            {
                StoryId = group.Key,
                PublishedAt = group.Max(
                    article => article.PublishedAt)
            });

        // Only return stories that are ready.
        var query =
            from story in _dbContext.Stories.AsNoTracking()
            join latest in latestArticles
                on story.Id equals latest.StoryId
            where story.Status == StoryStatus.Ready
            select new
            {
                Story = story,
                latest.PublishedAt
            };

        if (categoryId.HasValue)
        {
            query = query.Where(
                item => item.Story.CategoryId == categoryId);
        }

        // Filter stories by available Snap language.
        if (!string.IsNullOrWhiteSpace(language))
        {
            query = query.Where(item =>
                _dbContext.Snaps.Any(snap =>
                    snap.StoryId == item.Story.Id &&
                    snap.Language == language));
        }

        // Apply cursor pagination.
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            var (cursorDate, cursorStoryId) = DecodeCursor(cursor);

            query = query.Where(item =>
                item.PublishedAt < cursorDate ||
                (item.PublishedAt == cursorDate &&
                 item.Story.Id.CompareTo(cursorStoryId) < 0));
        }

        var results = await query
            .OrderByDescending(item => item.PublishedAt)
            .ThenByDescending(item => item.Story.Id)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        var hasMore = results.Count > pageSize;

        var pageResults = results
            .Take(pageSize)
            .ToList();

        var storyIds = pageResults
            .Select(item => item.Story.Id)
            .ToList();

        // Get source names for the selected stories.
        var sourceRows = await (
            from article in _dbContext.Articles.AsNoTracking()
            join source in _dbContext.Sources.AsNoTracking()
                on article.SourceId equals source.Id
            where article.StoryId.HasValue &&
                  storyIds.Contains(article.StoryId.Value)
            select new
            {
                StoryId = article.StoryId!.Value,
                SourceName = source.Name
            })
            .ToListAsync(cancellationToken);

        // Get actual article counts from the database.
        var articleCounts = await _dbContext.Articles
            .AsNoTracking()
            .Where(article =>
                article.StoryId.HasValue &&
                storyIds.Contains(article.StoryId.Value))
            .GroupBy(article => article.StoryId!.Value)
            .Select(group => new
            {
                StoryId = group.Key,
                Count = group.Count()
            })
            .ToDictionaryAsync(
                item => item.StoryId,
                item => item.Count,
                cancellationToken);

        // Get Snap text for the selected stories.
        var snapRows = await _dbContext.Snaps
            .AsNoTracking()
            .Where(snap =>
                storyIds.Contains(snap.StoryId) &&
                (language == null || snap.Language == language))
            .Select(snap => new
            {
                snap.StoryId,
                snap.Text
            })
            .ToListAsync(cancellationToken);

        var items = pageResults.Select(item =>
        {
            var sources = sourceRows
                .Where(source => source.StoryId == item.Story.Id)
                .Select(source => source.SourceName)
                .Distinct()
                .ToList();

            var snapText = snapRows
                .FirstOrDefault(snap =>
                    snap.StoryId == item.Story.Id)?.Text;

            var articleCount = articleCounts.TryGetValue(
                item.Story.Id,
                out var count)
                ? count
                : 0;

            return new FeedItemDto(
                item.Story.Id,
                item.Story.Headline.Value,
                item.Story.CategoryId,
                item.PublishedAt,
                articleCount,
                sources,
                snapText);
        }).ToList();

        string? nextCursor = null;

        if (hasMore && pageResults.Count > 0)
        {
            var lastItem = pageResults[^1];

            nextCursor = EncodeCursor(
                lastItem.PublishedAt,
                lastItem.Story.Id);
        }

        return new FeedPageDto(
            items,
            nextCursor,
            hasMore);
    }

    private static string EncodeCursor(
        DateTimeOffset publishedAt,
        Guid storyId)
    {
        var value =
            $"{publishedAt.UtcDateTime.Ticks}:{storyId:N}";

        return Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes(value));
    }

    private static (DateTimeOffset PublishedAt, Guid StoryId)
        DecodeCursor(string cursor)
    {
        try
        {
            var value = System.Text.Encoding.UTF8.GetString(
                Convert.FromBase64String(cursor));

            var parts = value.Split(':');

            if (parts.Length != 2 ||
                !long.TryParse(parts[0], out var ticks) ||
                !Guid.TryParseExact(parts[1], "N", out var storyId))
            {
                throw new FormatException();
            }

            var date = new DateTimeOffset(
                new DateTime(ticks, DateTimeKind.Utc));

            return (date, storyId);
        }
        catch (Exception exception)
            when (exception is FormatException ||
                  exception is ArgumentException)
        {
            throw new ArgumentException(
                "The supplied cursor is invalid.",
                nameof(cursor));
        }
    }
}
