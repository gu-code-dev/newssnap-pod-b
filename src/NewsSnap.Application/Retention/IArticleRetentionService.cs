namespace NewsSnap.Application.Retention;

/// <summary>
/// Removes expired article extract content while preserving article records.
/// </summary>
public interface IArticleRetentionService
{
    /// <summary>
    /// Clears extracts published before the supplied cutoff.
    /// </summary>
    /// <returns>The number of extracts cleared.</returns>
    Task<int> ClearExpiredExtractsAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default);
}