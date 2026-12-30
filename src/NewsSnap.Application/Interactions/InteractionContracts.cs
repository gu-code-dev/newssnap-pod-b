namespace NewsSnap.Application.Interactions;

public sealed record InteractionRequest(Guid ReaderId, Guid StoryId);

public sealed record InteractionCountsDto(Guid StoryId, int Likes, int Bookmarks);