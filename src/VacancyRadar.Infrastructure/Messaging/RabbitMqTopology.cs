using RabbitMQ.Client;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>Where messages of one type go: the sender names the routing key, the receiver reads the queue.</summary>
public sealed record MessageRoute(string RoutingKey, string Queue)
{
    /// <summary>Holds messages that failed too often, until a person looks at them.</summary>
    public string DeadLetterQueue => $"{Queue}.dead";
}

/// <summary>
/// The exchange and the queues of the system. Creating them again changes nothing, so every service does it and
/// the order in which services start does not matter: a message sent before its receiver has ever run is not lost.
/// The settings of an existing queue cannot be changed: after changing them here, delete the queue once.
/// </summary>
public sealed class RabbitMqTopology(TimeSpan retryDelay)
{
    public const string Exchange = "vacancyradar";

    /// <summary>With <see cref="DefaultRetryDelay"/> the attempts take about 20 minutes, enough for a restart of the database.</summary>
    public const int MaxAttempts = 10;

    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(30);

    private static readonly Dictionary<Type, MessageRoute> Routes = new()
    {
        [typeof(VacancyCollected)] = new MessageRoute("vacancy.collected", "matcher.vacancy-collected"),
        [typeof(VacancyMatched)] = new MessageRoute("vacancy.matched", "notifier.vacancy-matched"),
    };

    public static MessageRoute RouteOf<T>() => Routes[typeof(T)];

    public async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: ct);

        foreach (var route in Routes.Values)
        {
            await DeclareQueueAsync(channel, route.DeadLetterQueue, [], ct);
            await DeclareQueueAsync(channel, route.Queue, RetrySettings(route), ct);
            await channel.QueueBindAsync(route.Queue, Exchange, route.RoutingKey, cancellationToken: ct);
        }
    }

    /// <summary>
    /// Quorum queues retry on their own: a failed message waits for the delay multiplied by the number of failures
    /// while other messages go on, and leaves for the dead-letter queue after the last attempt.
    /// </summary>
    private Dictionary<string, object?> RetrySettings(MessageRoute route) => new()
    {
        ["x-delayed-retry-type"] = "failed",
        ["x-delayed-retry-min"] = (long)retryDelay.TotalMilliseconds,
        ["x-delayed-retry-max"] = (long)retryDelay.TotalMilliseconds * MaxAttempts,
        // The limit counts repeated deliveries, without the first one.
        ["x-delivery-limit"] = MaxAttempts - 1,
        // The empty name is the default exchange: its routing key is the name of a queue.
        ["x-dead-letter-exchange"] = "",
        ["x-dead-letter-routing-key"] = route.DeadLetterQueue,
    };

    private static Task DeclareQueueAsync(
        IChannel channel, string queue, Dictionary<string, object?> settings, CancellationToken ct)
    {
        settings["x-queue-type"] = "quorum";
        return channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false, settings, cancellationToken: ct);
    }
}
