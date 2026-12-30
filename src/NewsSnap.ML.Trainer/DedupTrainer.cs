using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.ML;

using NewsSnap.ML.Dedup;

namespace NewsSnap.ML.Trainer;

public sealed record DedupOptions(
    string DataPath,
    string PairsPath,
    string MetricsPath,
    string ModelPath,
    DateOnly HandCheckDay);

public static class DedupTrainer
{
    public const int Seed = 42;
    public static readonly TimeSpan Window = TimeSpan.FromHours(48);

    public static int Run(DedupOptions options)
    {
        var ml = new MLContext(seed: Seed);
        var articles = DedupDataset.Load(options.DataPath);

        // 1. Split by date: older days train, newer days test. Never a random split.
        var days = articles.Select(Day).Distinct().Order().ToList();
        var lastTrainDay = days[(int)Math.Ceiling(days.Count / 2.0) - 1];

        var train = articles.Where(a => Day(a) <= lastTrainDay).ToList();
        var test = articles.Where(a => Day(a) > lastTrainDay).ToList();

        if (train.Count == 0 || test.Count == 0)
            throw new InvalidDataException("Need articles on at least two different days.");

        // 2. Text vectors. The vocabulary is learned from training articles only.
        var vectorizer = new TextVectorizer(ml);
        vectorizer.Fit(train.Select(a => a.Text));

        var allVectors = vectorizer.Transform(articles.Select(a => a.Text));
        var vectors = articles
            .Select((a, i) => (a.Id, Vector: allVectors[i]))
            .ToDictionary(x => x.Id, x => x.Vector);

        // 3. Pairs inside the 48-hour window, scored with cosine similarity.
        var trainScored = Score(PairBuilder.Build(train, Window), vectors);
        var testScored = Score(PairBuilder.Build(test, Window), vectors);

        // 4. Tune the threshold on training pairs, then judge it on unseen test pairs.
        var tuned = ThresholdTuner.Tune(trainScored);
        var modelTest = ThresholdTuner.Evaluate(testScored, tuned.Threshold);
        var baselineTest = ExactMatchBaseline.Evaluate(testScored.Select(s => s.Pair).ToList());

        // 5. Group the test articles into stories with K-Means.
        var clusters = new StoryClusterer(ml).Cluster(test, vectors, tuned.Threshold, Window);
        var purity = Purity.Compute(clusters.Select(c => c.Articles));

        var handCheckClusters = clusters
            .Select(c => (IReadOnlyList<DedupArticle>)c.Articles.Where(a => Day(a) == options.HandCheckDay).ToList())
            .Where(c => c.Count > 0)
            .ToList();
        var handCheckPurity = Purity.Compute(handCheckClusters);

        // 6. Report.
        Console.WriteLine($"Articles: {articles.Count} (train {train.Count}, test {test.Count}), last train day {lastTrainDay:yyyy-MM-dd}");
        Console.WriteLine($"Pairs: train {trainScored.Count}, test {testScored.Count}");
        Console.WriteLine($"Tuned threshold: {tuned.Threshold:F2} (train F1 {tuned.Metrics.F1:F3})");
        Console.WriteLine($"Test  model    P {modelTest.Precision:F3}  R {modelTest.Recall:F3}  F1 {modelTest.F1:F3}");
        Console.WriteLine($"Test  baseline P {baselineTest.Precision:F3}  R {baselineTest.Recall:F3}  F1 {baselineTest.F1:F3}");
        Console.WriteLine($"Clusters: {clusters.Count}, purity {purity:F3}");
        Console.WriteLine();
        Console.WriteLine($"Hand check for {options.HandCheckDay:yyyy-MM-dd} (purity {handCheckPurity:F3}):");

        var storyNumber = 1;
        foreach (var cluster in handCheckClusters)
        {
            Console.WriteLine($"  Story {storyNumber++}:");
            foreach (var article in cluster)
                Console.WriteLine($"    [{article.StoryKey}] {article.Headline}");
        }

        Console.WriteLine();
        Console.WriteLine(modelTest.F1 > baselineTest.F1
            ? "Result: the model beats the exact-match baseline."
            : "Result: the model does NOT beat the exact-match baseline.");

        // 7. Save the labelled pairs, the model file and the metrics.
        WritePairs(options.PairsPath, trainScored, testScored);
        vectorizer.Save(options.ModelPath);
        WriteMetrics(options, articles.Count, train.Count, test.Count, trainScored.Count, testScored.Count,
            tuned, modelTest, baselineTest, clusters.Count, purity, handCheckPurity);

        Console.WriteLine($"Saved {options.MetricsPath}, {options.ModelPath} and {options.PairsPath}");
        return 0;
    }

    private static DateOnly Day(DedupArticle article) => DateOnly.FromDateTime(article.PublishedAt.DateTime);

    private static List<ScoredPair> Score(IReadOnlyList<ArticlePair> pairs, IReadOnlyDictionary<int, float[]> vectors) =>
        pairs.Select(p => new ScoredPair(p, Similarity.Cosine(vectors[p.First.Id], vectors[p.Second.Id]))).ToList();

    private static void WritePairs(string path, IReadOnlyList<ScoredPair> train, IReadOnlyList<ScoredPair> test)
    {
        var sb = new StringBuilder();
        sb.AppendLine("article_id_1,article_id_2,headline_1,headline_2,label,score,split");

        void Append(IEnumerable<ScoredPair> rows, string split)
        {
            foreach (var row in rows)
            {
                sb.Append(row.Pair.First.Id).Append(',')
                  .Append(row.Pair.Second.Id).Append(',')
                  .Append(Csv(row.Pair.First.Headline)).Append(',')
                  .Append(Csv(row.Pair.Second.Headline)).Append(',')
                  .Append(row.Pair.IsSameStory ? 1 : 0).Append(',')
                  .Append(row.Score.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
                  .AppendLine(split);
            }
        }

        Append(train, "train");
        Append(test, "test");

        EnsureDirectory(path);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static void WriteMetrics(
        DedupOptions options, int articles, int trainArticles, int testArticles, int trainPairs, int testPairs,
        ThresholdResult tuned, BinaryMetrics model, BinaryMetrics baseline,
        int clusterCount, double purity, double handCheckPurity)
    {
        // Keep metrics written by other models (for example ranking) and only replace "dedup".
        var root = File.Exists(options.MetricsPath)
            ? JsonNode.Parse(File.ReadAllText(options.MetricsPath)) as JsonObject ?? new JsonObject()
            : new JsonObject();

        root["dedup"] = new JsonObject
        {
            ["seed"] = Seed,
            ["dataset"] = options.DataPath.Replace('\\', '/'),
            ["split"] = "by date: older half of days train, newer half test",
            ["windowHours"] = Window.TotalHours,
            ["articles"] = articles,
            ["trainArticles"] = trainArticles,
            ["testArticles"] = testArticles,
            ["trainPairs"] = trainPairs,
            ["testPairs"] = testPairs,
            ["threshold"] = tuned.Threshold,
            ["trainF1"] = Round(tuned.Metrics.F1),
            ["model"] = Metrics(model),
            ["baseline"] = Metrics(baseline),
            ["beatsBaseline"] = model.F1 > baseline.F1,
            ["clusters"] = clusterCount,
            ["purity"] = Round(purity),
            ["handCheckDay"] = options.HandCheckDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["handCheckPurity"] = Round(handCheckPurity)
        };

        EnsureDirectory(options.MetricsPath);
        File.WriteAllText(options.MetricsPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static JsonObject Metrics(BinaryMetrics m) => new()
    {
        ["precision"] = Round(m.Precision),
        ["recall"] = Round(m.Recall),
        ["f1"] = Round(m.F1),
        ["truePositives"] = m.TruePositives,
        ["falsePositives"] = m.FalsePositives,
        ["falseNegatives"] = m.FalseNegatives
    };

    private static double Round(double value) => Math.Round(value, 4);

    private static string Csv(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    private static void EnsureDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }
}