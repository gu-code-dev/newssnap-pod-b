using System.ComponentModel.DataAnnotations;

using NewsSnap.Domain.Entities;

namespace NewsSnap.Application.Comments;

public sealed record CreateCommentRequest(
    Guid ReaderId,
    [Required, StringLength(Comment.MaxLength)] string Text);

public sealed record CommentDto(
    Guid Id,
    Guid StoryId,
    Guid ReaderId,
    string Text,
    DateTimeOffset CreatedAt);

public sealed record CommentPageDto(
    IReadOnlyList<CommentDto> Items,
    int Page,
    int PageSize,
    int TotalCount);