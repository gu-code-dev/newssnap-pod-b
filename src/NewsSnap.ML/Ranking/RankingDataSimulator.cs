using System.Globalization;
using System.Text;

namespace NewsSnap.ML.Ranking;

public sealed record SimulatedStory(int Id, string Category, int PublishedDay, double Popularity);

public sealed record RankingInteraction(int ReaderId, int StoryId, int Day);

public sealed record RankingDataset(
    IReadOnlyList<SimulatedStory> Stories,
    IReadOnlyList<RankingInteraction> Interactions,
    IReadOnlyDictionary<int, IReadOnlyList<string>> ReaderPreferences);

/// <summary>
/// Simulates readers who mostly read their favourite categories and are drawn to popular stories.
/// The generated data in data/generated has only 3 articles, random interactions and no dates,
/// so it has no pattern a ranking model could learn.
/// </summary>
public static class RankingDataSimulator
{
    public static readonly string[] Categories =
    [
        "Technology", "Sports", "Business", "Politics", "World",
        "Science", "Health", "Entertainment", "Travel", "Education"
    ];

    public const double FavouriteShare = 0.8;
    public const int StoryLifetimeDays = 7;

    public static RankingDataset Generate(int seed = 42, int readerCount = 400, int storyCount = 300, int days = 14)
    {
        var rng = new Random(seed);

        // Popularity is skewed: a few stories are much more popular than the rest.
        var stories = Enumerable.Range(1, storyCount)
            .Select(id => new SimulatedStory(
                id,
                Categories[rng.Next(Categories.Length)],
                rng.Next(days),
                Math.Round(0.2 + rng.NextDouble() * rng.NextDouble() * 5, 3)))
            .ToList();

        var preferences = new Dictionary<int, IReadOnlyList<string>>();
        var interactions = new List<RankingInteraction>();

        for (var readerId = 1; readerId <= readerCount; readerId++)
        {
            var favourites = Categories.OrderBy(_ => rng.Next()).Take(rng.Next(1, 3)).ToList();
            preferences[readerId] = favourites;

            var activity = rng.Next(15, 41);
            var seen = new HashSet<int>();

            for (var i = 0; i < activity; i++)
            {
                var day = rng.Next(days);

                var available = stories
                    .Where(s => s.PublishedDay <= day && s.PublishedDay > day - StoryLifetimeDays && !seen.Contains(s.Id))
                    .ToList();

                if (available.Count == 0)
                    continue;

                var pool = rng.NextDouble() < FavouriteShare
                    ? available.Where(s => favourites.Contains(s.Category)).ToList()
                    : available;

                if (pool.Count == 0)
                    pool = available;

                var story = PickByPopularity(pool, rng);
                seen.Add(story.Id);
                interactions.Add(new RankingInteraction(readerId, story.Id, day));
            }
        }

        return new RankingDataset(stories, interactions, preferences);
    }

    /// <summary>Saves the interactions so anyone can inspect the data the model learned from.</summary>
    public static void WriteCsv(RankingDataset dataset, string path)
    {
        var categories = dataset.Stories.ToDictionary(s => s.Id, s => s.Category);
        var sb = new StringBuilder();
        sb.AppendLine("reader_id,story_id,category,day");

        foreach (var row in dataset.Interactions.OrderBy(r => r.Day).ThenBy(r => r.ReaderId))
        {
            sb.Append(row.ReaderId.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(row.StoryId.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(categories[row.StoryId]).Append(',')
              .AppendLine(row.Day.ToString(CultureInfo.InvariantCulture));
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static SimulatedStory PickByPopularity(List<SimulatedStory> pool, Random rng)
    {
        var target = rng.NextDouble() * pool.Sum(s => s.Popularity);

        foreach (var story in pool)
        {
            target -= story.Popularity;
            if (target <= 0)
                return story;
        }

        return pool[^1];
    }
}