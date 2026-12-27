using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Collector;

public class VacancyCollectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeOutbox _outbox = new();
    private readonly CollectorOptions _options = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task New_vacancies_from_all_sources_are_saved()
    {
        var repository = new FakeRepository();
        var collector = Create(repository, new FakeSource("a", Vacancy("a", "1"), Vacancy("a", "2")), new FakeSource("b", Vacancy("b", "1")));

        var summary = await collector.RunAsync(Ct);

        Assert.Equal(new CollectionSummary(Fetched: 3, Inserted: 3, FailedSources: 0), summary);
        Assert.Equal(["a:1", "a:2", "b:1"], repository.Stored);
    }

    [Fact]
    public async Task Already_stored_vacancies_are_not_counted_as_new()
    {
        var repository = new FakeRepository();
        var collector = Create(repository, new FakeSource("a", Vacancy("a", "1"), Vacancy("a", "2")));

        await collector.RunAsync(Ct);
        var second = await collector.RunAsync(Ct);

        Assert.Equal(new CollectionSummary(Fetched: 2, Inserted: 0, FailedSources: 0), second);
        Assert.Equal(2, repository.Stored.Count);
    }

    [Fact]
    public async Task Failing_source_does_not_stop_the_others()
    {
        var repository = new FakeRepository();
        var collector = Create(
            repository,
            new FakeSource("broken", new HttpRequestException("503")),
            new FakeSource("b", Vacancy("b", "1")));

        var summary = await collector.RunAsync(Ct);

        Assert.Equal(new CollectionSummary(Fetched: 1, Inserted: 1, FailedSources: 1), summary);
        Assert.Equal(["b:1"], repository.Stored);
    }

    [Fact]
    public async Task Failing_storage_is_counted_per_source()
    {
        var repository = new FakeRepository { Failure = new InvalidOperationException("database is down") };
        var collector = Create(repository, new FakeSource("a", Vacancy("a", "1")), new FakeSource("b", Vacancy("b", "1")));

        var summary = await collector.RunAsync(Ct);

        Assert.Equal(new CollectionSummary(Fetched: 0, Inserted: 0, FailedSources: 2), summary);
    }

    /// <summary>Otherwise a vacancy that the cleanup has deleted would come back while the site still shows it.</summary>
    [Theory]
    [InlineData(365, new[] { "a:new", "a:exact" })]
    [InlineData(0, new[] { "a:new", "a:exact", "a:old" })] // the cleanup is off
    public async Task Vacancies_too_old_to_keep_are_not_saved(int keepDays, string[] expected)
    {
        _options.KeepVacanciesDays = keepDays;
        var repository = new FakeRepository();
        var source = new FakeSource(
            "a",
            Vacancy("a", "new"),
            Vacancy("a", "exact") with { PublishedAt = Now.AddDays(-365) },
            Vacancy("a", "old") with { PublishedAt = Now.AddDays(-365).AddSeconds(-1) });

        var summary = await Create(repository, source).RunAsync(Ct);

        Assert.Equal(expected, repository.Stored);
        Assert.Equal(new CollectionSummary(Fetched: 3, Inserted: expected.Length, FailedSources: 0), summary);
    }

    /// <summary>After, because the messages are saved with the vacancies of each source.</summary>
    [Fact]
    public async Task Messages_are_sent_once_after_all_sources()
    {
        var repository = new FakeRepository();
        _outbox.OnSend = () => Assert.Equal(["a:1", "b:1"], repository.Stored);

        await Create(repository, new FakeSource("a", Vacancy("a", "1")), new FakeSource("b", Vacancy("b", "1"))).RunAsync(Ct);

        Assert.Equal([typeof(VacancyCollected)], _outbox.SentTypes);
    }

    /// <summary>The messages are safe in the outbox, so the run itself is a success.</summary>
    [Fact]
    public async Task Run_succeeds_when_messages_cannot_be_sent()
    {
        _outbox.OnSend = () => throw new TimeoutException("RabbitMQ is down.");

        var summary = await Create(new FakeRepository(), new FakeSource("a", Vacancy("a", "1"))).RunAsync(Ct);

        Assert.Equal(new CollectionSummary(Fetched: 1, Inserted: 1, FailedSources: 0), summary);
    }

    [Fact]
    public async Task Cancellation_stops_the_run_instead_of_being_logged_as_a_failure()
    {
        using var cts = new CancellationTokenSource();
        var collector = Create(new FakeRepository(), new FakeSource("a", onFetch: cts.Cancel), new FakeSource("b", Vacancy("b", "1")));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => collector.RunAsync(cts.Token));
    }

    private VacancyCollector Create(FakeRepository repository, params IVacancySource[] sources) =>
        new(sources, repository, _outbox, Options.Create(_options), new FixedClock(Now), NullLogger<VacancyCollector>.Instance);

    private static Vacancy Vacancy(string source, string externalId) => new(
        source, externalId, new Uri($"https://example.test/{source}/{externalId}"), "Title",
        null, null, null, "Text", Now);

    private sealed class FakeOutbox : IOutbox
    {
        public List<Type> SentTypes { get; } = [];

        public Action? OnSend { get; set; }

        public Task<int> SendAsync<T>(CancellationToken ct) where T : notnull
        {
            SentTypes.Add(typeof(T));
            OnSend?.Invoke();
            return Task.FromResult(0);
        }
    }

    private sealed class FakeSource : IVacancySource
    {
        private readonly Vacancy[] _vacancies = [];
        private readonly Exception? _failure;
        private readonly Action? _onFetch;

        public FakeSource(string name, params Vacancy[] vacancies) => (Name, _vacancies) = (name, vacancies);

        public FakeSource(string name, Exception failure) => (Name, _failure) = (name, failure);

        public FakeSource(string name, Action onFetch) => (Name, _onFetch) = (name, onFetch);

        public string Name { get; }

        public Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct)
        {
            _onFetch?.Invoke();
            ct.ThrowIfCancellationRequested();
            return _failure is null
                ? Task.FromResult<IReadOnlyList<Vacancy>>(_vacancies)
                : Task.FromException<IReadOnlyList<Vacancy>>(_failure);
        }
    }

    /// <summary>Behaves like the unique key in the database: a known (source, external id) is skipped. Ids are 1, 2, 3.</summary>
    private sealed class FakeRepository : IVacancyRepository
    {
        public List<string> Stored { get; } = [];

        public Exception? Failure { get; init; }

        public Task<IReadOnlyList<long>> AddNewAsync(IReadOnlyList<Vacancy> vacancies, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (Failure is not null)
            {
                return Task.FromException<IReadOnlyList<long>>(Failure);
            }

            var added = new List<long>();
            foreach (var key in vacancies.Select(v => $"{v.Source}:{v.ExternalId}"))
            {
                if (!Stored.Contains(key))
                {
                    Stored.Add(key);
                    added.Add(Stored.Count);
                }
            }

            return Task.FromResult<IReadOnlyList<long>>(added);
        }
    }
}
