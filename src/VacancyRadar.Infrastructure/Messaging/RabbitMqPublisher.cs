using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>Sends messages and waits until RabbitMQ has confirmed that each of them is stored.</summary>
public sealed class RabbitMqPublisher(RabbitMqConnection connection, IOptions<RabbitMqOptions> options) : IMessagePublisher
{
    // With tracking, BasicPublishAsync returns after the confirmation and throws if the message was refused.
    private static readonly CreateChannelOptions WithConfirmations = new(
        publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

    public async Task PublishAsync<T>(IReadOnlyCollection<T> messages, CancellationToken ct) where T : notnull
    {
        if (messages.Count == 0)
        {
            return;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.Timeout);
        try
        {
            await using var channel = await connection.OpenChannelAsync(WithConfirmations, timeout.Token);
            foreach (var message in messages)
            {
                await channel.BasicPublishAsync(
                    RabbitMqTopology.Exchange,
                    RabbitMqTopology.RouteOf<T>().RoutingKey,
                    // A message that reaches no queue is an error, not a silent loss.
                    mandatory: true,
                    new BasicProperties { ContentType = "application/json", Persistent = true },
                    JsonSerializer.SerializeToUtf8Bytes(message, MessageJson.Options),
                    timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"RabbitMQ did not confirm the messages within {options.Value.Timeout}.");
        }
    }
}
