using System.Globalization;

using NewsSnap.ML.Trainer;
using NewsSnap.ML.Trainer.Ranking;

var command = string.Join(' ', args.TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal)))
    .ToLowerInvariant();

switch (command)
{
    case "train dedup":
        {
            var options = new DedupOptions(
                DataPath: GetOption(args, "--data") ?? Path.Combine("data", "dedup", "articles.json"),
                PairsPath: GetOption(args, "--pairs") ?? Path.Combine("data", "pairs.csv"),
                MetricsPath: GetOption(args, "--metrics") ?? Path.Combine("models", "metrics.json"),
                ModelPath: GetOption(args, "--model") ?? Path.Combine("models", "dedup-featurizer.zip"),
                HandCheckDay: DateOnly.Parse(
                    GetOption(args, "--hand-check-day") ?? "2026-12-24", CultureInfo.InvariantCulture));

            return DedupTrainer.Run(options);
        }

    case "train ranking":
        {
            var options = new RankingOptions(
                MetricsPath: GetOption(args, "--metrics") ?? Path.Combine("models", "metrics.json"),
                ModelPath: GetOption(args, "--model") ?? Path.Combine("models", "ranking-mf.zip"),
                DataPath: GetOption(args, "--data") ?? Path.Combine("data", "ranking", "interactions.csv"));

            return RankingTrainer.Run(options);
        }

    default:
        Console.WriteLine("Usage: dotnet run --project src/NewsSnap.ML.Trainer -- train dedup | train ranking");
        Console.WriteLine("Options: --data, --metrics, --model (dedup also: --pairs, --hand-check-day yyyy-MM-dd)");
        return command is "" or "help" ? 0 : 1;
}

static string? GetOption(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    }

    return null;
}