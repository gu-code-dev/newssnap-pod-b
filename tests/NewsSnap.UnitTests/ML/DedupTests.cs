using System.Globalization;

using Microsoft.ML;

using NewsSnap.ML.Dedup;

namespace NewsSnap.UnitTests.ML;

internal static class Make
{
    public static DedupArticle Article(int id, string storyKey, string publishedAt,
        string headline = "headline", string extract = "extract") =>
        new(id, storyKey, DateTimeOffset.Parse(publishedAt, CultureInfo.InvariantCulture), headline, extract);

    public static ArticlePair Pair(string firstKey, string secondKey) =>
        new(Article(1, firstKey, "2026-12-20T09:00:00+05:30"),
            Article(2, secondKey, "2026-12-20T10:00:00+05:30"));
}

public class SimilarityTests
{
    [Fact]
    public void Cosine_SameVector_IsOne()
    {
        float[] v = [1, 2, 3];
        Assert.Equal(1.0, Similarity.Cosine(v, v), 6);
    }

    [Fact]
    public void Cosine_NoSharedFeatures_IsZero()
    {
        Assert.Equal(0.0, Similarity.Cosine([1, 0], [0, 1]), 6);
    }

    [Fact]
    public void Cosine_ZeroVector_IsZero()
    {
        Assert.Equal(0.0, Similarity.Cosine([0, 0], [1, 1]), 6);
    }

    [Fact]
    public void Cosine_DifferentLengths_Throws()
    {
        Assert.Throws<ArgumentException>(() => Similarity.Cosine([1, 2], [1, 2, 3]));
    }
}

public class BinaryMetricsTests
{
    [Fact]
    public void From_CountsAndScoresCorrectly()
    {
        var metrics = BinaryMetrics.From(
        [
            (true, true), (true, true),   // 2 true positives
            (true, false),                // 1 false positive
            (false, true),                // 1 false negative
            (false, false)                // true negative, not counted
        ]);

        Assert.Equal(2, metrics.TruePositives);
        Assert.Equal(1, metrics.FalsePositives);
        Assert.Equal(1, metrics.FalseNegatives);
        Assert.Equal(2.0 / 3, metrics.Precision, 6);
        Assert.Equal(2.0 / 3, metrics.Recall, 6);
        Assert.Equal(2.0 / 3, metrics.F1, 6);
    }

    [Fact]
    public void From_NothingPredicted_F1IsZero()
    {
        var metrics = BinaryMetrics.From([(false, true), (false, false)]);

        Assert.Equal(0, metrics.F1);
    }
}

public class ThresholdTunerTests
{
    [Fact]
    public void Tune_PicksStrictestThresholdWithBestF1()
    {
        ScoredPair[] scored =
        [
            new(Make.Pair("a", "a"), 0.80),
            new(Make.Pair("b", "b"), 0.60),
            new(Make.Pair("a", "b"), 0.30),
            new(Make.Pair("c", "d"), 0.10)
        ];

        var result = ThresholdTuner.Tune(scored);

        // Any threshold above 0.30 and up to 0.60 is perfect. The strictest one wins.
        Assert.Equal(0.60, result.Threshold, 2);
        Assert.Equal(1.0, result.Metrics.F1, 6);
    }

    [Fact]
    public void Tune_NoPairs_Throws()
    {
        Assert.Throws<ArgumentException>(() => ThresholdTuner.Tune([]));
    }
}

public class ExactMatchBaselineTests
{
    [Fact]
    public void SameWordsDifferentCaseAndPunctuation_IsSameStory()
    {
        var pair = new ArticlePair(
            Make.Article(1, "rbi", "2026-12-20T09:00:00+05:30", "RBI Holds Rates!"),
            Make.Article(2, "rbi", "2026-12-20T10:00:00+05:30", "rbi holds rates"));

        Assert.True(ExactMatchBaseline.IsSameStory(pair));
    }

    [Fact]
    public void Paraphrase_IsMissedByBaseline()
    {
        var pair = new ArticlePair(
            Make.Article(1, "series", "2026-12-20T09:00:00+05:30", "India wins series 3-1"),
            Make.Article(2, "series", "2026-12-20T10:00:00+05:30", "Team India clinch the series"));

        Assert.False(ExactMatchBaseline.IsSameStory(pair));
    }
}

public class PairBuilderTests
{
    [Fact]
    public void Build_OnlyPairsArticlesInsideWindow()
    {
        DedupArticle[] articles =
        [
            Make.Article(1, "a", "2026-12-20T00:00:00+05:30"),
            Make.Article(2, "a", "2026-12-21T00:00:00+05:30"),
            Make.Article(3, "b", "2026-12-24T08:00:00+05:30")
        ];

        var pairs = PairBuilder.Build(articles, TimeSpan.FromHours(48));

        var pair = Assert.Single(pairs);
        Assert.Equal(1, pair.First.Id);
        Assert.Equal(2, pair.Second.Id);
        Assert.True(pair.IsSameStory);
    }

    [Fact]
    public void IsSameStory_DifferentStoryKeys_IsFalse()
    {
        Assert.False(Make.Pair("rbi-rates", "digital-rupee").IsSameStory);
    }
}

public class PurityTests
{
    [Fact]
    public void Compute_CountsMajorityStoryInEachCluster()
    {
        IReadOnlyList<DedupArticle>[] clusters =
        [
            [Make.Article(1, "a", "2026-12-20T09:00:00+05:30"),
             Make.Article(2, "a", "2026-12-20T09:00:00+05:30"),
             Make.Article(3, "a", "2026-12-20T09:00:00+05:30")],
            [Make.Article(4, "b", "2026-12-20T09:00:00+05:30"),
             Make.Article(5, "b", "2026-12-20T09:00:00+05:30"),
             Make.Article(6, "c", "2026-12-20T09:00:00+05:30")]
        ];

        Assert.Equal(5.0 / 6, Purity.Compute(clusters), 6);
    }

    [Fact]
    public void Compute_NoClusters_IsZero()
    {
        Assert.Equal(0, Purity.Compute([]));
    }
}

public class StoryClustererTests
{
    [Fact]
    public void SplitIntoWindows_StartsNewWindowAfter48Hours()
    {
        DedupArticle[] articles =
        [
            Make.Article(1, "a", "2026-12-20T00:00:00+05:30"),
            Make.Article(2, "a", "2026-12-20T10:00:00+05:30"),
            Make.Article(3, "b", "2026-12-22T01:00:00+05:30")
        ];

        var windows = StoryClusterer.SplitIntoWindows(articles, TimeSpan.FromHours(48));

        Assert.Equal(2, windows.Count);
        Assert.Equal(2, windows[0].Count);
        Assert.Single(windows[1]);
    }

    [Fact]
    public void EstimateStoryCount_CountsLinkedGroups()
    {
        DedupArticle[] articles =
        [
            Make.Article(1, "a", "2026-12-20T00:00:00+05:30"),
            Make.Article(2, "a", "2026-12-20T01:00:00+05:30"),
            Make.Article(3, "b", "2026-12-20T02:00:00+05:30")
        ];

        var vectors = new Dictionary<int, float[]>
        {
            [1] = [1f, 0f],
            [2] = [0.9f, 0.1f],
            [3] = [0f, 1f]
        };

        Assert.Equal(2, StoryClusterer.EstimateStoryCount(articles, vectors, threshold: 0.8));
    }
}

public class TextVectorizerTests
{
    [Fact]
    public void SimilarHeadlines_ScoreHigherThanUnrelatedOnes()
    {
        var vectorizer = new TextVectorizer(new MLContext(seed: 42));
        string[] texts =
        [
            "India wins cricket series against Australia",
            "India clinch cricket series against Australia",
            "Heavy rain floods streets in Mumbai"
        ];

        vectorizer.Fit(texts);
        var v = vectorizer.Transform(texts);

        var similar = Similarity.Cosine(v[0], v[1]);
        var unrelated = Similarity.Cosine(v[0], v[2]);

        Assert.True(similar > unrelated, $"similar {similar:F3} should beat unrelated {unrelated:F3}");
    }
}