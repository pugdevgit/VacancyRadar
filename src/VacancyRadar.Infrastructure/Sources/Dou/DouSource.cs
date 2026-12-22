using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Infrastructure.Sources.Dou;

/// <summary>
/// Reads the DOU RSS feed over HTTP and maps it with <see cref="DouFeedParser"/>.
/// The <see cref="HttpClient"/> comes from <c>IHttpClientFactory</c> with the User-Agent and timeout already set.
/// </summary>
public sealed class DouSource(
    HttpClient httpClient,
    IOptions<DouOptions> options,
    DouFeedParser parser,
    ILogger<DouSource> logger) : IVacancySource
{
    public string Name => VacancySources.Dou;

    public async Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct)
    {
        var feedUrl = options.Value.FeedUrl
            ?? throw new InvalidOperationException($"{DouOptions.SectionName}:FeedUrl is not configured.");

        var vacancies = await RssVacancyReader.DownloadAsync(httpClient, feedUrl, parser.ParseAsync, ct);

        logger.LogInformation("Fetched {Count} vacancies from {Source}", vacancies.Count, Name);
        return vacancies;
    }
}
