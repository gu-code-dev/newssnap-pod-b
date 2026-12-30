namespace NewsSnap.ML.Dedup;

public sealed record ArticlePair(DedupArticle First, DedupArticle Second)
{
    /// <summary>The hand label: true when both articles report the same event.</summary>
    public bool IsSameStory => First.StoryKey == Second.StoryKey;
}

public static class PairBuilder
{
    /// <summary>Builds every unordered pair of articles published within the window.</summary>
    public static IReadOnlyList<ArticlePair> Build(IReadOnlyList<DedupArticle> articles, TimeSpan window)
    {
        var pairs = new List<ArticlePair>();

        for (var i = 0; i < articles.Count; i++)
        {
            for (var j = i + 1; j < articles.Count; j++)
            {
                var gap = (articles[i].PublishedAt - articles[j].PublishedAt).Duration();
                if (gap <= window)
                    pairs.Add(new ArticlePair(articles[i], articles[j]));
            }
        }

        return pairs;
    }
}