using NewsSnap.Application.Feed.DTOs;

namespace NewsSnap.Application.Feed.Interfaces;

public interface IStorySearchService
{
    Task<IReadOnlyList<SearchResultDto>> SearchAsync(
        string query,
        string? language,
        int pageSize,
        CancellationToken cancellationToken = default);
}