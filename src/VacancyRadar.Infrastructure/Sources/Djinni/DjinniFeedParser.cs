using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Html;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Infrastructure.Sources.Djinni;

/// <summary>
/// Maps the Djinni RSS feed to <see cref="Vacancy"/> (TZ §5). It does no I/O except reading the given stream,
/// so it can be tested without HTTP. A broken item is skipped with a warning; a document that is not
/// an RSS feed fails as a whole.
/// </summary>
public sealed partial class DjinniFeedParser(ILogger<DjinniFeedParser> logger)
{
    public async Task<IReadOnlyList<Vacancy>> ParseAsync(Stream feed, CancellationToken ct)
    {
        var document = await SafeXml.LoadAsync(feed, ct);
        var channel = document.Root is { Name.LocalName: "rss" } root ? root.Element("channel") : null;
        if (channel is null)
        {
            throw new FormatException("The Djinni response is not an RSS 2.0 feed.");
        }

        var vacancies = new List<Vacancy>();
        var skipped = 0;
        foreach (var item in channel.Elements("item"))
        {
            if (TryParseItem(item, out var vacancy, out var reason))
            {
                vacancies.Add(vacancy);
            }
            else
            {
                skipped++;
                logger.LogWarning("Skipped a {Source} feed item: {Reason}", VacancySources.Djinni, reason);
            }
        }

        logger.LogInformation(
            "Parsed {Source} feed: {Parsed} vacancies, {Skipped} skipped",
            VacancySources.Djinni, vacancies.Count, skipped);
        return vacancies;
    }

    private static bool TryParseItem(
        XElement item,
        [NotNullWhen(true)] out Vacancy? vacancy,
        [NotNullWhen(false)] out string? reason)
    {
        vacancy = null;

        var link = item.Element("link")?.Value.Trim();
        if (!Uri.TryCreate(link, UriKind.Absolute, out var url)
            || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
        {
            reason = "link is missing or is not an absolute http(s) URL";
            return false;
        }

        // The duplicate key is the vacancy number from the link: /jobs/863059-senior-net-engineer/ -> 863059.
        var number = VacancyNumber().Match(url.AbsolutePath);
        if (!number.Success)
        {
            reason = $"no vacancy number in link {url}";
            return false;
        }

        var title = item.Element("title")?.Value.Trim();
        if (string.IsNullOrEmpty(title))
        {
            reason = $"title is missing in {url}";
            return false;
        }

        if (!Rfc822Date.TryParse(item.Element("pubDate")?.Value, out var publishedAt))
        {
            reason = $"pubDate is missing or invalid in {url}";
            return false;
        }

        // Djinni has no separate company, location or salary fields (TZ §5).
        vacancy = new Vacancy(
            Source: VacancySources.Djinni,
            ExternalId: number.Groups["id"].Value,
            Url: url,
            Title: title,
            Company: null,
            Location: null,
            Salary: null,
            Description: HtmlToText.Convert(item.Element("description")?.Value),
            PublishedAt: publishedAt);
        reason = null;
        return true;
    }

    [GeneratedRegex(@"^/jobs/(?<id>\d+)(?:[-/]|$)")]
    private static partial Regex VacancyNumber();
}
