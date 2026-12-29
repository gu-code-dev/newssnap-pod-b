using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Comments;
using NewsSnap.Domain.Entities;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Comments;

public sealed class CommentService(NewsSnapDbContext db, TimeProvider clock) : ICommentService
{
    public const int MaxPageSize = 50;

    public async Task<CommentDto?> CreateAsync(Guid storyId, CreateCommentRequest request, CancellationToken ct)
    {
        var storyExists = await db.Stories.AnyAsync(s => s.Id == storyId, ct);
        var readerExists = await db.Readers.AnyAsync(r => r.Id == request.ReaderId, ct);
        if (!storyExists || !readerExists)
            return null;

        var comment = Comment.Create(storyId, request.ReaderId, request.Text, clock.GetUtcNow());
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);

        return ToDto(comment);
    }

    public async Task<CommentDto?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var comment = await db.Comments
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsRemoved, ct);

        return comment is null ? null : ToDto(comment);
    }

    public async Task<CommentPageDto?> ListAsync(Guid storyId, int page, int pageSize, CancellationToken ct)
    {
        if (!await db.Stories.AnyAsync(s => s.Id == storyId, ct))
            return null;

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var visible = db.Comments
            .AsNoTracking()
            .Where(c => c.StoryId == storyId && !c.IsRemoved);

        var total = await visible.CountAsync(ct);

        var items = await visible
            .OrderByDescending(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CommentDto(c.Id, c.StoryId, c.ReaderId, c.Text, c.CreatedAt))
            .ToListAsync(ct);

        return new CommentPageDto(items, page, pageSize, total);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (comment is null)
            return false;

        comment.Remove(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static CommentDto ToDto(Comment c) =>
        new(c.Id, c.StoryId, c.ReaderId, c.Text, c.CreatedAt);
}