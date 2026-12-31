namespace NewsSnap.ML.Ranking;

public sealed record RankingScore(double HitRate, double Ndcg, int Readers);

public static class RankingMetrics
{
    /// <summary>True when at least one of the top k items is relevant.</summary>
    public static bool IsHit(IReadOnlyList<int> ranked, IReadOnlySet<int> relevant, int k) =>
        ranked.Take(k).Any(relevant.Contains);

    /// <summary>
    /// NDCG at k with yes/no relevance. A hit at position 1 is worth more than a hit at position 10.
    /// 1.0 means every relevant item is at the top.
    /// </summary>
    public static double Ndcg(IReadOnlyList<int> ranked, IReadOnlySet<int> relevant, int k)
    {
        if (relevant.Count == 0)
            return 0;

        var top = ranked.Take(k).ToList();

        double dcg = 0;
        for (var i = 0; i < top.Count; i++)
        {
            if (relevant.Contains(top[i]))
                dcg += 1 / Math.Log2(i + 2);
        }

        double ideal = 0;
        for (var i = 0; i < Math.Min(relevant.Count, k); i++)
            ideal += 1 / Math.Log2(i + 2);

        return dcg / ideal;
    }

    /// <summary>Averages hit rate and NDCG over every reader that has relevant test items.</summary>
    public static RankingScore Evaluate(
        IReadOnlyDictionary<int, IReadOnlySet<int>> relevantByReader,
        Func<int, IReadOnlyList<int>> rank,
        int k)
    {
        if (relevantByReader.Count == 0)
            return new RankingScore(0, 0, 0);

        var hits = 0;
        double ndcg = 0;

        foreach (var (readerId, relevant) in relevantByReader)
        {
            var ranked = rank(readerId);
            if (IsHit(ranked, relevant, k))
                hits++;

            ndcg += Ndcg(ranked, relevant, k);
        }

        return new RankingScore(
            (double)hits / relevantByReader.Count,
            ndcg / relevantByReader.Count,
            relevantByReader.Count);
    }
}