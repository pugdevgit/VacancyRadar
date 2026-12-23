using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Messaging;

[Collection(RabbitMqCollection.Name)]
public sealed class RabbitMqConsumerTests(RabbitMqFixture rabbit) : IAsyncLifetime
{
    private static readonly MessageRoute Route = RabbitMqTopology.RouteOf<VacancyCollected>();
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly RabbitMqConnection _connection = rabbit.CreateConnection();
    private readonly RecordingHandler _handler = new();
    private readonly RecordingLogger<RabbitMqConsumer<VacancyCollected>> _logger = new();
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ServiceProvider _services = null!;
    private RabbitMqConsumer<VacancyCollected> _consumer = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await rabbit.ResetAsync();
        _services = new ServiceCollection()
            .AddScoped<IMessageHandler<VacancyCollected>>(_ => _handler)
            .BuildServiceProvider();
        UseWorkers(1);
    }

    private void UseWorkers(int workers)
    {
        var settings = rabbit.Settings;
        settings.Workers = workers;
        _consumer = new RabbitMqConsumer<VacancyCollected>(
            Options.Create(settings), RabbitMqFixture.Topology, _services.GetRequiredService<IServiceScopeFactory>(), _logger)
        {
            ReconnectDelay = TimeSpan.FromMilliseconds(200),
        };
    }

    public async ValueTask DisposeAsync()
    {
        // A failed test must not leave a handler waiting: the consumer would never stop.
        _release.TrySetResult();
        await _consumer.StopAsync(CancellationToken.None);
        _consumer.Dispose();
        await _connection.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task Handled_messages_leave_the_queue()
    {
        await PublishAsync(1, 2);
        await _consumer.StartAsync(Ct);
        await PublishAsync(3);

        await UntilAsync(() => _handler.Seen.Count == 3);

        await _consumer.StopAsync(Ct);
        // Messages that were not confirmed would return to the queue meanwhile.
        await Task.Delay(500, Ct);
        Assert.Equal([1, 2, 3], _handler.Seen);
        Assert.Equal(0u, await CountAsync(Route.Queue));
        Assert.Equal(0u, await CountAsync(Route.DeadLetterQueue));
    }

    [Fact]
    public async Task Failed_message_is_tried_again_and_does_not_hold_up_the_next_one()
    {
        _handler.OnMessage = (id, attempt, _) => id == 1 && attempt <= 2
            ? throw new InvalidOperationException("Database is down")
            : Task.CompletedTask;
        await PublishAsync(1, 2);

        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 4);

        Assert.Equal([1, 2, 1, 1], _handler.Seen);
        await _consumer.StopAsync(Ct);
        Assert.Equal(0u, await CountAsync(Route.Queue));
        Assert.Equal(0u, await CountAsync(Route.DeadLetterQueue));
    }

    [Fact]
    public async Task Message_that_always_fails_ends_in_the_dead_letter_queue()
    {
        _handler.OnMessage = (_, _, _) => throw new InvalidOperationException("Always");
        await PublishAsync(1);

        var stopwatch = Stopwatch.StartNew();
        await _consumer.StartAsync(Ct);
        await UntilAsync(async () => await CountAsync(Route.DeadLetterQueue) == 1);

        Assert.Equal(RabbitMqTopology.MaxAttempts, _handler.Seen.Count);
        // The pauses grow from 50 to 450 ms, 2.25 seconds in total.
        Assert.InRange(stopwatch.Elapsed.TotalSeconds, 2, Patience.TotalSeconds);
        Assert.Equal(0u, await CountAsync(Route.Queue));
        AssertFailuresAreLogged(_logger.Entries);
    }

    /// <summary>What the button "Move messages" of the management panel does, after the cause was not really fixed.</summary>
    [Fact]
    public async Task Message_moved_back_from_the_dead_letter_queue_gets_all_attempts_again()
    {
        _handler.OnMessage = (_, _, _) => throw new InvalidOperationException("Always");
        await PublishAsync(1);
        await _consumer.StartAsync(Ct);
        await UntilAsync(async () => await CountAsync(Route.DeadLetterQueue) == 1);
        var before = _logger.Entries.Count;

        await using (var channel = await _connection.OpenChannelAsync(null, Ct))
        {
            var dead = await channel.BasicGetAsync(Route.DeadLetterQueue, autoAck: true, Ct);
            await channel.BasicPublishAsync(
                exchange: "", Route.Queue, mandatory: true, new BasicProperties(dead!.BasicProperties), dead.Body, Ct);
        }

        await UntilAsync(async () => await CountAsync(Route.DeadLetterQueue) == 1);

        Assert.Equal(RabbitMqTopology.MaxAttempts * 2, _handler.Seen.Count);
        AssertFailuresAreLogged(_logger.Entries.Skip(before));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task Unreadable_message_goes_to_the_dead_letter_queue_at_once(string body)
    {
        await using (var channel = await _connection.OpenChannelAsync(null, Ct))
        {
            await channel.BasicPublishAsync(
                RabbitMqTopology.Exchange, Route.RoutingKey, Encoding.UTF8.GetBytes(body), Ct);
        }

        await _consumer.StartAsync(Ct);
        await UntilAsync(async () => await CountAsync(Route.DeadLetterQueue) == 1);

        Assert.Empty(_handler.Seen);
        await using var reader = await _connection.OpenChannelAsync(null, Ct);
        var dead = await reader.BasicGetAsync(Route.DeadLetterQueue, autoAck: true, Ct);
        Assert.Equal(body, Encoding.UTF8.GetString(dead!.Body.Span));
        // After repeated attempts the reason would be "delivery_limit".
        Assert.Equal("rejected", Encoding.UTF8.GetString((byte[])dead.BasicProperties.Headers!["x-first-death-reason"]!));
        var (level, text) = Assert.Single(_logger.Entries, e => e.Level >= LogLevel.Warning);
        Assert.Equal(LogLevel.Error, level);
        Assert.Contains(Route.DeadLetterQueue, text);
    }

    [Fact]
    public async Task Message_returns_to_the_queue_when_the_service_stops_while_handling_it()
    {
        _handler.OnMessage = (_, _, ct) => Task.Delay(Timeout.Infinite, ct);
        await PublishAsync(1);
        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 1);

        await _consumer.StopAsync(Ct).WaitAsync(Patience, Ct);

        await UntilAsync(async () => await CountAsync(Route.Queue) == 1);
    }

    /// <summary>A service that is restarted often must not send good messages to the dead-letter queue.</summary>
    [Fact]
    public async Task Stopping_is_not_counted_as_a_failed_attempt()
    {
        _handler.OnMessage = (_, _, ct) => Task.Delay(Timeout.Infinite, ct);
        await PublishAsync(1, 2);

        for (var restart = 1; restart <= RabbitMqTopology.MaxAttempts + 1; restart++)
        {
            var seen = _handler.Seen.Count;
            await _consumer.StartAsync(Ct);
            await UntilAsync(() => _handler.Seen.Count > seen);
            await _consumer.StopAsync(Ct).WaitAsync(Patience, Ct);
        }

        await UntilAsync(async () => await CountAsync(Route.Queue) == 2);
        Assert.Equal(0u, await CountAsync(Route.DeadLetterQueue));
        Assert.DoesNotContain(_logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Stopping_service_finishes_the_current_message_and_starts_no_other()
    {
        _handler.OnMessage = (_, _, _) => _release.Task;
        await PublishAsync(1, 2);
        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 1);

        var stop = _consumer.StopAsync(Ct);
        _release.SetResult();
        await stop.WaitAsync(Patience, Ct);

        // Only the second message is back; the first one is confirmed, although the stop had already begun.
        await UntilAsync(async () => await CountAsync(Route.Queue) > 0);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);
        Assert.Equal(1u, await CountAsync(Route.Queue));
        Assert.Equal([1L], _handler.Seen);
    }

    [Fact]
    public async Task Workers_handle_messages_at_the_same_time_but_not_more_than_allowed()
    {
        UseWorkers(4);
        _handler.OnMessage = (_, _, _) => _release.Task;
        await PublishAsync(1, 2, 3, 4, 5, 6);

        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 4);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);
        Assert.Equal(4, _handler.Seen.Count);

        _release.SetResult();
        await UntilAsync(() => _handler.Seen.Count == 6);
    }

    [Fact]
    public async Task Slow_message_does_not_hold_up_the_others()
    {
        UseWorkers(2);
        _handler.OnMessage = (id, _, _) => id == 1 ? _release.Task : Task.CompletedTask;
        await PublishAsync(1, 2, 3, 4, 5);

        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 5);
    }

    /// <summary>The library reuses the memory of a message, so without a copy the workers would read parts of later ones.</summary>
    [Fact]
    public async Task Every_message_reaches_exactly_one_worker_unchanged()
    {
        UseWorkers(4);
        _handler.OnMessage = (_, _, _) => Task.Delay(1, Ct);
        var ids = Enumerable.Range(1, 500).Select(i => (long)i * 1_000_003).ToArray();
        await PublishAsync(ids);

        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count >= ids.Length);
        await _consumer.StopAsync(Ct);

        Assert.Equal(ids, _handler.Seen.Order());
        Assert.DoesNotContain(_logger.Entries, e => e.Level >= LogLevel.Warning);
        Assert.Equal(0u, await CountAsync(Route.Queue));
    }

    [Fact]
    public async Task Stopping_service_finishes_the_messages_of_all_workers_and_returns_the_rest()
    {
        UseWorkers(4);
        _handler.OnMessage = (_, _, _) => _release.Task;
        await PublishAsync(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        await _consumer.StartAsync(Ct);
        await UntilAsync(() => _handler.Seen.Count == 4);

        var stop = _consumer.StopAsync(Ct);
        _release.SetResult();
        await stop.WaitAsync(Patience, Ct);

        await UntilAsync(async () => await CountAsync(Route.Queue) > 0);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);
        Assert.Equal(6u, await CountAsync(Route.Queue));
        Assert.Equal(4, _handler.Seen.Count);
    }

    /// <summary>With one connection for reading and sending this took 20 seconds, longer than Docker waits.</summary>
    [Fact]
    public async Task Handler_can_still_send_a_message_while_the_service_stops()
    {
        var started = new TaskCompletionSource();
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddMessaging(new ConfigurationBuilder().Build())
            .AddSingleton(Options.Create(rabbit.Settings))
            .AddSingleton(RabbitMqFixture.Topology)
            .AddSingleton(started)
            .AddMessageHandler<VacancyCollected, SendingHandler>()
            .BuildServiceProvider();
        var reader = provider.GetServices<IHostedService>().Single(s => s is RabbitMqConsumer<VacancyCollected>);
        await PublishAsync(1);
        await reader.StartAsync(Ct);
        await started.Task.WaitAsync(Patience, Ct);

        await reader.StopAsync(Ct).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        Assert.Equal(1u, await CountAsync(RabbitMqTopology.RouteOf<VacancyMatched>().Queue));
    }

    [Fact]
    public async Task Reading_goes_on_after_a_restart_of_the_server()
    {
        await _consumer.StartAsync(Ct);
        await PublishAsync(1);
        await UntilAsync(() => _handler.Seen.Count == 1);

        await rabbit.ControlAsync("stop_app");
        await rabbit.ControlAsync("start_app");
        await PublishAsync(2);

        await UntilAsync(() => _handler.Seen.Contains(2));
    }

    /// <summary>Otherwise the service would look healthy and handle fewer and fewer messages.</summary>
    [Fact]
    public async Task Reading_starts_again_when_a_worker_breaks()
    {
        _handler.OnMessage = (_, attempt, _) => attempt == 1 ? throw new InvalidOperationException("Once") : Task.CompletedTask;
        // An error outside the handler, so nothing catches it before the worker ends.
        _logger.OnEntry = text =>
        {
            if (text.StartsWith("Handling", StringComparison.Ordinal))
            {
                throw new IOException("The disk is full.");
            }
        };
        await PublishAsync(1);

        await _consumer.StartAsync(Ct);

        await UntilAsync(() => _handler.Seen.Count == 2);
        await UntilAsync(async () => await CountAsync(Route.Queue) == 0);
    }

    [Fact]
    public async Task Reading_goes_on_after_the_queue_was_deleted()
    {
        await _consumer.StartAsync(Ct);
        await PublishAsync(1);
        await UntilAsync(() => _handler.Seen.Count == 1);

        await using (var channel = await _connection.OpenChannelAsync(null, Ct))
        {
            await channel.QueueDeleteAsync(Route.Queue, cancellationToken: Ct);
        }

        await PublishAsync(2);
        await UntilAsync(() => _handler.Seen.Contains(2));
    }

    /// <summary>A person is needed only after the last attempt, so only that one is an error.</summary>
    private static void AssertFailuresAreLogged(IEnumerable<(LogLevel Level, string Text)> entries)
    {
        var failures = entries.Where(e => e.Level >= LogLevel.Warning).ToArray();

        Assert.Equal(RabbitMqTopology.MaxAttempts, failures.Length);
        Assert.All(failures[..^1], (entry, index) =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Contains($"attempt {index + 1} of {RabbitMqTopology.MaxAttempts}", entry.Text);
        });
        Assert.Equal(LogLevel.Error, failures[^1].Level);
        Assert.Contains(Route.DeadLetterQueue, failures[^1].Text);
    }

    private Task PublishAsync(params long[] ids) =>
        new RabbitMqPublisher(_connection, Options.Create(rabbit.Settings))
            .PublishAsync(ids.Select(id => new VacancyCollected(id)).ToArray(), Ct);

    /// <summary>Messages that wait in the queue, without those a consumer is working on.</summary>
    private async Task<uint> CountAsync(string queue)
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.MessageCountAsync(queue, Ct);
    }

    private static Task UntilAsync(Func<bool> condition) => UntilAsync(() => Task.FromResult(condition()));

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(Patience);
        while (!await condition())
        {
            await Task.Delay(50, timeout.Token);
        }
    }

    /// <summary>Sends when the stop has already begun and the channel of the reader is being closed.</summary>
    private sealed class SendingHandler(IMessagePublisher publisher, TaskCompletionSource started) : IMessageHandler<VacancyCollected>
    {
        public async Task HandleAsync(VacancyCollected message, CancellationToken ct)
        {
            started.TrySetResult();
            await Task.Delay(TimeSpan.FromMilliseconds(500), CancellationToken.None);
            await publisher.PublishAsync([new VacancyMatched(1, message.VacancyId)], CancellationToken.None);
        }
    }

    private sealed class RecordingHandler : IMessageHandler<VacancyCollected>
    {
        public ConcurrentQueue<long> Seen { get; } = new();

        /// <summary>Gets the id of the vacancy and the number of the attempt, starting from 1.</summary>
        public Func<long, int, CancellationToken, Task> OnMessage { get; set; } = (_, _, _) => Task.CompletedTask;

        public Task HandleAsync(VacancyCollected message, CancellationToken ct)
        {
            Seen.Enqueue(message.VacancyId);
            return OnMessage(message.VacancyId, Seen.Count(id => id == message.VacancyId), ct);
        }
    }
}
