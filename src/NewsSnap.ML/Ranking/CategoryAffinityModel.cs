using System.Globalization;

using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace NewsSnap.ML.Ranking;

public sealed class AffinityRow
{
    public string ReaderId { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public float Label { get; set; }
}

public sealed class AffinityPrediction
{
    public float Score { get; set; }
}

/// <summary>
/// Learns how much each reader likes each category with ML.NET MatrixFactorization
/// on a reader by category matrix built from training interactions.
/// </summary>
public sealed class CategoryAffinityModel(MLContext ml)
{
    private ITransformer? model;
    private DataViewSchema? inputSchema;
    private Dictionary<(int ReaderId, string Category), float> scores = [];
    private HashSet<int> knownReaders = [];

    public IReadOnlySet<int> KnownReaders => knownReaders;

    public void Fit(
        IEnumerable<RankingInteraction> training,
        IReadOnlyDictionary<int, string> storyCategories,
        IReadOnlyList<string> categories)
    {
        var trainingList = training.ToList();
        knownReaders = trainingList.Select(i => i.ReaderId).ToHashSet();

        var counts = trainingList
            .GroupBy(i => (i.ReaderId, Category: storyCategories[i.StoryId]))
            .ToDictionary(g => g.Key, g => g.Count());

        // Every reader by every category, so the model also learns from the categories a reader skips.
        var rows = knownReaders
            .OrderBy(id => id)
            .SelectMany(readerId => categories.Select(category => new AffinityRow
            {
                ReaderId = readerId.ToString(CultureInfo.InvariantCulture),
                Category = category,
                Label = (float)Math.Log(1 + (counts.TryGetValue((readerId, category), out var n) ? n : 0))
            }))
            .ToList();

        var data = ml.Data.LoadFromEnumerable(rows);

        var pipeline = ml.Transforms.Conversion.MapValueToKey("ReaderKey", nameof(AffinityRow.ReaderId))
            .Append(ml.Transforms.Conversion.MapValueToKey("CategoryKey", nameof(AffinityRow.Category)))
            .Append(ml.Recommendation().Trainers.MatrixFactorization(new MatrixFactorizationTrainer.Options
            {
                MatrixColumnIndexColumnName = "ReaderKey",
                MatrixRowIndexColumnName = "CategoryKey",
                LabelColumnName = nameof(AffinityRow.Label),
                ApproximationRank = 8,
                NumberOfIterations = 200,
                NumberOfThreads = 1,
                Quiet = true
            }));

        model = pipeline.Fit(data);
        inputSchema = data.Schema;

        var predictions = ml.Data
            .CreateEnumerable<AffinityPrediction>(model.Transform(data), reuseRowObject: false)
            .ToList();

        scores = rows
            .Select((row, i) => (row, predictions[i].Score))
            .ToDictionary(
                x => (int.Parse(x.row.ReaderId, CultureInfo.InvariantCulture), x.row.Category),
                x => x.Score);
    }

    /// <summary>Predicted interest of a reader in a category. Unknown readers score 0.</summary>
    public float Score(int readerId, string category) =>
        scores.TryGetValue((readerId, category), out var score) ? score : 0f;

    public void Save(string path)
    {
        if (model is null || inputSchema is null)
            throw new InvalidOperationException("Call Fit before Save.");

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        ml.Model.Save(model, inputSchema, path);
    }
}