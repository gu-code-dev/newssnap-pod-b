namespace NewsSnap.ML.Dedup;

public sealed record ScoredPair(ArticlePair Pair, double Score);

public sealed record ThresholdResult(double Threshold, BinaryMetrics Metrics);

public static class ThresholdTuner
{
    /// <summary>
    /// Tries every threshold from min to max and keeps the one with the best F1.
    /// On a tie, the higher (stricter) threshold wins, so fewer different stories get merged.
    /// </summary>
    public static ThresholdResult Tune(
        IReadOnlyList<ScoredPair> scored,
        double min = 0.05,
        double max = 0.95,
        double step = 0.01)
    {
        if (scored.Count == 0)
            throw new ArgumentException("Need at least one scored pair to tune.", nameof(scored));

        ThresholdResult? best = null;
        var steps = (int)Math.Round((max - min) / step);

        for (var i = 0; i <= steps; i++)
        {
            var threshold = Math.Round(min + i * step, 2);
            var metrics = Evaluate(scored, threshold);

            if (best is null || metrics.F1 >= best.Metrics.F1)
                best = new ThresholdResult(threshold, metrics);
        }

        return best!;
    }

    public static BinaryMetrics Evaluate(IReadOnlyList<ScoredPair> scored, double threshold) =>
        BinaryMetrics.From(scored.Select(s => (s.Score >= threshold, s.Pair.IsSameStory)));
}