using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Collector;

/// <summary>
/// Starts the real worker with a fake source and a fake limiter, which says when the source may be read.
/// </summary>
public class CollectorWorkerTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task First_run_starts_right_after_startup_when_enabled()
    {
        var source = new CountingSource();
        using var provider = BuildProvider(source);
        using var worker = CreateWorker(provider, runOnStartup: true);

        await worker.StartAsync(Ct);
        await source.FirstFetch.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await worker.StopAsync(Ct);

        Assert.Equal(1, source.Fetches);
    }

    [Fact]
    public async Task No_run_at_startup_when_disabled()
    {
        var source = new CountingSource();
        using var provider = BuildProvider(source);
        using var worker = CreateWorker(provider, runOnStartup: false);

        await worker.StartAsync(Ct);
        await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
        await worker.StopAsync(Ct);

        Assert.Equal(0, source.Fetches);
    }

    [Fact]
    public async Task Stop_while_waiting_for_the_timer_ends_the_loop_without_an_error()
    {
        var source = new CountingSource();
        using var provider = BuildProvider(source);
        using var worker = CreateWorker(provider, runOnStartup: true);

        // After the first run the loop is waiting for the next tick; that is where shutdown usually happens.
        await worker.StartAsync(Ct);
        await source.FirstFetch.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await worker.StopAsync(Ct);

        Assert.NotNull(worker.ExecuteTask);
        Assert.Equal(TaskStatus.RanToCompletion, worker.ExecuteTask.Status);
    }

    /// <summary>The program was restarted soon after a run.</summary>
    [Fact]
    public async Task Run_waits_for_the_rest_of_the_interval()
    {
        var source = new CountingSource();
        var limiter = new FakeLimiter(TimeSpan.FromMilliseconds(900), null);
        using var provider = BuildProvider(source, limiter: limiter);
        using var worker = CreateWorker(provider, runOnStartup: true);

        await worker.StartAsync(Ct);
        await limiter.UntilAskedAsync(1);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);
        Assert.Equal(0, source.Fetches);

        await source.FirstFetch.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await limiter.UntilAskedAsync(3);
        await worker.StopAsync(Ct);
        Assert.Equal(1, source.Fetches);
    }

    [Theory]
    [InlineData(true)] // the database is down, so the sites must not be read
    [InlineData(false)] // RabbitMQ is down
    public async Task Failed_run_is_followed_by_the_next_one(bool limiterFails)
    {
        var source = new CountingSource();
        var limiter = new FakeLimiter(null, null) { FailFirst = limiterFails };
        using var provider = BuildProvider(source, new RecordingPublisher { IsDown = !limiterFails }, limiter);
        using var worker = CreateWorker(provider, runOnStartup: true);

        await worker.StartAsync(Ct);
        await limiter.UntilAskedAsync(3);
        await worker.StopAsync(Ct);

        Assert.Equal(limiterFails ? 1 : 2, source.Fetches);
    }

    private static ServiceProvider BuildProvider(
        CountingSource source, RecordingPublisher? publisher = null, FakeLimiter? limiter = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IVacancySource>(source);
        services.AddSingleton<IVacancyRepository, NoOpRepository>();
        services.AddSingleton<ICollectionLimiter>(limiter ?? new FakeLimiter([null]));
        services.AddScoped<VacancyCollector>();
        services.AddSingleton<IMessagePublisher>(publisher ?? new RecordingPublisher());
        return services.BuildServiceProvider();
    }

    private static CollectorWorker CreateWorker(ServiceProvider provider, bool runOnStartup) => new(
        provider.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new CollectorOptions { RunOnStartup = runOnStartup }),
        NullLogger<CollectorWorker>.Instance)
    {
        RetryDelay = TimeSpan.FromMilliseconds(50),
    };

    private sealed class CountingSource : IVacancySource
    {
        private readonly TaskCompletionSource _firstFetch = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _fetches;

        public string Name => "counting";

        public int Fetches => Volatile.Read(ref _fetches);

        public Task FirstFetch => _firstFetch.Task;

        public Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct)
        {
            Interlocked.Increment(ref _fetches);
            _firstFetch.TrySetResult();
            return Task.FromResult<IReadOnlyList<Vacancy>>([]);
        }
    }

    /// <summary>Gives the answers one by one (null allows a run), then only tells to wait.</summary>
    private sealed class FakeLimiter(params TimeSpan?[] answers) : ICollectionLimiter
    {
        private int _asked;

        public bool FailFirst { get; init; }

        public Task<TimeSpan?> TryStartAsync(TimeSpan interval, CancellationToken ct)
        {
            var index = Interlocked.Increment(ref _asked) - 1;
            if (index == 0 && FailFirst)
            {
                throw new InvalidOperationException("Database is down");
            }

            return Task.FromResult(index < answers.Length ? answers[index] : interval);
        }

        public async Task UntilAskedAsync(int times)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (Volatile.Read(ref _asked) < times)
            {
                await Task.Delay(10, timeout.Token);
            }
        }
    }

    private sealed class NoOpRepository : IVacancyRepository
    {
        public Task<IReadOnlyList<long>> AddNewAsync(IReadOnlyList<Vacancy> vacancies, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<long>>([]);
    }
}
