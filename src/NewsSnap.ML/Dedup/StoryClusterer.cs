using Microsoft.ML;
using Microsoft.ML.Data;

namespace NewsSnap.ML.Dedup;

public sealed record StoryCluster(int WindowIndex, int ClusterId, IReadOnlyList<DedupArticle> Articles);

public sealed class ClusterInput
{
    public float[] Features { get; set; } = [];
}

public sealed class ClusterOutput
{
    [ColumnName("PredictedLabel")]
    public uint ClusterId { get; set; }
}

/// <summary>Groups articles into stories with K-Means, one 48-hour window at a time.</summary>
public sealed class StoryClusterer(MLContext ml)
{
    public IReadOnlyList<StoryCluster> Cluster(
        IReadOnlyList<DedupArticle> articles,
        IReadOnlyDictionary<int, float[]> vectors,
        double threshold,
        TimeSpan window)
    {
        var result = new List<StoryCluster>();
        var windowIndex = 0;

        foreach (var group in SplitIntoWindows(articles, window))
        {
            result.AddRange(ClusterWindow(windowIndex, group, vectors, threshold));
            windowIndex++;
        }

        return result;
    }

    /// <summary>Splits time-ordered articles into back-to-back windows of the given length.</summary>
    public static IReadOnlyList<IReadOnlyList<DedupArticle>> SplitIntoWindows(
        IReadOnlyList<DedupArticle> articles, TimeSpan window)
    {
        var ordered = articles.OrderBy(a => a.PublishedAt).ToList();
        var windows = new List<IReadOnlyList<DedupArticle>>();
        var index = 0;

        while (index < ordered.Count)
        {
            var start = ordered[index].PublishedAt;
            var current = ordered.Skip(index).TakeWhile(a => a.PublishedAt < start + window).ToList();
            windows.Add(current);
            index += current.Count;
        }

        return windows;
    }

    /// <summary>
    /// Counts the groups that the threshold links together. This count is K for K-Means.
    /// </summary>
    public static int EstimateStoryCount(
        IReadOnlyList<DedupArticle> articles,
        IReadOnlyDictionary<int, float[]> vectors,
        double threshold)
    {
        var parent = Enumerable.Range(0, articles.Count).ToArray();

        int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);

        for (var i = 0; i < articles.Count; i++)
        {
            for (var j = i + 1; j < articles.Count; j++)
            {
                var score = Similarity.Cosine(vectors[articles[i].Id], vectors[articles[j].Id]);
                if (score >= threshold)
                    parent[Find(i)] = Find(j);
            }
        }

        return Enumerable.Range(0, articles.Count).Select(Find).Distinct().Count();
    }

    private IEnumerable<StoryCluster> ClusterWindow(
        int windowIndex,
        IReadOnlyList<DedupArticle> articles,
        IReadOnlyDictionary<int, float[]> vectors,
        double threshold)
    {
        var k = EstimateStoryCount(articles, vectors, threshold);

        // When every article is its own story, there is nothing for K-Means to group.
        if (k >= articles.Count)
        {
            return articles.Select((a, i) => new StoryCluster(windowIndex, i, [a]));
        }

        var dimension = vectors[articles[0].Id].Length;
        var schema = SchemaDefinition.Create(typeof(ClusterInput));
        schema[nameof(ClusterInput.Features)].ColumnType =
            new VectorDataViewType(NumberDataViewType.Single, dimension);

        var rows = articles.Select(a => new ClusterInput { Features = vectors[a.Id] }).ToList();
        var data = ml.Data.LoadFromEnumerable(rows, schema);

        var model = ml.Clustering.Trainers
            .KMeans(featureColumnName: nameof(ClusterInput.Features), numberOfClusters: k)
            .Fit(data);

        var predictions = ml.Data
            .CreateEnumerable<ClusterOutput>(model.Transform(data), reuseRowObject: false)
            .ToList();

        return articles
            .Select((article, i) => (article, cluster: (int)predictions[i].ClusterId))
            .GroupBy(x => x.cluster)
            .Select(g => new StoryCluster(windowIndex, g.Key, g.Select(x => x.article).ToList()));
    }
}