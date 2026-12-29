
using System.ServiceModel.Syndication;
using System.Xml;

using AngleSharp.Dom;
using AngleSharp.Html.Parser;

using NewsSnap.PipelineWorker.Models;

namespace NewsSnap.PipelineWorker.Services;

public class RssFeedService(HttpClient httpClient)
{
    public async Task<List<NewsArticle>> FetchAsync(
        string sourceName,
        string url,
        string language,
        string category,
        CancellationToken ct)
    {
        var articles = new List<NewsArticle>();

        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        request.Headers.UserAgent.ParseAdd("NewsSnapRSSReader/1.0");

        request.Headers.Accept.ParseAdd("application/rss+xml");
        request.Headers.Accept.ParseAdd("application/atom+xml");
        request.Headers.Accept.ParseAdd("application/xml");
        request.Headers.Accept.ParseAdd("text/xml");

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct);

        response.EnsureSuccessStatusCode();

        await using var stream =
            await response.Content.ReadAsStreamAsync(ct);

        using var reader = XmlReader.Create(stream);

        var feed = SyndicationFeed.Load(reader);

        if (feed == null)
            return articles;

        var parser = new HtmlParser();

        foreach (var item in feed.Items)
        {
            var link = item.Links.FirstOrDefault()?.Uri?.ToString();

            if (string.IsNullOrWhiteSpace(link))
                continue;

            var html = item.Summary?.Text ?? "";

            var cleanText = ExtractCleanText(html, parser);

            var extract = cleanText.Length > 300
                ? cleanText[..300]
                : cleanText;

            articles.Add(new NewsArticle
            {
                SourceName = sourceName,
                Headline = item.Title?.Text ?? "",
                Link = link,
                PublishedAt = item.PublishDate == default
                    ? DateTimeOffset.UtcNow
                    : item.PublishDate,
                Extract = extract,
                Language = language,
                Category = category
            });
        }

        return articles;
    }

    internal static string RemoveScriptAndStyleTags(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var parser = new HtmlParser();
        using var document = parser.ParseDocument(html);

        RemoveScriptAndStyleElements(document);

        return document.Body?.InnerHtml ?? string.Empty;
    }

    private static string ExtractCleanText(string html, HtmlParser parser)
    {
        using var document = parser.ParseDocument(html);

        RemoveScriptAndStyleElements(document);

        var cleanText = document.Body?.TextContent ?? "";

        return string.Join(
            " ",
            cleanText.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));
    }

    private static void RemoveScriptAndStyleElements(IDocument document)
    {
        foreach (var element in document.QuerySelectorAll("script, style").ToList())
        {
            element.Remove();
        }
    }
}
