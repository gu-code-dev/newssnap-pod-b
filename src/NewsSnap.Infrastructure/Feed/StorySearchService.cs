
using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;
using NewsSnap.Domain.Enums;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Feed;

public sealed class StorySearchService : IStorySearchService
{
    private readonly NewsSnapDbContext _dbContext;

    public StorySearchService(NewsSnapDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SearchResultDto>> SearchAsync(
        string query,
        string? language,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Search query is required.");

        if (pageSize < 1 || pageSize > 100)
            throw new ArgumentOutOfRangeException(nameof(pageSize));

        // Remove existing quotes and build an AND search expression.
        var searchTerms = query
            .Replace("\"", string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (searchTerms.Length == 0)
            throw new ArgumentException("Search query must contain a search term.");

        var fullTextQuery = string.Join(
            " AND ",
            searchTerms.Select(term => $"\"{term}\""));

        if (!string.IsNullOrWhiteSpace(language))
            language = language.Trim().ToLowerInvariant();

        // Search in Headline and Extract using SQL Server Full-Text Search.
        var searchHits = await _dbContext.Database
            .SqlQuery<SearchHit>($"""
                SELECT
                    a.StoryId,
                    MAX(COALESCE(headline.[RANK], 0)) AS HeadlineRank,
                    MAX(COALESCE(extracted.[RANK], 0)) AS ExtractRank
                FROM dbo.Articles AS a
                LEFT JOIN CONTAINSTABLE(
                    dbo.Articles, Headline, {fullTextQuery}
                ) AS headline
                    ON a.Id = headline.[KEY]
                LEFT JOIN CONTAINSTABLE(
                    dbo.Articles, Extract, {fullTextQuery}
                ) AS extracted
                    ON a.Id = extracted.[KEY]
                WHERE a.StoryId IS NOT NULL
                  AND (
                      headline.[KEY] IS NOT NULL
                      OR extracted.[KEY] IS NOT NULL
                  )
                GROUP BY a.StoryId
                """)
            .ToListAsync(cancellationToken);

        // Headline matches come first, followed by the highest rank.
        var rankedHits = searchHits
            .OrderByDescending(hit => hit.HeadlineRank > 0)
            .ThenByDescending(hit => Math.Max(
                hit.HeadlineRank,
                hit.ExtractRank))
            .ToList();

        var storyIds = rankedHits
            .Select(hit => hit.StoryId)
            .ToList();

        var stories = await _dbContext.Stories
            .AsNoTracking()
            .Where(story =>
                storyIds.Contains(story.Id) &&
                story.Status == StoryStatus.Ready)
            .ToListAsync(cancellationToken);

        var articles = await _dbContext.Articles
            .AsNoTracking()
            .Where(article =>
                article.StoryId.HasValue &&
                storyIds.Contains(article.StoryId.Value))
            .ToListAsync(cancellationToken);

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

        var snaps = await _dbContext.Snaps
            .AsNoTracking()
            .Where(snap =>
                storyIds.Contains(snap.StoryId) &&
                (language == null || snap.Language == language))
            .ToListAsync(cancellationToken);

        var results = rankedHits
            .Select(hit =>
            {
                var story = stories.FirstOrDefault(
                    item => item.Id == hit.StoryId);

                if (story == null)
                    return null;

                var storyArticles = articles
                    .Where(article => article.StoryId == hit.StoryId)
                    .ToList();

                var publishedAt = storyArticles
                    .Max(article => article.PublishedAt);

                var sources = sourceRows
                    .Where(source => source.StoryId == hit.StoryId)
                    .Select(source => source.SourceName)
                    .Distinct()
                    .ToList();

                var snapText = snaps
                    .FirstOrDefault(snap =>
                        snap.StoryId == hit.StoryId)?.Text;

                return new SearchResultDto(
                    story.Id,
                    story.Headline.Value,
                    publishedAt,
                    Math.Max(hit.HeadlineRank, hit.ExtractRank),
                    sources,
                    snapText);
            })
            .Where(result => result != null)
            .Take(pageSize)
            .Cast<SearchResultDto>()
            .ToList();

        return results;
    }

    private sealed class SearchHit
    {
        public Guid StoryId { get; set; }

        public int HeadlineRank { get; set; }

        public int ExtractRank { get; set; }
    }
}