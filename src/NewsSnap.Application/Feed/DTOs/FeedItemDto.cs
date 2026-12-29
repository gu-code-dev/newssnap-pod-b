namespace NewsSnap.Application.Feed.DTOs;

public sealed record FeedItemDto(
    Guid StoryId,
    string Headline,
    Guid? CategoryId,
    DateTimeOffset PublishedAt,
    int ArticleCount,
    IReadOnlyList<string> Sources,
    string? SnapText);