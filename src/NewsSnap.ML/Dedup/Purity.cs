namespace NewsSnap.ML.Dedup;

public static class Purity
{
    /// <summary>
    /// Share of articles that sit in a cluster with the majority of their true story.
    /// 1.0 means every cluster holds only one real story.
    /// </summary>
    public static double Compute(IEnumerable<IReadOnlyList<DedupArticle>> clusters)
    {
        var total = 0;
        var majority = 0;

        foreach (var cluster in clusters)
        {
            if (cluster.Count == 0)
                continue;

            total += cluster.Count;
            majority += cluster.GroupBy(a => a.StoryKey).Max(g => g.Count());
        }

        return total == 0 ? 0 : (double)majority / total;
    }
}