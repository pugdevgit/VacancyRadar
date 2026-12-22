using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Html;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Infrastructure.Sources.Dou;

/// <summary>
/// Maps the DOU RSS feed to <see cref="Vacancy"/> (TZ §5). It does no I/O except reading the given stream,
/// so it can be tested without HTTP.
/// </summary>
public sealed partial class DouFeedParser(ILogger<DouFeedParser> logger)
{
    public Task<IReadOnlyList<Vacancy>> ParseAsync(Stream feed, CancellationToken ct) =>
        RssVacancyReader.ParseAsync(feed, VacancySources.Dou, VacancyNumber(), Map, logger, ct);

    private static Vacancy Map(RssItem item)
    {
        var title = DouTitle.Parse(item.Title);
        return new Vacancy(
            Source: VacancySources.Dou,
            ExternalId: item.VacancyNumber,
            // Without "?utm_source=jobsrss", which only counts clicks.
            Url: new Uri(item.Link.GetLeftPart(UriPartial.Path)),
            Title: title.Position,
            Company: title.Company,
            Location: title.Location,
            Salary: title.Salary,
            Description: HtmlToText.Convert(item.Description),
            PublishedAt: item.PublishedAt);
    }

    // /companies/contoso/vacancies/380573/ -> 380573
    [GeneratedRegex(@"^/companies/[^/]+/vacancies/(?<id>\d+)(?:/|$)")]
    private static partial Regex VacancyNumber();
}
