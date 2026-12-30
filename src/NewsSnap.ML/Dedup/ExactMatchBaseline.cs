using NewsSnap.Domain.ValueObjects;

namespace NewsSnap.ML.Dedup;

/// <summary>
/// The simple method the model must beat: two articles are the same story
/// only when their cleaned headlines are exactly equal.
/// </summary>
public static class ExactMatchBaseline
{
    public static bool IsSameStory(ArticlePair pair) =>
        NormalisedHeadline.From(pair.First.Headline) == NormalisedHeadline.From(pair.Second.Headline);

    public static BinaryMetrics Evaluate(IReadOnlyList<ArticlePair> pairs) =>
        BinaryMetrics.From(pairs.Select(p => (IsSameStory(p), p.IsSameStory)));
}