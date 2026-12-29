namespace NewsSnap.Application.Feed.DTOs;

public sealed record FeedPageDto(
    IReadOnlyList<FeedItemDto> Items,
    string? NextCursor,
    bool HasMore);
