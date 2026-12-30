namespace NewsSnap.Domain.Entities;

public sealed class Comment : Entity
{
    public const int MaxLength = 1000;

    public Guid StoryId { get; private set; }
    public Guid ReaderId { get; private set; }
    public string Text { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public bool IsRemoved { get; private set; }
    public DateTimeOffset? RemovedAt { get; private set; }

    private Comment(Guid storyId, Guid readerId, string text, DateTimeOffset createdAt)
    {
        StoryId = storyId;
        ReaderId = readerId;
        Text = text;
        CreatedAt = createdAt;
    }

    public static Comment Create(Guid storyId, Guid readerId, string text, DateTimeOffset createdAt)
    {
        if (storyId == Guid.Empty)
            throw new ArgumentException("Story id is required.", nameof(storyId));

        if (readerId == Guid.Empty)
            throw new ArgumentException("Reader id is required.", nameof(readerId));

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Comment text is required.", nameof(text));

        var trimmed = text.Trim();
        if (trimmed.Length > MaxLength)
            throw new ArgumentException($"Comment must be at most {MaxLength} characters.", nameof(text));

        return new Comment(storyId, readerId, trimmed, createdAt);
    }

    public void Remove(DateTimeOffset removedAt)
    {
        if (IsRemoved)
            return;

        IsRemoved = true;
        RemovedAt = removedAt;
    }
}