using Microsoft.ML;

using NewsSnap.ML.Ranking;

namespace NewsSnap.UnitTests.ML;

public class RankingMetricsTests
{
    private static IReadOnlySet<int> Set(params int[] ids) => ids.ToHashSet();

    [Fact]
    public void IsHit_RelevantInsideTopK_IsTrue()
    {
        Assert.True(RankingMetrics.IsHit([5, 7, 9], Set(9), 3));
    }

    [Fact]
    public void IsHit_RelevantBelowTopK_IsFalse()
    {
        Assert.False(RankingMetrics.IsHit([5, 7, 9], Set(9), 2));
    }

    [Fact]
    public void Ndcg_RelevantAtTop_IsOne()
    {
        Assert.Equal(1.0, RankingMetrics.Ndcg([9, 5, 7], Set(9), 10), 6);
    }

    [Fact]
    public void Ndcg_RelevantAtSecondPlace_IsDiscounted()
    {
        Assert.Equal(1 / Math.Log2(3), RankingMetrics.Ndcg([5, 9, 7], Set(9), 10), 6);
    }

    [Fact]
    public void Ndcg_NoRelevantItems_IsZero()
    {
        Assert.Equal(0, RankingMetrics.Ndcg([1, 2, 3], Set(), 10));
    }

    [Fact]
    public void Evaluate_AveragesOverReaders()
    {
        var relevant = new Dictionary<int, IReadOnlySet<int>>
        {
            [1] = Set(10),
            [2] = Set(20)
        };

        var score = RankingMetrics.Evaluate(
            relevant,
            reader => reader == 1 ? new[] { 10, 11 } : new[] { 11, 12 },
            2);

        Assert.Equal(0.5, score.HitRate, 6);
        Assert.Equal(0.5, score.Ndcg, 6);
        Assert.Equal(2, score.Readers);
    }
}

public class PopularityBaselineTests
{
    private static readonly RankingInteraction[] Training =
    [
        new(1, 100, 0), new(2, 100, 1), new(3, 100, 2),
        new(1, 200, 0), new(2, 200, 1),
        new(1, 300, 0)
    ];

    [Fact]
    public void Rank_OrdersByTrainingReads()
    {
        var baseline = new PopularityBaseline(Training);

        Assert.Equal(new[] { 100, 200, 300 }, baseline.Rank([300, 200, 100], 3));
    }

    [Fact]
    public void Rank_UnreadStoriesTieByIdAfterReadOnes()
    {
        var baseline = new PopularityBaseline(Training);

        Assert.Equal(new[] { 100, 400, 500 }, baseline.Rank([500, 400, 100], 3));
    }

    [Fact]
    public void CountFor_UnknownStory_IsZero()
    {
        Assert.Equal(0, new PopularityBaseline(Training).CountFor(999));
    }
}

public class PersonalRankerTests
{
    private static (PersonalRanker Ranker, PopularityBaseline Popular) Build()
    {
        var storyCategories = new Dictionary<int, string>();
        var training = new List<RankingInteraction>();

        // Reader 1 reads only Technology, reader 2 reads only Sports.
        for (var i = 1; i <= 10; i++)
        {
            storyCategories[i] = "Technology";
            storyCategories[i + 10] = "Sports";
            training.Add(new RankingInteraction(1, i, 0));
            training.Add(new RankingInteraction(2, i + 10, 0));
        }

        storyCategories[100] = "Technology";
        storyCategories[200] = "Sports";

        var model = new CategoryAffinityModel(new MLContext(seed: 42));
        model.Fit(training, storyCategories, RankingDataSimulator.Categories);

        var popular = new PopularityBaseline(training);
        return (new PersonalRanker(model, popular, storyCategories), popular);
    }

    [Fact]
    public void KnownReader_GetsFavouriteCategoryFirst()
    {
        var (ranker, _) = Build();

        Assert.Equal(100, ranker.Rank(1, [200, 100], 2)[0]);
        Assert.Equal(200, ranker.Rank(2, [100, 200], 2)[0]);
    }

    [Fact]
    public void NewReader_GetsPopularList()
    {
        var (ranker, popular) = Build();
        int[] candidates = [1, 11, 100, 200];

        Assert.True(ranker.IsNewReader(-1));
        Assert.Equal(popular.Rank(candidates, 4), ranker.Rank(-1, candidates, 4));
    }
}

public class RankingDataSimulatorTests
{
    [Fact]
    public void SameSeed_GivesSameData()
    {
        var first = RankingDataSimulator.Generate(seed: 7, readerCount: 20, storyCount: 50);
        var second = RankingDataSimulator.Generate(seed: 7, readerCount: 20, storyCount: 50);

        Assert.Equal(first.Interactions, second.Interactions);
    }

    [Fact]
    public void Interactions_HappenWithinStoryLifetime()
    {
        var data = RankingDataSimulator.Generate(seed: 42, readerCount: 50, storyCount: 100);
        var published = data.Stories.ToDictionary(s => s.Id, s => s.PublishedDay);

        Assert.All(data.Interactions, i =>
        {
            Assert.True(published[i.StoryId] <= i.Day);
            Assert.True(published[i.StoryId] > i.Day - RankingDataSimulator.StoryLifetimeDays);
        });
    }

    [Fact]
    public void Readers_MostlyReadTheirFavouriteCategories()
    {
        var data = RankingDataSimulator.Generate(seed: 42);
        var categories = data.Stories.ToDictionary(s => s.Id, s => s.Category);

        var favouriteShare = data.Interactions
            .Average(i => data.ReaderPreferences[i.ReaderId].Contains(categories[i.StoryId]) ? 1.0 : 0.0);

        Assert.True(favouriteShare > 0.7, $"favourite share was {favouriteShare:F2}");
    }
}