
using System.Text.Json;

using NewsSnap.DataGen.Models;

namespace NewsSnap.DataGen.Services;

public sealed class GeneratorRules
{
    public int ReaderCount { get; set; } = 500;

    public string[] Languages { get; set; } = ["en", "hi", "fr"];

    public string[] Categories { get; set; } =
    [
        "Technology",
        "Sports",
        "Business",
        "Politics",
        "World"
    ];

    public double InteractionProbability { get; set; } = 0.10;
}

public class ReaderGenerator
{
    public static GeneratorRules LoadRules(
        string path = "config/generator-rules.json")
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Generator rules not found: {path}", path);
        }

        string json = File.ReadAllText(path);

        var rules = JsonSerializer.Deserialize<GeneratorRules>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (rules is null ||
            rules.ReaderCount <= 0 ||
            rules.Languages is null ||
            rules.Languages.Length == 0 ||
            rules.Categories is null ||
            rules.Categories.Length == 0 ||
            rules.Languages.Any(string.IsNullOrWhiteSpace) ||
            rules.Categories.Any(string.IsNullOrWhiteSpace) ||
            rules.InteractionProbability is < 0 or > 1)
        {
            throw new InvalidDataException(
                "Generator rules contain invalid values.");
        }

        return rules;
    }

    public static List<Reader> Generate(
        int seed,
        GeneratorRules? rules = null)
    {
        rules ??= LoadRules();

        var random = new Random(seed);
        var readers = new List<Reader>();

        for (int i = 1; i <= rules.ReaderCount; i++)
        {
            readers.Add(new Reader
            {
                Id = i,
                Name = $"Reader{i}",
                Language = rules.Languages[
                    random.Next(rules.Languages.Length)],
                PreferredCategories = new List<string>
                {
                    rules.Categories[
                        random.Next(rules.Categories.Length)]
                }
            });
        }

        return readers;
    }

    public static List<ReaderInteraction> GenerateInteractions(
        int seed,
        List<Reader> readers,
        List<int> articleIds,
        GeneratorRules? rules = null)
    {
        rules ??= LoadRules();

        var random = new Random(seed);
        var interactions = new List<ReaderInteraction>();

        foreach (var reader in readers)
        {
            foreach (var articleId in articleIds)
            {
                if (random.NextDouble() <
                    rules.InteractionProbability)
                {
                    interactions.Add(new ReaderInteraction
                    {
                        ReaderId = reader.Id,
                        ArticleId = articleId,
                        IsLiked = random.Next(2) == 1,
                        IsBookmarked = random.Next(2) == 1
                    });
                }
            }
        }

        return interactions;
    }
}
