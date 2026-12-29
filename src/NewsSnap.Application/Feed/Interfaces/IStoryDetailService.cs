using NewsSnap.Application.Feed.DTOs;

namespace NewsSnap.Application.Feed.Interfaces;

public interface IStoryDetailService
{
    Task<StoryDetailDto?> GetByIdAsync(
        Guid storyId,
        CancellationToken cancellationToken = default);
}