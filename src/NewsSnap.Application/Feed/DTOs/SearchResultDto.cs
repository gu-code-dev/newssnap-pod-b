namespace NewsSnap.Application.Feed.DTOs;

public sealed record SearchResultDto(
    Guid StoryId,
    string Headline,
    DateTimeOffset PublishedAt,
    int Rank,
    IReadOnlyList<string> Sources,
    string? SnapText);
