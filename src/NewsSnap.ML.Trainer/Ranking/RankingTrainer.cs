using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.ML;

using NewsSnap.ML.Ranking;

namespace NewsSnap.ML.Trainer.Ranking;

public sealed record RankingOptions(string MetricsPath, string ModelPath, string DataPath);

public static class RankingTrainer
{
    public const int Seed = 42;
    public const int K = 10;
    public const int FirstTestDay = 10;

    public static int Run(RankingOptions options)
    {
        var ml = new MLContext(seed: Seed);

        // 1. Data: simulated readers with category tastes, saved so anyone can inspect it.
        var dataset = RankingDataSimulator.Generate(Seed);
        RankingDataSimulator.WriteCsv(dataset, options.DataPath);

        var storyCategories = dataset.Stories.ToDictionary(s => s.Id, s => s.Category);

        // 2. Split by date: days before FirstTestDay train, the rest test. Never a random split.
        var train = dataset.Interactions.Where(i => i.Day < FirstTestDay).ToList();
        var test = dataset.Interactions.Where(i => i.Day >= FirstTestDay).ToList();

        // 3. Candidates: stories that could still be read in the test days, minus what the reader already read.
        var lastDay = dataset.Interactions.Max(i => i.Day);
        var candidatePool = dataset.Stories
            .Where(s => s.PublishedDay > FirstTestDay - RankingDataSimulator.StoryLifetimeDays && s.PublishedDay <= lastDay)
            .Select(s => s.Id)
            .ToList();

        var readInTrain = train
            .GroupBy(i => i.ReaderId)
            .ToDictionary(g => g.Key, g => g.Select(i => i.StoryId).ToHashSet());

        IReadOnlyList<int> CandidatesFor(int readerId) =>
            readInTrain.TryGetValue(readerId, out var seen)
                ? candidatePool.Where(id => !seen.Contains(id)).ToList()
                : candidatePool;

        var relevant = test
            .GroupBy(i => i.ReaderId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(i => i.StoryId).ToHashSet());

        // 4. Baseline and model, both trained on training days only.
        var popular = new PopularityBaseline(train);

        var model = new CategoryAffinityModel(ml);
        model.Fit(train, storyCategories, RankingDataSimulator.Categories);

        var ranker = new PersonalRanker(model, popular, storyCategories);

        // 5. Score both on the test days in exactly the same way.
        var baseline = RankingMetrics.Evaluate(relevant, r => popular.Rank(CandidatesFor(r), K), K);
        var personal = RankingMetrics.Evaluate(relevant, r => ranker.Rank(r, CandidatesFor(r), K), K);

        // 6. New readers: a reader with no history must get the popular list.
        const int newReaderId = -1;
        var newReaderGetsPopular = ranker.Rank(newReaderId, candidatePool, K)
            .SequenceEqual(popular.Rank(candidatePool, K));
        var newReadersInTest = relevant.Keys.Count(ranker.IsNewReader);

        // 7. Report.
        Console.WriteLine($"Readers: {dataset.ReaderPreferences.Count}, stories: {dataset.Stories.Count}, interactions: {dataset.Interactions.Count}");
        Console.WriteLine($"Split: train days 0-{FirstTestDay - 1} ({train.Count} interactions), test days {FirstTestDay}-{lastDay} ({test.Count} interactions)");
        Console.WriteLine($"Test readers: {personal.Readers}, new readers among them: {newReadersInTest}, candidates per reader: up to {candidatePool.Count}");
        Console.WriteLine($"Popular list  HitRate@{K} {baseline.HitRate:F3}  NDCG@{K} {baseline.Ndcg:F3}");
        Console.WriteLine($"Model         HitRate@{K} {personal.HitRate:F3}  NDCG@{K} {personal.Ndcg:F3}");
        Console.WriteLine($"New reader gets the popular list: {newReaderGetsPopular}");

        foreach (var exampleReader in new[] { 1, 2, 3 })
        {
            var favourites = string.Join(", ", dataset.ReaderPreferences[exampleReader]);

            var trainReads = train
                .Where(i => i.ReaderId == exampleReader)
                .GroupBy(i => storyCategories[i.StoryId])
                .OrderByDescending(g => g.Count())
                .Take(3)
                .Select(g => $"{g.Key} {g.Count()}");

            var modelTop = RankingDataSimulator.Categories
                .OrderByDescending(c => model.Score(exampleReader, c))
                .Take(3)
                .Select(c => $"{c} {model.Score(exampleReader, c):F2}");

            Console.WriteLine($"Reader {exampleReader} likes {favourites}");
            Console.WriteLine($"  Train reads by category: {string.Join(", ", trainReads)}");
            Console.WriteLine($"  Model top categories:    {string.Join(", ", modelTop)}");
        }

        var beats = personal.HitRate > baseline.HitRate && personal.Ndcg > baseline.Ndcg;
        Console.WriteLine(beats
            ? "Result: the model beats the popular list."
            : "Result: the model does NOT beat the popular list.");

        // 8. Save the model and the metrics.
        model.Save(options.ModelPath);
        WriteMetrics(options, dataset, train.Count, test.Count, personal, baseline, beats, newReaderGetsPopular);

        Console.WriteLine($"Saved {options.MetricsPath}, {options.ModelPath} and {options.DataPath}");
        return 0;
    }

    private static void WriteMetrics(
        RankingOptions options, RankingDataset dataset, int trainCount, int testCount,
        RankingScore model, RankingScore baseline, bool beats, bool newReaderGetsPopular)
    {
        // Keep metrics written by other models (for example dedup) and only replace "ranking".
        var root = File.Exists(options.MetricsPath)
            ? JsonNode.Parse(File.ReadAllText(options.MetricsPath)) as JsonObject ?? new JsonObject()
            : new JsonObject();

        root["ranking"] = new JsonObject
        {
            ["seed"] = Seed,
            ["dataset"] = options.DataPath.Replace('\\', '/'),
            ["split"] = $"by day: days 0-{FirstTestDay - 1} train, days {FirstTestDay} and later test",
            ["readers"] = dataset.ReaderPreferences.Count,
            ["stories"] = dataset.Stories.Count,
            ["trainInteractions"] = trainCount,
            ["testInteractions"] = testCount,
            ["testReaders"] = model.Readers,
            ["k"] = K,
            ["model"] = new JsonObject
            {
                ["hitRateAt10"] = Math.Round(model.HitRate, 4),
                ["ndcgAt10"] = Math.Round(model.Ndcg, 4)
            },
            ["baseline"] = new JsonObject
            {
                ["name"] = "popular list",
                ["hitRateAt10"] = Math.Round(baseline.HitRate, 4),
                ["ndcgAt10"] = Math.Round(baseline.Ndcg, 4)
            },
            ["beatsBaseline"] = beats,
            ["newReaderGetsPopularList"] = newReaderGetsPopular
        };

        var directory = Path.GetDirectoryName(options.MetricsPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(options.MetricsPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}