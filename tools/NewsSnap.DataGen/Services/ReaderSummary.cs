
using NewsSnap.DataGen.Models;

namespace NewsSnap.DataGen.Services;

public static class ReaderSummary
{
    public static void Print(
        List<Reader> readers,
        List<ReaderInteraction> interactions)
    {
        Console.WriteLine("\n========== DATA SUMMARY ==========");

        Console.WriteLine($"Total readers: {readers.Count}");

        Console.WriteLine("\nReaders by language:");

        var languageGroups = readers
            .GroupBy(reader => reader.Language)
            .Select(group => new
            {
                Language = group.Key,
                Count = group.Count()
            })
            .OrderByDescending(group => group.Count);

        foreach (var group in languageGroups)
        {
            Console.WriteLine(
                $"{group.Language}: {group.Count}");
        }

        Console.WriteLine("\nReaders by preferred category:");

        var categoryGroups = readers
            .SelectMany(reader => reader.PreferredCategories)
            .GroupBy(category => category)
            .Select(group => new
            {
                Category = group.Key,
                Count = group.Count()
            })
            .OrderByDescending(group => group.Count);

        foreach (var group in categoryGroups)
        {
            Console.WriteLine(
                $"{group.Category}: {group.Count}");
        }

        int totalLikes = interactions.Count(
            interaction => interaction.IsLiked);

        int totalBookmarks = interactions.Count(
            interaction => interaction.IsBookmarked);

        Console.WriteLine("\nInteraction summary:");
        Console.WriteLine($"Total interactions: {interactions.Count}");
        Console.WriteLine($"Total likes: {totalLikes}");
        Console.WriteLine($"Total bookmarks: {totalBookmarks}");

        Console.WriteLine("===================================\n");
    }
}