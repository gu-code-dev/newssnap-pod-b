using NewsSnap.Application.Feed.DTOs;

namespace NewsSnap.Application.Feed.Interfaces;

public interface IFeedService
{
    Task<FeedPageDto> GetFeedAsync(
        Guid? categoryId,
        string? language,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}