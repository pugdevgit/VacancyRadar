using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Matcher;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Matcher;

/// <summary>When the worker runs. Every run starts with reading the filters, so the fake repository counts them.</summary>
public sealed class MatcherWorkerTests : IDisposable
{
    private static readonly TimeSpan Never = TimeSpan.FromHours(1);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly CountingFilters _filters = new();
    private readonly ServiceProvider _services;

    public MatcherWorkerTests() => _services = new ServiceCollection()
        .AddLogging()
        .AddSingleton<IFilterRepository>(_filters)
        .AddSingleton<IMatchRepository, NoMatches>()
        .AddSingleton<IMessagePublisher, RecordingPublisher>()
        .AddSingleton(TimeProvider.System)
        .AddScoped<VacancyMatcher>()
        .AddOptions()
        .BuildServiceProvider(validateScopes: true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task First_run_starts_at_once_and_stop_ends_the_wait_without_an_error()
    {
        using var worker = await StartAsync(Never);
        await _filters.UntilRunsAsync(1);

        await worker.StopAsync(Ct).WaitAsync(Patience, Ct);

        Assert.Equal(TaskStatus.RanToCompletion, worker.ExecuteTask!.Status);
        Assert.Equal(1, _filters.Runs);
    }

    [Fact]
    public async Task Failed_run_is_followed_by_the_next_one()
    {
        _filters.FailFirstRun = true;
        using var worker = await StartAsync(TimeSpan.FromMilliseconds(100));

        await _filters.UntilRunsAsync(3);
        await worker.StopAsync(Ct);
    }

    private async Task<MatcherWorker> StartAsync(TimeSpan checkInterval)
    {
        var worker = new MatcherWorker(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new MatchingOptions { CheckInterval = checkInterval }),
            NullLogger<MatcherWorker>.Instance);
        await worker.StartAsync(Ct);
        return worker;
    }

    private sealed class CountingFilters : IFilterRepository
    {
        private int _runs;

        public bool FailFirstRun { get; set; }

        public int Runs => Volatile.Read(ref _runs);

        public async Task UntilRunsAsync(int count)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(Patience);
            while (Runs < count)
            {
                await Task.Delay(10, timeout.Token);
            }
        }

        public Task<IReadOnlyList<StoredFilter>> GetAllAsync(CancellationToken ct) =>
            Interlocked.Increment(ref _runs) == 1 && FailFirstRun
                ? throw new InvalidOperationException("Database is down")
                : Task.FromResult<IReadOnlyList<StoredFilter>>([]);

        public Task SaveAsync(long tenantId, VacancyFilter filter, CancellationToken ct) => Task.CompletedTask;
    }

    /// <summary>Never called, because there are no filters.</summary>
    private sealed class NoMatches : IMatchRepository
    {
        public Task<IReadOnlyList<StoredVacancy>> GetVacanciesToScoreAsync(
            StoredFilter filter, DateTimeOffset publishedSince, int limit, CancellationToken ct) => throw new NotSupportedException();

        public Task<StoredVacancy?> GetVacancyToScoreAsync(
            StoredFilter filter, long vacancyId, DateTimeOffset publishedSince, CancellationToken ct) => throw new NotSupportedException();

        public Task SaveAsync(StoredFilter filter, IReadOnlyList<VacancyMatch> matches, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
