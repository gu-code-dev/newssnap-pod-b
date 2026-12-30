namespace NewsSnap.Application.Comments;

public interface ICommentService
{
    /// <summary>Adds a comment. Returns null when the story or reader does not exist.</summary>
    Task<CommentDto?> CreateAsync(Guid storyId, CreateCommentRequest request, CancellationToken ct);

    /// <summary>Returns a visible comment, or null when it does not exist or was removed.</summary>
    Task<CommentDto?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Returns one page of visible comments, or null when the story does not exist.</summary>
    Task<CommentPageDto?> ListAsync(Guid storyId, int page, int pageSize, CancellationToken ct);

    /// <summary>Soft-removes a comment. Returns false when the comment does not exist.</summary>
    Task<bool> RemoveAsync(Guid id, CancellationToken ct);
}