using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Registers sending messages through RabbitMQ; wrong settings stop the program at startup.</summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        const string section = RabbitMqOptions.SectionName;
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(section))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host), $"{section}:Host is not configured.")
            .Validate(o => o.Port is > 0 and <= 65535, $"{section}:Port must be from 1 to 65535.")
            .Validate(o => o.Timeout > TimeSpan.Zero, $"{section}:Timeout must be above zero.")
            .Validate(
                o => o.Workers is >= 1 and <= RabbitMqOptions.MostWorkers,
                $"{section}:Workers must be from 1 to {RabbitMqOptions.MostWorkers}.")
            .ValidateOnStart();

        services.AddSingleton(new RabbitMqTopology(RabbitMqTopology.DefaultRetryDelay));
        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        return services;
    }

    /// <summary>Starts reading messages of one type; needs <see cref="AddMessaging"/>.</summary>
    public static IServiceCollection AddMessageHandler<TMessage, THandler>(this IServiceCollection services)
        where TMessage : notnull
        where THandler : class, IMessageHandler<TMessage>
    {
        services.AddScoped<IMessageHandler<TMessage>, THandler>();
        services.AddHostedService<RabbitMqConsumer<TMessage>>();
        return services;
    }
}
