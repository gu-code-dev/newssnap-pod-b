using System.Globalization;
using System.Text;

using NewsSnap.DataGen.Models;

namespace NewsSnap.DataGen.Services;

public static class ArticleCsvImporter
{
    public static int Import(
        string inputPath,
        string outputPath,
        string errorReportPath)
    {
        var validArticles = new List<ArticleRecord>();
        var errors = new List<string>();

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException(
                "CSV input file was not found.", inputPath);
        }

        using var reader = new StreamReader(inputPath);
        string? header = reader.ReadLine();

        if (header is null ||
            !header.TrimStart('\uFEFF').Equals(
                "Id,Headline",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "CSV must contain the header: Id,Headline");
        }

        int lineNumber = 1;

        foreach (string line in File.ReadLines(inputPath).Skip(1))
        {
            lineNumber++;

            if (string.IsNullOrWhiteSpace(line))
            {
                errors.Add($"{lineNumber},{EscapeCsv(line)},Empty row");
                continue;
            }

            string[] columns = ParseCsvLine(line);

            if (columns.Length != 2)
            {
                errors.Add(
                    $"{lineNumber},{EscapeCsv(line)},Expected two columns");
                continue;
            }

            if (!int.TryParse(
                    columns[0].Trim(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int id))
            {
                errors.Add(
                    $"{lineNumber},{EscapeCsv(line)},Invalid or missing ID");
                continue;
            }

            string headline = columns[1].Trim();

            if (string.IsNullOrWhiteSpace(headline))
            {
                errors.Add(
                    $"{lineNumber},{EscapeCsv(line)},Missing headline");
                continue;
            }

            validArticles.Add(new ArticleRecord(id, headline));
        }

        string? outputDirectory = Path.GetDirectoryName(outputPath);

        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        string? errorDirectory = Path.GetDirectoryName(errorReportPath);

        if (!string.IsNullOrWhiteSpace(errorDirectory))
        {
            Directory.CreateDirectory(errorDirectory);
        }

        File.WriteAllText(
            outputPath,
            System.Text.Json.JsonSerializer.Serialize(
                validArticles,
                new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                }));

        File.WriteAllText(
            errorReportPath,
            "LineNumber,OriginalRow,Error" +
            Environment.NewLine +
            string.Join(Environment.NewLine, errors),
            Encoding.UTF8);

        Console.WriteLine($"Imported {validArticles.Count} valid articles.");
        Console.WriteLine($"Rejected {errors.Count} invalid rows.");
        Console.WriteLine($"Valid data: {Path.GetFullPath(outputPath)}");
        Console.WriteLine($"Error report: {Path.GetFullPath(errorReportPath)}");

        return validArticles.Count;
    }

    private static string[] ParseCsvLine(string line)
    {
        var columns = new List<string>();
        var value = new StringBuilder();
        bool insideQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char current = line[i];

            if (current == '"')
            {
                if (insideQuotes &&
                    i + 1 < line.Length &&
                    line[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else
                {
                    insideQuotes = !insideQuotes;
                }
            }
            else if (current == ',' && !insideQuotes)
            {
                columns.Add(value.ToString());
                value.Clear();
            }
            else
            {
                value.Append(current);
            }
        }

        columns.Add(value.ToString());
        return columns.ToArray();
    }

    private static string EscapeCsv(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}