using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Html;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Infrastructure.Sources.Djinni;

/// <summary>
/// Maps the Djinni RSS feed to <see cref="Vacancy"/> (TZ §5). It does no I/O except reading the given stream,
/// so it can be tested without HTTP.
/// </summary>
public sealed partial class DjinniFeedParser(ILogger<DjinniFeedParser> logger)
{
    public Task<IReadOnlyList<Vacancy>> ParseAsync(Stream feed, CancellationToken ct) =>
        RssVacancyReader.ParseAsync(feed, VacancySources.Djinni, VacancyNumber(), Map, logger, ct);

    // Djinni has no separate company, location or salary fields (TZ §5).
    private static Vacancy Map(RssItem item) => new(
        Source: VacancySources.Djinni,
        ExternalId: item.VacancyNumber,
        Url: item.Link,
        Title: item.Title,
        Company: null,
        Location: null,
        Salary: null,
        Description: HtmlToText.Convert(item.Description),
        PublishedAt: item.PublishedAt);

    // /jobs/863059-senior-net-engineer/ -> 863059
    [GeneratedRegex(@"^/jobs/(?<id>\d+)(?:[-/]|$)")]
    private static partial Regex VacancyNumber();
}
