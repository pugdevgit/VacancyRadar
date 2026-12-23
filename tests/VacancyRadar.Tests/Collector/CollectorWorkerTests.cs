using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Collector;

/// <summary>
/// Starts the real worker with fake sources. The interval is 30 minutes, so only the startup run can happen
/// during a test; ticks of the timer are not tested.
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

    [Fact]
    public async Task Failed_run_does_not_stop_the_worker()
    {
        var source = new CountingSource();
        using var provider = BuildProvider(source, new RecordingPublisher { IsDown = true });
        using var worker = CreateWorker(provider, runOnStartup: true);

        await worker.StartAsync(Ct);
        await source.FirstFetch.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);

        Assert.False(worker.ExecuteTask!.IsCompleted);
        await worker.StopAsync(Ct);
    }

    private static ServiceProvider BuildProvider(CountingSource source, RecordingPublisher? publisher = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IVacancySource>(source);
        services.AddSingleton<IVacancyRepository, NoOpRepository>();
        services.AddScoped<VacancyCollector>();
        services.AddSingleton<IMessagePublisher>(publisher ?? new RecordingPublisher());
        return services.BuildServiceProvider();
    }

    private static CollectorWorker CreateWorker(ServiceProvider provider, bool runOnStartup) => new(
        provider.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new CollectorOptions { RunOnStartup = runOnStartup }),
        NullLogger<CollectorWorker>.Instance);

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

    private sealed class NoOpRepository : IVacancyRepository
    {
        public Task<IReadOnlyList<long>> AddNewAsync(IReadOnlyList<Vacancy> vacancies, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<long>>([]);
    }
}
