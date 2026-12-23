using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Tests.Collector;

public sealed class OutboxWorkerTests
{
    private readonly FakeOutbox _outbox = new();
    private readonly RecordingLogger _logger = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Outbox_is_checked_at_startup_and_then_regularly()
    {
        using var worker = await StartAsync();

        await _outbox.UntilCallsAsync(3);
        await worker.StopAsync(Ct);

        Assert.Equal(TaskStatus.RanToCompletion, worker.ExecuteTask!.Status);
        Assert.Empty(_logger.Levels);
    }

    [Fact]
    public async Task Failures_do_not_stop_the_checks_and_are_logged_once()
    {
        _outbox.FailUntilCall = 4;
        using var worker = await StartAsync();

        await _outbox.UntilCallsAsync(6);
        await worker.StopAsync(Ct);

        // One warning for three failures, then one line that it works again.
        Assert.Equal([LogLevel.Warning, LogLevel.Information], _logger.Levels);
    }

    private async Task<OutboxWorker> StartAsync()
    {
        var services = new ServiceCollection().AddSingleton<IOutbox>(_outbox).BuildServiceProvider();
        var worker = new OutboxWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new CollectorOptions { OutboxInterval = TimeSpan.FromMilliseconds(20) }),
            _logger);
        await worker.StartAsync(Ct);
        return worker;
    }

    private sealed class FakeOutbox : IOutbox
    {
        private int _calls;

        /// <summary>The first call that works, from 1.</summary>
        public int FailUntilCall { get; set; }

        public Task<int> SendAsync<T>(CancellationToken ct) where T : notnull =>
            Interlocked.Increment(ref _calls) < FailUntilCall
                ? Task.FromException<int>(new TimeoutException("RabbitMQ is down."))
                : Task.FromResult(0);

        public async Task UntilCallsAsync(int count)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (Volatile.Read(ref _calls) < count)
            {
                await Task.Delay(10, timeout.Token);
            }
        }
    }

    private sealed class RecordingLogger : ILogger<OutboxWorker>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }
}
