namespace NewsSnap.ML.Ranking;

/// <summary>
/// The simple method the model must beat: rank stories by how often they were read in training.
/// It is also the fallback for new readers who have no history.
/// </summary>
public sealed class PopularityBaseline
{
    private readonly IReadOnlyDictionary<int, int> counts;

    public PopularityBaseline(IEnumerable<RankingInteraction> training)
    {
        counts = training
            .GroupBy(i => i.StoryId)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public int CountFor(int storyId) => counts.TryGetValue(storyId, out var count) ? count : 0;

    public IReadOnlyList<int> Rank(IEnumerable<int> candidates, int k) =>
        candidates
            .OrderByDescending(CountFor)
            .ThenBy(id => id)
            .Take(k)
            .ToList();
}