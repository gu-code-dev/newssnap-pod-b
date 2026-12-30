using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Interactions;
using NewsSnap.Domain.Entities;
using NewsSnap.Domain.Enums;
using NewsSnap.Infrastructure.Persistence;

namespace NewsSnap.Infrastructure.Interactions;

public sealed class InteractionService(NewsSnapDbContext db, TimeProvider clock) : IInteractionService
{
    public async Task<bool> AddAsync(InteractionType type, InteractionRequest request, CancellationToken ct)
    {
        var storyExists = await db.Stories.AnyAsync(s => s.Id == request.StoryId, ct);
        var readerExists = await db.Readers.AnyAsync(r => r.Id == request.ReaderId, ct);
        if (!storyExists || !readerExists)
            return false;

        if (await ExistsAsync(type, request.ReaderId, request.StoryId, ct))
            return true;

        db.Interactions.Add(
            Interaction.Record(request.ReaderId, request.StoryId, type, clock.GetUtcNow()));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two identical calls can arrive at the same moment. If the other one
            // already saved this interaction, the result is the same, so we are done.
            db.ChangeTracker.Clear();
            if (!await ExistsAsync(type, request.ReaderId, request.StoryId, ct))
                throw;
        }

        return true;
    }

    public async Task RemoveAsync(InteractionType type, Guid readerId, Guid storyId, CancellationToken ct)
    {
        var existing = await db.Interactions.FirstOrDefaultAsync(
            i => i.ReaderId == readerId && i.StoryId == storyId && i.Type == type, ct);

        if (existing is null)
            return;

        db.Interactions.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<InteractionCountsDto?> GetCountsAsync(Guid storyId, CancellationToken ct)
    {
        if (!await db.Stories.AnyAsync(s => s.Id == storyId, ct))
            return null;

        var likes = await db.Interactions.CountAsync(
            i => i.StoryId == storyId && i.Type == InteractionType.Like, ct);

        var bookmarks = await db.Interactions.CountAsync(
            i => i.StoryId == storyId && i.Type == InteractionType.Bookmark, ct);

        return new InteractionCountsDto(storyId, likes, bookmarks);
    }

    private Task<bool> ExistsAsync(InteractionType type, Guid readerId, Guid storyId, CancellationToken ct) =>
        db.Interactions.AnyAsync(
            i => i.ReaderId == readerId && i.StoryId == storyId && i.Type == type, ct);
}