using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Http;
using VacancyRadar.Infrastructure.Sources.Djinni;

namespace VacancyRadar.Infrastructure.Sources;

public static class VacancySourcesServiceCollectionExtensions
{
    /// <summary>
    /// Registers all vacancy sources. Each one is available as <see cref="IVacancySource"/>,
    /// so the collector can resolve <c>IEnumerable&lt;IVacancySource&gt;</c> and run them all.
    /// </summary>
    public static IServiceCollection AddVacancySources(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DjinniOptions>()
            .Bind(configuration.GetSection(DjinniOptions.SectionName))
            .Validate(
                o => o.FeedUrl is not null && o.FeedUrl.IsAbsoluteUri && o.FeedUrl.Scheme == Uri.UriSchemeHttps,
                $"{DjinniOptions.SectionName}:FeedUrl must be an absolute https URL.")
            .ValidateOnStart();

        services.AddSingleton<DjinniFeedParser>();

        // A typed client per source (not one shared name), so each source can get its own settings later.
        services.AddHttpClient<DjinniSource>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(HttpDefaults.UserAgent);
            client.Timeout = HttpDefaults.Timeout;
        });
        services.AddTransient<IVacancySource>(sp => sp.GetRequiredService<DjinniSource>());

        return services;
    }
}
