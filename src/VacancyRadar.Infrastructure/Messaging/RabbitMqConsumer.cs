using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>
/// Reads the queue of one message type and passes the messages to <see cref="IMessageHandler{T}"/>.
/// They go through a bounded <see cref="Channel{T}"/> to a fixed number of workers, so their order is not kept.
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
    private const int PrefetchPerWorker = 10;

    /// <summary>Docker waits 10 seconds for a service to stop.</summary>
    private static readonly TimeSpan ReturnTimeout = TimeSpan.FromSeconds(3);

    private static readonly string Queue = RabbitMqTopology.RouteOf<T>().Queue;
    private static readonly string DeadLetterQueue = RabbitMqTopology.RouteOf<T>().DeadLetterQueue;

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
        var workers = options.Value.Workers;
        var prefetch = workers * PrefetchPerWorker;
        await channel.BasicQosAsync(prefetchSize: 0, (ushort)prefetch, global: false, ct);

        // RabbitMQ never sends more unconfirmed messages than this, so there is always room and writing does not wait.
        var messages = Channel.CreateBounded<Delivery>(prefetch);
        var stopped = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, e) => messages.Writer.WriteAsync(Delivery.CopyOf(e), CancellationToken.None).AsTask();
        // Raised both when the connection is lost and when RabbitMQ cancels only this consumer,
        // for example because somebody has deleted the queue.
        consumer.UnregisteredAsync += (_, _) =>
        {
            stopped.TrySetResult(consumer.ShutdownReason?.ReplyText ?? "cancelled by RabbitMQ");
            return Task.CompletedTask;
        };

        using var closing = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var working = Enumerable.Range(0, workers)
            .Select(_ => WorkAsync(channel, messages.Reader, stopped, closing.Token, ct))
            .ToArray();
        string? consumerTag = null;
        try
        {
            consumerTag = await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, ct);
            logger.LogInformation("Reading {Queue} with {Workers} workers", Queue, workers);
            return await stopped.Task.WaitAsync(ct);
        }
        finally
        {
            // A message can be confirmed only while the channel is open, so those already begun are finished first.
            await closing.CancelAsync();
            await Task.WhenAll(working);
            if (ct.IsCancellationRequested && consumerTag is not null)
            {
                await ReturnUnfinishedAsync(channel, consumerTag);
            }
        }
    }

    /// <summary>
    /// Gives back the messages that were only sent ahead. Closing the channel would return them too, but RabbitMQ counts that
    /// as a failed attempt and holds them back like after an error.
    /// </summary>
    private async Task ReturnUnfinishedAsync(IChannel channel, string consumerTag)
    {
        using var timeout = new CancellationTokenSource(ReturnTimeout);
        try
        {
            // First no new messages, otherwise RabbitMQ would send the returned ones here again.
            await channel.BasicCancelAsync(consumerTag, noWait: false, timeout.Token);
            // Zero means all messages without a confirmation. A nack is not counted as a failure, a reject would be.
            await channel.BasicNackAsync(deliveryTag: 0, multiple: true, requeue: true, timeout.Token);
        }
        catch (Exception ex)
        {
            // Nothing is lost: they return when the channel is closed, only later.
            logger.LogWarning(ex, "Messages of {Queue} were not returned at once", Queue);
        }
    }

    /// <summary>Handles messages one by one until <paramref name="closing"/>. Never throws.</summary>
    private async Task WorkAsync(
        IChannel channel, ChannelReader<Delivery> messages, TaskCompletionSource<string> stopped,
        CancellationToken closing, CancellationToken ct)
    {
        try
        {
            // Not ReadAllAsync: it would first hand out everything that was sent ahead.
            while (await messages.WaitToReadAsync(closing))
            {
                if (messages.TryRead(out var delivery))
                {
                    await HandleAsync(channel, delivery, ct);
                }
            }
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested)
        {
            // Normal shutdown or a lost connection.
        }
        catch (Exception ex)
        {
            // The message could not be confirmed, so the channel is useless: reading starts again with all workers.
            stopped.TrySetException(ex);
        }
    }

    private async Task HandleAsync(IChannel channel, Delivery delivery, CancellationToken ct)
    {
        T message;
        try
        {
            message = JsonSerializer.Deserialize<T>(delivery.Body, MessageJson.Options)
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
    private static long AttemptOf(Delivery delivery) =>
        // A message moved back from the dead-letter queue still has the old header the first time, so it is not enough.
        delivery.Redelivered && delivery.Headers?.TryGetValue("x-delivery-count", out var failures) == true
            ? Convert.ToInt64(failures, CultureInfo.InvariantCulture) + 1
            : 1;

    private sealed record Delivery(ulong DeliveryTag, bool Redelivered, IDictionary<string, object?>? Headers, byte[] Body)
    {
        /// <summary>The library uses the memory of the body again as soon as it has passed the message on.</summary>
        public static Delivery CopyOf(BasicDeliverEventArgs e) =>
            new(e.DeliveryTag, e.Redelivered, e.BasicProperties.Headers, e.Body.ToArray());
    }
}
