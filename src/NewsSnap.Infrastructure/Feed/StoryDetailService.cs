using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Feed;

public sealed class StoryDetailService : IStoryDetailService
{
    private readonly NewsSnapDbContext _dbContext;

    public StoryDetailService(NewsSnapDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<StoryDetailDto?> GetByIdAsync(
        Guid storyId,
        CancellationToken cancellationToken = default)
    {
        // Find the requested story.
        var story = await _dbContext.Stories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == storyId,
                cancellationToken);

        if (story == null)
        {
            return null;
        }

        // Get all articles linked to this story.
        var articles = await _dbContext.Articles
            .AsNoTracking()
            .Where(article => article.StoryId == storyId)
            .ToListAsync(cancellationToken);

        var publishedAt = articles.Count > 0
            ? articles.Max(article => article.PublishedAt)
            : (DateTimeOffset?)null;

        // Get source names linked through articles.
        var sources = await (
            from article in _dbContext.Articles.AsNoTracking()
            join source in _dbContext.Sources.AsNoTracking()
                on article.SourceId equals source.Id
            where article.StoryId == storyId
            select source.Name
        )
        .Distinct()
        .ToListAsync(cancellationToken);

        // Get all language-specific snaps.
        var snaps = await _dbContext.Snaps
            .AsNoTracking()
            .Where(snap => snap.StoryId == storyId)
            .Select(snap => new StorySnapDto(
                snap.Language,
                snap.Text))
            .ToListAsync(cancellationToken);

        return new StoryDetailDto(
            story.Id,
            story.Headline.Value,
            story.CategoryId,
            publishedAt ?? DateTimeOffset.MinValue,
            articles.Count,
            sources,
            snaps);
    }
}