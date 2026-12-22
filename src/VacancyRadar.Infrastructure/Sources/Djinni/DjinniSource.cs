using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Infrastructure.Sources.Djinni;

/// <summary>
/// Reads the Djinni RSS feed over HTTP and maps it with <see cref="DjinniFeedParser"/>.
/// The <see cref="HttpClient"/> comes from <c>IHttpClientFactory</c> with the User-Agent and timeout already set.
/// </summary>
public sealed class DjinniSource(
    HttpClient httpClient,
    IOptions<DjinniOptions> options,
    DjinniFeedParser parser,
    ILogger<DjinniSource> logger) : IVacancySource
{
    public string Name => VacancySources.Djinni;

    public async Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct)
    {
        var feedUrl = options.Value.FeedUrl
            ?? throw new InvalidOperationException($"{DjinniOptions.SectionName}:FeedUrl is not configured.");

        var vacancies = await RssVacancyReader.DownloadAsync(httpClient, feedUrl, parser.ParseAsync, ct);

        logger.LogInformation("Fetched {Count} vacancies from {Source}", vacancies.Count, Name);
        return vacancies;
    }
}
