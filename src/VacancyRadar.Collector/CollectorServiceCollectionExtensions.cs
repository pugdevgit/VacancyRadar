using VacancyRadar.Infrastructure.Email;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Infrastructure.Sources;

namespace VacancyRadar.Collector;

public static class CollectorServiceCollectionExtensions
{
    /// <summary>Registers everything the collector needs: options, sources, storage, scoring, emails and the timer loop.</summary>
    public static IServiceCollection AddCollector(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CollectorOptions>()
            .Bind(configuration.GetSection(CollectorOptions.SectionName))
            .Validate(
                o => o.Interval >= CollectorOptions.MinimumInterval,
                $"{CollectorOptions.SectionName}:Interval must be at least {CollectorOptions.MinimumInterval}.")
            .ValidateOnStart();

        services.AddOptions<MatchingOptions>()
            .Bind(configuration.GetSection(MatchingOptions.SectionName))
            .Validate(
                o => o.MaxVacancyAgeDays is >= 1 and <= MatchingOptions.LongestVacancyAgeDays,
                $"{MatchingOptions.SectionName}:{nameof(MatchingOptions.MaxVacancyAgeDays)} must be " +
                $"from 1 to {MatchingOptions.LongestVacancyAgeDays}.")
            .ValidateOnStart();

        services.AddVacancySources(configuration);
        services.AddPersistence(configuration);
        services.AddEmail(configuration);
        services.AddScoped<VacancyCollector>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<VacancyMatcher>();
        services.AddScoped<VacancyNotifier>();
        services.AddHostedService<CollectorWorker>();
        return services;
    }
}
