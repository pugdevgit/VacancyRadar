using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>
/// Reads the queue of one message type and passes the messages to <see cref="IMessageHandler{T}"/> one by one.
/// A message leaves the queue only after it was handled, so a crash in between repeats it instead of losing it.
/// Reading has a connection of its own, not the one for sending. RabbitMQ recommends it: a server without memory blocks
/// connections that send, but handled messages can still be confirmed. Besides, closing a channel waits for the handler and
/// blocks the connection, so a handler that is sending a message would wait for an answer that cannot arrive.
/// </summary>
public sealed class RabbitMqConsumer<T>(
    IOptions<RabbitMqOptions> options,
    RabbitMqTopology topology,
    IServiceScopeFactory scopeFactory,
    ILogger<RabbitMqConsumer<T>> logger) : BackgroundService where T : notnull
{
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>How many messages RabbitMQ sends ahead, so the next one is already here when the previous one is done.</summary>
    private const ushort Prefetch = 10;

    private static readonly string Queue = RabbitMqTopology.RouteOf<T>().Queue;
    private static readonly string DeadLetterQueue = RabbitMqTopology.RouteOf<T>().DeadLetterQueue;

    private Task _currentMessage = Task.CompletedTask;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var reason = await ConsumeUntilStoppedAsync(stoppingToken);
                logger.LogWarning("Reading {Queue} stopped: {Reason}; next attempt in {Delay}", Queue, reason, ReconnectDelay);
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown. Messages that are not confirmed yet return to the queue.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Reading {Queue} failed; next attempt in {Delay}", Queue, ReconnectDelay);
                await Task.Delay(ReconnectDelay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    /// <summary>Returns the reason when the connection was lost or RabbitMQ has cancelled the consumer.</summary>
    private async Task<string> ConsumeUntilStoppedAsync(CancellationToken ct)
    {
        await using var connection = new RabbitMqConnection(options, topology);
        await using var channel = await connection.OpenChannelAsync(channelOptions: null, ct);
        await channel.BasicQosAsync(prefetchSize: 0, Prefetch, global: false, ct);

        var stopped = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => _currentMessage = HandleAsync(channel, delivery, ct);
        // Raised both when the connection is lost and when RabbitMQ cancels only this consumer,
        // for example because somebody has deleted the queue.
        consumer.UnregisteredAsync += (_, _) =>
        {
            stopped.TrySetResult(consumer.ShutdownReason?.ReplyText ?? "cancelled by RabbitMQ");
            return Task.CompletedTask;
        };

        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, ct);
        logger.LogInformation("Reading {Queue}", Queue);
        try
        {
            return await stopped.Task.WaitAsync(ct);
        }
        finally
        {
            // A message can be confirmed only while the channel is open, so the current one is finished first.
            await _currentMessage.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            // Sent ahead, but the service is stopping: without a confirmation the message returns to the queue.
            return;
        }

        T message;
        try
        {
            message = JsonSerializer.Deserialize<T>(delivery.Body.Span, MessageJson.Options)
                ?? throw new JsonException("The message is null.");
        }
        catch (JsonException ex)
        {
            // Another attempt would fail the same way, so it goes straight to the dead-letter queue.
            logger.LogError(ex, "Unreadable message in {Queue}; it was moved to {DeadLetterQueue}", Queue, DeadLetterQueue);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, ct);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IMessageHandler<T>>().HandleAsync(message, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogFailure(ex, message, AttemptOf(delivery));
            // Not BasicNack: RabbitMQ counts only rejected messages as failed, others would be repeated forever.
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: true, ct);
            return;
        }

        // Also when the service is stopping: the work is done, so the message must not come again.
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
    }

    private void LogFailure(Exception ex, T message, long attempt)
    {
        if (attempt < RabbitMqTopology.MaxAttempts)
        {
            logger.LogWarning(
                ex, "Handling {Message} failed, attempt {Attempt} of {MaxAttempts}; RabbitMQ delivers it again later",
                message, attempt, RabbitMqTopology.MaxAttempts);
            return;
        }

        // The only failure that needs a person: README.md tells what to do.
        logger.LogError(
            ex, "Handling {Message} failed {MaxAttempts} times; it was moved to {DeadLetterQueue}",
            message, RabbitMqTopology.MaxAttempts, DeadLetterQueue);
    }

    /// <summary>The number of this attempt, from 1.</summary>
    private static long AttemptOf(BasicDeliverEventArgs delivery) =>
        // A message moved back from the dead-letter queue still has the old header the first time, so it is not enough.
        delivery.Redelivered && delivery.BasicProperties.Headers?.TryGetValue("x-delivery-count", out var failures) == true
            ? Convert.ToInt64(failures, CultureInfo.InvariantCulture) + 1
            : 1;
}
