using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Matcher;

public static class MatcherServiceCollectionExtensions
{
    /// <summary>Registers everything the matcher needs: options, storage, scoring, reading and sending messages and the timer loop.</summary>
    public static IServiceCollection AddMatcher(this IServiceCollection services, IConfiguration configuration)
    {
        const string section = MatchingOptions.SectionName;
        services.AddOptions<MatchingOptions>()
            .Bind(configuration.GetSection(section))
            .Validate(
                o => o.MaxVacancyAgeDays is >= 1 and <= MatchingOptions.LongestVacancyAgeDays,
                $"{section}:MaxVacancyAgeDays must be from 1 to {MatchingOptions.LongestVacancyAgeDays}.")
            .Validate(
                o => o.CheckInterval > TimeSpan.Zero && o.CheckInterval <= MatchingOptions.LongestCheckInterval,
                $"{section}:CheckInterval must be above 0 and at most {MatchingOptions.LongestCheckInterval}.")
            .ValidateOnStart();

        services.AddPersistence(configuration);
        services.AddMessaging(configuration);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<VacancyMatcher>();
        services.AddMessageHandler<VacancyCollected, VacancyCollectedHandler>();
        services.AddHostedService<MatcherWorker>();
        return services;
    }
}
