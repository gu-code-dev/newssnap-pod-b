using System.Text.Json;

namespace NewsSnap.ML.Dedup;

public sealed record DedupArticle(
    int Id,
    string StoryKey,
    DateTimeOffset PublishedAt,
    string Headline,
    string Extract)
{
    /// <summary>The text the model reads: headline plus extract.</summary>
    public string Text => $"{Headline}. {Extract}";
}

public static class DedupDataset
{
    public static IReadOnlyList<DedupArticle> Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Dedup dataset not found at '{path}'.", path);

        var articles = JsonSerializer.Deserialize<List<DedupArticle>>(File.ReadAllText(path));

        if (articles is null || articles.Count == 0)
            throw new InvalidDataException($"No articles found in '{path}'.");

        return articles.OrderBy(a => a.PublishedAt).ToList();
    }
}