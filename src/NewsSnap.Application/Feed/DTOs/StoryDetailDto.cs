namespace NewsSnap.Application.Feed.DTOs;

public sealed record StoryDetailDto(
    Guid StoryId,
    string Headline,
    Guid? CategoryId,
    DateTimeOffset PublishedAt,
    int ArticleCount,
    IReadOnlyList<string> Sources,
    IReadOnlyList<StorySnapDto> Snaps);

public sealed record StorySnapDto(
    string Language,
    string Text);