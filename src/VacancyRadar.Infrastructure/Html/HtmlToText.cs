using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace VacancyRadar.Infrastructure.Html;

/// <summary>
/// Converts untrusted HTML from feeds to plain text (TZ §9). The HTML is parsed the way a browser does it
/// (AngleSharp), scripts and styles are dropped, and only text is kept, so nothing executable is stored.
/// Paragraphs, line breaks and list items become line breaks to keep the text readable.
/// </summary>
public static partial class HtmlToText
{
    private const string DroppedElements = "script, style, template, noscript, iframe, object";

    private const string BlockElements =
        "p, div, ul, ol, li, table, tr, h1, h2, h3, h4, h5, h6, blockquote, pre, section, article, header, footer";

    public static string Convert(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var parser = new HtmlParser();
        using var document = parser.ParseDocument(html);
        var body = document.Body;
        if (body is null)
        {
            return string.Empty;
        }

        foreach (var element in body.QuerySelectorAll(DroppedElements).ToList())
        {
            element.Remove();
        }

        foreach (var lineBreak in body.QuerySelectorAll("br").ToList())
        {
            lineBreak.Replace(document.CreateTextNode("\n"));
        }

        foreach (var listItem in body.QuerySelectorAll("li").ToList())
        {
            listItem.Prepend(document.CreateTextNode("- "));
        }

        foreach (var block in body.QuerySelectorAll(BlockElements).ToList())
        {
            block.Before(document.CreateTextNode("\n"));
            block.After(document.CreateTextNode("\n"));
        }

        return Normalize(body.TextContent);
    }

    private static string Normalize(string text)
    {
        var lines = text
            .Replace('\u00A0', ' ')
            .Replace("\r", string.Empty)
            .Split('\n')
            .Select(line => Spaces().Replace(line, " ").Trim());

        return LineBreaks().Replace(string.Join('\n', lines), "\n").Trim();
    }

    [GeneratedRegex(@"[ \t\f\v]+")]
    private static partial Regex Spaces();

    // Empty lines are dropped: one line break between blocks is enough for plain text.
    [GeneratedRegex(@"\n{2,}")]
    private static partial Regex LineBreaks();
}
