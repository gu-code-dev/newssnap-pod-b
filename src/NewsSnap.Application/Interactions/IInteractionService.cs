using NewsSnap.Domain.Enums;

namespace NewsSnap.Application.Interactions;

public interface IInteractionService
{
    /// <summary>Records an interaction. Returns false when the story or reader does not exist.</summary>
    Task<bool> AddAsync(InteractionType type, InteractionRequest request, CancellationToken ct);

    /// <summary>Removes an interaction. Does nothing if it is not there.</summary>
    Task RemoveAsync(InteractionType type, Guid readerId, Guid storyId, CancellationToken ct);

    /// <summary>Returns like and bookmark counts, or null when the story does not exist.</summary>
    Task<InteractionCountsDto?> GetCountsAsync(Guid storyId, CancellationToken ct);
}