using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Email;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Infrastructure.Telegram;

namespace VacancyRadar.Notifier;

public static class NotifierServiceCollectionExtensions
{
    /// <summary>Registers everything the notifier needs: options, storage, channels, reading messages and the sending loop.</summary>
    public static IServiceCollection AddNotifier(this IServiceCollection services, IConfiguration configuration)
    {
        const string section = NotifierOptions.SectionName;
        services.AddOptions<NotifierOptions>()
            .Bind(configuration.GetSection(section))
            .Validate(
                o => o.BatchDelay >= TimeSpan.Zero && o.BatchDelay <= NotifierOptions.LongestBatchDelay,
                $"{section}:BatchDelay must be from 0 to {NotifierOptions.LongestBatchDelay}.")
            .Validate(
                o => o.CheckInterval > TimeSpan.Zero && o.CheckInterval <= NotifierOptions.LongestCheckInterval,
                $"{section}:CheckInterval must be above 0 and at most {NotifierOptions.LongestCheckInterval}.")
            .ValidateOnStart();

        services.AddPersistence(configuration);
        services.AddEmail(configuration);
        services.AddTelegram(configuration);
        services.AddMessaging(configuration);
        services.AddSingleton<NotificationSignal>();
        services.AddMessageHandler<VacancyMatched, VacancyMatchedHandler>();
        services.AddScoped<VacancyNotifier>();
        services.AddHostedService<NotifierWorker>();
        return services;
    }
}
