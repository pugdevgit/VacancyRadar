using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Http;
using VacancyRadar.Infrastructure.Sources.Djinni;
using VacancyRadar.Infrastructure.Sources.Dou;

namespace VacancyRadar.Infrastructure.Sources;

public static class VacancySourcesServiceCollectionExtensions
{
    /// <summary>
    /// Registers all vacancy sources. Each one is available as <see cref="IVacancySource"/>,
    /// so the collector can resolve <c>IEnumerable&lt;IVacancySource&gt;</c> and run them all.
    /// </summary>
    public static IServiceCollection AddVacancySources(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<DjinniFeedParser>();
        services.AddSource<DjinniSource, DjinniOptions>(configuration, DjinniOptions.SectionName, o => o.FeedUrl);

        services.AddSingleton<DouFeedParser>();
        services.AddSource<DouSource, DouOptions>(configuration, DouOptions.SectionName, o => o.FeedUrl);

        return services;
    }

    private static void AddSource<TSource, TOptions>(
        this IServiceCollection services, IConfiguration configuration, string section, Func<TOptions, Uri?> feedUrl)
        where TSource : class, IVacancySource
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(section))
            .Validate(
                o => feedUrl(o) is { IsAbsoluteUri: true } url && url.Scheme == Uri.UriSchemeHttps,
                $"{section}:FeedUrl must be an absolute https URL.")
            .ValidateOnStart();

        // A typed client per source (not one shared name), so each source can get its own settings later.
        services.AddHttpClient<TSource>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(HttpDefaults.UserAgent);
            client.Timeout = HttpDefaults.Timeout;
        });
        services.AddTransient<IVacancySource>(sp => sp.GetRequiredService<TSource>());
    }
}
