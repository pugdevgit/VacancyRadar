using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Notifier;

namespace VacancyRadar.Tests.Notifier;

/// <summary>When the worker runs. Every run starts with a query for unsent vacancies, so the fake repository counts them.</summary>
public sealed class NotifierWorkerTests : IDisposable
{
    private static readonly TimeSpan Never = TimeSpan.FromHours(1);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly NotificationSignal _signal = new();
    private readonly FakeRepository _repository = new();
    private readonly ServiceProvider _services;

    public NotifierWorkerTests() => _services = new ServiceCollection()
        .AddLogging()
        .AddSingleton<INotificationRepository>(_repository)
        .AddSingleton<INotificationSender, NoSender>()
        .AddScoped<VacancyNotifier>()
        .BuildServiceProvider(validateScopes: true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _services.Dispose();
        _signal.Dispose();
    }

    [Fact]
    public async Task First_run_needs_no_message_and_the_next_one_waits_for_it()
    {
        using var worker = await StartAsync(batchDelay: TimeSpan.Zero, checkInterval: Never);

        await _repository.UntilRunsAsync(1);
        await Task.Delay(300, Ct);
        Assert.Equal(1, _repository.Runs);

        await SendMessageAsync();
        await _repository.UntilRunsAsync(2);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task Messages_that_come_close_together_cause_one_run()
    {
        var batchDelay = TimeSpan.FromSeconds(1);
        using var worker = await StartAsync(batchDelay, checkInterval: Never);
        await _repository.UntilRunsAsync(1);

        var stopwatch = Stopwatch.StartNew();
        await SendMessageAsync();
        await SendMessageAsync();
        await Task.Delay(300, Ct);
        await SendMessageAsync();
        await _repository.UntilRunsAsync(2);

        // A little less than the delay, because the timer and the stopwatch are different clocks.
        Assert.True(stopwatch.Elapsed > batchDelay * 0.9, $"Ran after {stopwatch.Elapsed}");
        await Task.Delay(batchDelay * 1.5, Ct);
        Assert.Equal(2, _repository.Runs);
        await worker.StopAsync(Ct);
    }

    /// <summary>The run may have read the database before the vacancy was there.</summary>
    [Fact]
    public async Task Message_that_comes_during_a_run_causes_another_one()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.OnRun = run => run == 1 ? release.Task : Task.CompletedTask;
        using var worker = await StartAsync(batchDelay: TimeSpan.Zero, checkInterval: Never);
        await _repository.UntilRunsAsync(1);

        await SendMessageAsync();
        release.SetResult();

        await _repository.UntilRunsAsync(2);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task After_a_failed_run_the_database_is_checked_again_without_a_message()
    {
        _repository.OnRun = run => run == 1 ? throw new InvalidOperationException("Database is down") : Task.CompletedTask;
        using var worker = await StartAsync(batchDelay: Never, checkInterval: TimeSpan.FromMilliseconds(100));

        await _repository.UntilRunsAsync(3);
        await worker.StopAsync(Ct);
    }

    [Theory]
    [InlineData(false)] // waits for a message
    [InlineData(true)] // waits for more messages after the first one
    public async Task Stop_ends_the_loop_at_once_without_an_error(bool messageCame)
    {
        using var worker = await StartAsync(batchDelay: Never, checkInterval: Never);
        await _repository.UntilRunsAsync(1);
        if (messageCame)
        {
            await SendMessageAsync();
            await Task.Delay(100, Ct);
        }

        await worker.StopAsync(Ct).WaitAsync(Patience, Ct);

        Assert.Equal(TaskStatus.RanToCompletion, worker.ExecuteTask!.Status);
        Assert.Equal(1, _repository.Runs);
    }

    private Task SendMessageAsync() => new VacancyMatchedHandler(_signal).HandleAsync(new VacancyMatched(1, 1), Ct);

    private async Task<NotifierWorker> StartAsync(TimeSpan batchDelay, TimeSpan checkInterval)
    {
        var worker = new NotifierWorker(
            _signal, _services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new NotifierOptions { BatchDelay = batchDelay, CheckInterval = checkInterval }),
            NullLogger<NotifierWorker>.Instance);
        await worker.StartAsync(Ct);
        return worker;
    }

    private sealed class FakeRepository : INotificationRepository
    {
        private readonly ConcurrentDictionary<int, TaskCompletionSource> _waiting = new();
        private int _runs;

        public int Runs => Volatile.Read(ref _runs);

        public Func<int, Task> OnRun { get; set; } = _ => Task.CompletedTask;

        public Task UntilRunsAsync(int count) => Waiting(count).Task.WaitAsync(Patience, Ct);

        public async Task<IReadOnlyList<UnsentVacancies>> GetUnsentAsync(NotificationChannel channel, CancellationToken ct)
        {
            var run = Interlocked.Increment(ref _runs);
            Waiting(run).TrySetResult();
            await OnRun(run);
            return [];
        }

        public Task MarkAsSentAsync(
            NotificationChannel channel, long tenantId, IReadOnlyList<long> vacancyIds, CancellationToken ct) => Task.CompletedTask;

        public Task SkipTelegramForSentByEmailAsync(long tenantId, CancellationToken ct) => Task.CompletedTask;

        private TaskCompletionSource Waiting(int run) =>
            _waiting.GetOrAdd(run, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));
    }

    private sealed class NoSender : INotificationSender
    {
        public NotificationChannel Channel => NotificationChannel.Email;

        public bool CanReach(string email) => true;

        public IAsyncEnumerable<IReadOnlyList<long>> SendAsync(UnsentVacancies unsent, CancellationToken ct) =>
            AsyncEnumerable.Empty<IReadOnlyList<long>>();
    }
}
