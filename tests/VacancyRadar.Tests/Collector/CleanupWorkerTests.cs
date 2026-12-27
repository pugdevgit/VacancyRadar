using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Collector;

public sealed class CleanupWorkerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Never = TimeSpan.FromHours(1);
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(20);

    private readonly FakeCleaner _cleaner = new();
    private readonly RecordingLogger<CleanupWorker> _logger = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Old_vacancies_are_deleted_at_startup_and_then_regularly()
    {
        using var worker = await StartAsync(interval: Soon, retryDelay: Never);

        await Eventually.UntilAsync(() => Task.FromResult(_cleaner.Limits.Count >= 3));
        await worker.StopAsync(Ct);

        Assert.All(_cleaner.Limits, limit => Assert.Equal(new DateTimeOffset(2025, 12, 27, 10, 0, 0, TimeSpan.Zero), limit));
        Assert.Equal(TaskStatus.RanToCompletion, worker.ExecuteTask!.Status);
    }

    [Fact]
    public async Task Failure_is_logged_and_followed_by_the_next_attempt()
    {
        _cleaner.FailFirst = true;
        using var worker = await StartAsync(interval: Never, retryDelay: Soon);

        await Eventually.UntilAsync(() => Task.FromResult(_logger.Entries.Count >= 2));
        await worker.StopAsync(Ct);

        Assert.Equal(2, _cleaner.Limits.Count);
        Assert.Equal([LogLevel.Error, LogLevel.Information], _logger.Entries.Select(e => e.Level));
    }

    [Fact]
    public async Task Nothing_is_deleted_when_the_cleanup_is_off()
    {
        using var worker = await StartAsync(interval: Soon, retryDelay: Soon, keepDays: 0);

        // The loop ends by itself, without a stop.
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Empty(_cleaner.Limits);
    }

    private async Task<CleanupWorker> StartAsync(TimeSpan interval, TimeSpan retryDelay, int keepDays = 365)
    {
        var services = new ServiceCollection().AddSingleton<IVacancyCleaner>(_cleaner).BuildServiceProvider();
        var worker = new CleanupWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new CollectorOptions { KeepVacanciesDays = keepDays }),
            new FixedClock(Now),
            _logger)
        {
            Interval = interval,
            RetryDelay = retryDelay,
        };
        await worker.StartAsync(Ct);
        return worker;
    }

    private sealed class FakeCleaner : IVacancyCleaner
    {
        public ConcurrentQueue<DateTimeOffset> Limits { get; } = new();

        public bool FailFirst { get; set; }

        public Task<int> DeleteOldAsync(DateTimeOffset publishedBefore, CancellationToken ct)
        {
            Limits.Enqueue(publishedBefore);
            return FailFirst && Limits.Count == 1
                ? Task.FromException<int>(new TimeoutException("The database is down."))
                : Task.FromResult(0);
        }
    }
}
