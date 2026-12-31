namespace NewsSnap.ML.Ranking;

/// <summary>
/// Ranks stories for one reader. Known readers get stories from the categories the model
/// predicts they like most. New readers, with no history, get the popular list.
/// </summary>
public sealed class PersonalRanker(
    CategoryAffinityModel model,
    PopularityBaseline popular,
    IReadOnlyDictionary<int, string> storyCategories)
{
    public bool IsNewReader(int readerId) => !model.KnownReaders.Contains(readerId);

    public IReadOnlyList<int> Rank(int readerId, IEnumerable<int> candidates, int k)
    {
        if (IsNewReader(readerId))
            return popular.Rank(candidates, k);

        return candidates
            .OrderByDescending(id => model.Score(readerId, storyCategories[id]))
            .ThenByDescending(popular.CountFor)
            .ThenBy(id => id)
            .Take(k)
            .ToList();
    }
}