
using System.Text.Json;

using NewsSnap.DataGen.Models;
using NewsSnap.DataGen.Services;

string command = args.Length > 0
    ? args[0].ToLowerInvariant()
    : "readers";

int seed = 42;

for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i].Equals("--seed", StringComparison.OrdinalIgnoreCase) &&
        int.TryParse(args[i + 1], out int parsedSeed))
    {
        seed = parsedSeed;
    }
}

switch (command)
{
    case "import":
        string importInput = GetOption(args, "--input")
            ?? Path.Combine("data", "articles-import.csv");

        string importOutput = GetOption(args, "--output")
            ?? Path.Combine("data", "articles.json");

        string errorReport = GetOption(args, "--errors")
            ?? Path.Combine("data", "import-errors.csv");

        try
        {
            ArticleCsvImporter.Import(
                importInput,
                importOutput,
                errorReport);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Import failed: {ex.Message}");
            Environment.ExitCode = 1;
        }

        break;

    case "readers":
    case "generate":
        try
        {
            GeneratorRules rules = ReaderGenerator.LoadRules();

            string articlesPath = Path.Combine("data", "articles.json");

            if (!File.Exists(articlesPath))
            {
                throw new FileNotFoundException(
                    $"Article input not found at '{articlesPath}'.");
            }

            string articlesJson = File.ReadAllText(articlesPath);

            List<ArticleRecord> articles =
                JsonSerializer.Deserialize<List<ArticleRecord>>(
                    articlesJson) ?? [];

            if (articles.Count == 0)
            {
                throw new InvalidDataException("No articles found.");
            }

            List<int> articleIds = articles
                .Select(article => article.Id)
                .Distinct()
                .ToList();

            List<Reader> readers = ReaderGenerator.Generate(seed, rules);

            List<ReaderInteraction> interactions =
                ReaderGenerator.GenerateInteractions(
                    seed,
                    readers,
                    articleIds,
                    rules);

            Directory.CreateDirectory("data/generated");

            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            File.WriteAllText(
                "data/generated/readers.json",
                JsonSerializer.Serialize(readers, options));

            File.WriteAllText(
                "data/generated/interactions.json",
                JsonSerializer.Serialize(interactions, options));

            Console.WriteLine(
                $"Generated {readers.Count} readers and " +
                $"{interactions.Count} interactions using seed {seed}.");

            ReaderSummary.Print(readers, interactions);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Generation failed: {ex.Message}");
            Environment.ExitCode = 1;
        }

        break;

    case "pairs":
        string inputPath =
            GetOption(args, "--input")
            ?? Path.Combine("data", "articles.json");

        int maxPairs =
            int.TryParse(GetOption(args, "--max-pairs"), out int parsedMax)
                ? parsedMax
                : 500;

        string outputPath = Path.Combine("data", "pairs.csv");

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine(
                $"Article input not found at '{inputPath}'.");
            Environment.ExitCode = 1;
            break;
        }

        string json = File.ReadAllText(inputPath);

        var pairArticles =
            JsonSerializer.Deserialize<List<ArticleRecord>>(json) ?? [];

        int exportedCount = ArticlePairExporter.ExportPairsCsv(
            pairArticles,
            outputPath,
            maxPairs,
            seed);

        Console.WriteLine(
            $"Exported {exportedCount} article pairs to " +
            $"{Path.GetFullPath(outputPath)}.");

        break;

    default:
        Console.Error.WriteLine(
            $"Unknown command '{command}'. Use import, readers, generate, or pairs.");
        Environment.ExitCode = 1;
        break;
}

static string? GetOption(string[] args, string name)
{
    for (int i = 0; i < args.Length - 1; i++)
    {
        if (args[i].Equals(
            name,
            StringComparison.OrdinalIgnoreCase))
        {
            return args[i + 1];
        }
    }

    return null;
}