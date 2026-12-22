using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Rss;

/// <summary>
/// The part of reading vacancies from RSS that is the same for every site. A broken item is skipped
/// with a warning; a document that is not an RSS feed fails as a whole.
/// </summary>
internal static class RssVacancyReader
{
    /// <summary>Downloads a feed and passes its content to <paramref name="parse"/>.</summary>
    public static async Task<IReadOnlyList<Vacancy>> DownloadAsync(
        HttpClient httpClient,
        Uri feedUrl,
        Func<Stream, CancellationToken, Task<IReadOnlyList<Vacancy>>> parse,
        CancellationToken ct)
    {
        using var response = await httpClient.GetAsync(feedUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await parse(stream, ct);
    }

    /// <param name="vacancyNumber">Finds the vacancy number in the path of a link, in the group <c>id</c>.</param>
    /// <param name="map">Turns a valid item into a vacancy: only this differs from site to site.</param>
    public static async Task<IReadOnlyList<Vacancy>> ParseAsync(
        Stream feed, string source, Regex vacancyNumber, Func<RssItem, Vacancy> map, ILogger logger, CancellationToken ct)
    {
        var document = await SafeXml.LoadAsync(feed, ct);
        var channel = document.Root is { Name.LocalName: "rss" } root ? root.Element("channel") : null;
        if (channel is null)
        {
            throw new FormatException($"The response of {source} is not an RSS 2.0 feed.");
        }

        var vacancies = new List<Vacancy>();
        var skipped = 0;
        foreach (var element in channel.Elements("item"))
        {
            if (TryReadItem(element, vacancyNumber, out var item, out var reason))
            {
                vacancies.Add(map(item));
            }
            else
            {
                skipped++;
                logger.LogWarning("Skipped a {Source} feed item: {Reason}", source, reason);
            }
        }

        logger.LogInformation(
            "Parsed {Source} feed: {Parsed} vacancies, {Skipped} skipped", source, vacancies.Count, skipped);
        return vacancies;
    }

    private static bool TryReadItem(
        XElement element,
        Regex vacancyNumber,
        [NotNullWhen(true)] out RssItem? item,
        [NotNullWhen(false)] out string? reason)
    {
        item = null;

        var link = element.Element("link")?.Value.Trim();
        if (!Uri.TryCreate(link, UriKind.Absolute, out var url)
            || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
        {
            reason = "link is missing or is not an absolute http(s) URL";
            return false;
        }

        var number = vacancyNumber.Match(url.AbsolutePath);
        if (!number.Success)
        {
            reason = $"no vacancy number in link {url}";
            return false;
        }

        var title = element.Element("title")?.Value.Trim();
        if (string.IsNullOrEmpty(title))
        {
            reason = $"title is missing in {url}";
            return false;
        }

        if (!Rfc822Date.TryParse(element.Element("pubDate")?.Value, out var publishedAt))
        {
            reason = $"pubDate is missing or invalid in {url}";
            return false;
        }

        item = new RssItem(number.Groups["id"].Value, url, title, element.Element("description")?.Value, publishedAt);
        reason = null;
        return true;
    }
}
