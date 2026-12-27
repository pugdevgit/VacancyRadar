using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Infrastructure.Sources;

namespace VacancyRadar.Collector;

public static class CollectorServiceCollectionExtensions
{
    /// <summary>Registers everything the collector needs: options, sources, storage, sending messages and the three loops.</summary>
    public static IServiceCollection AddCollector(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CollectorOptions>()
            .Bind(configuration.GetSection(CollectorOptions.SectionName))
            .Validate(
                o => o.Interval >= CollectorOptions.MinimumInterval,
                $"{CollectorOptions.SectionName}:Interval must be at least {CollectorOptions.MinimumInterval}.")
            .Validate(
                o => o.OutboxInterval > TimeSpan.Zero && o.OutboxInterval <= CollectorOptions.LongestOutboxInterval,
                $"{CollectorOptions.SectionName}:OutboxInterval must be above 0 and at most {CollectorOptions.LongestOutboxInterval}.")
            .Validate(
                o => o.KeepVacanciesDays is 0 or (>= CollectorOptions.ShortestKeepDays and <= CollectorOptions.LongestKeepDays),
                $"{CollectorOptions.SectionName}:KeepVacanciesDays must be 0 or from {CollectorOptions.ShortestKeepDays} to {CollectorOptions.LongestKeepDays}.")
            .ValidateOnStart();

        services.AddVacancySources(configuration);
        services.AddPersistence(configuration);
        services.AddMessaging(configuration);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<VacancyCollector>();
        services.AddHostedService<CollectorWorker>();
        services.AddHostedService<OutboxWorker>();
        services.AddHostedService<CleanupWorker>();
        return services;
    }
}
