using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Matcher;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Matcher;

/// <summary>
/// Which vacancies are scored and when is decided by SQL, so these tests use a real PostgreSQL.
/// The points themselves are covered by the scoring tests.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class VacancyMatcherTests(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = TestVacancies.BaseTime;

    private static readonly VacancyFilter DotNet = new(
        new Dictionary<string, int> { [".NET"] = 10 }, new Dictionary<string, int>(), Threshold: 10);

    private static readonly VacancyFilter Go = new(
        new Dictionary<string, int> { ["Go"] = 5 }, new Dictionary<string, int>(), Threshold: 5);

    private readonly RecordingPublisher _publisher = new();

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    [Fact]
    public async Task Full_score_is_stored()
    {
        await SaveFilterAsync(DotNet with
        {
            StopWords = new Dictionary<string, int> { ["Fictional"] = 3 },
            Threshold = 7,
            WorkFormat = WorkFormat.Remote,
            EnglishLevel = EnglishLevel.B1,
        });
        await AddVacanciesAsync(TestVacancies.Create("1") with { Description = "Remote. English: B2." });

        var summary = await RunAsync();

        Assert.Equal(new MatchingSummary(Scored: 1, Passed: 1), summary);
        var row = Assert.Single(await ReadMatchesAsync());
        Assert.Equal(7, row.Score);
        Assert.True(row.Passed);
        AssertJson("""[{ "word": ".NET", "points": 10 }, { "word": "Fictional", "points": -3 }]""", row.Reasons);
        AssertJson(
            """
            [
              { "requirement": "workFormat", "result": "met", "found": "Remote" },
              { "requirement": "english", "result": "asksForMore", "found": "B2" }
            ]
            """,
            row.Requirements);
    }

    [Fact]
    public async Task Rejected_vacancy_is_stored_as_not_passed_whatever_its_points()
    {
        await SaveFilterAsync(DotNet with { WorkFormat = WorkFormat.Remote });
        await AddVacanciesAsync(TestVacancies.Create("1") with { Location = null, Description = "Work in the office." });

        var summary = await RunAsync();

        Assert.Equal(new MatchingSummary(Scored: 1, Passed: 0), summary);
        var row = Assert.Single(await ReadMatchesAsync());
        Assert.Equal(10, row.Score);
        Assert.False(row.Passed);
    }

    [Fact]
    public async Task Without_a_filter_nothing_is_scored()
    {
        await AddVacanciesAsync(TestVacancies.Create("1"));

        Assert.Equal(new MatchingSummary(0, 0), await RunAsync());
    }

    [Fact]
    public async Task Next_run_scores_only_new_vacancies()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"), TestVacancies.Create("2"));

        Assert.Equal(2, (await RunAsync()).Scored);
        Assert.Equal(0, (await RunAsync()).Scored);

        await AddVacanciesAsync(TestVacancies.Create("3"));
        Assert.Equal(1, (await RunAsync()).Scored);
    }

    [Fact]
    public async Task Changed_filter_replaces_the_scores_once()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"));
        await RunAsync();
        var before = Assert.Single(await ReadMatchesAsync());

        await SaveFilterAsync(Go);

        Assert.Equal(new MatchingSummary(Scored: 1, Passed: 0), await RunAsync());
        Assert.Equal(0, (await RunAsync()).Scored);
        var after = Assert.Single(await ReadMatchesAsync());
        Assert.Equal(0, after.Score);
        Assert.False(after.Passed);
        Assert.Equal("[]", after.Reasons);
        Assert.True(after.ScoredAt > before.ScoredAt);
    }

    [Fact]
    public async Task Vacancy_that_was_sent_is_not_scored_again()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"), TestVacancies.Create("2"));
        await RunAsync();
        await ExecuteAsync("UPDATE matches SET notified_at = now(), telegram_notified_at = now() WHERE vacancy_id = 1");
        await SaveFilterAsync(Go);

        Assert.Equal(1, (await RunAsync()).Scored);

        Assert.Equal([10, 0], (await ReadMatchesAsync()).Select(m => m.Score));
    }

    [Fact]
    public async Task Vacancy_sent_to_one_user_is_still_scored_for_another()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"));
        await RunAsync();
        await ExecuteAsync("UPDATE matches SET notified_at = now(), telegram_notified_at = now()");

        await SaveFilterAsync(DotNet, "other@example.com");

        Assert.Equal(new MatchingSummary(Scored: 1, Passed: 1), await RunAsync());
    }

    /// <summary>The email may be sent between reading a vacancy and saving its new score.</summary>
    [Fact]
    public async Task Vacancy_sent_while_scoring_keeps_its_score()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"));
        await RunAsync();
        await ExecuteAsync("UPDATE matches SET notified_at = now(), telegram_notified_at = now()");

        await new MatchRepository(_db).SaveAsync(
            await ReadFilterAsync(), [new VacancyMatch(1, new VacancyScore(99, true, [], []))], Ct);

        Assert.Equal(10, Assert.Single(await ReadMatchesAsync()).Score);
    }

    /// <summary>Comparing the time of scoring with the time of the filter would take such a score for a fresh one.</summary>
    [Fact]
    public async Task Filter_saved_while_scoring_makes_the_result_out_of_date()
    {
        await AddVacanciesAsync(TestVacancies.Create("1"));
        await SaveFilterAsync(DotNet);
        var old = await ReadFilterAsync();
        var vacancy = Assert.Single(await new MatchRepository(_db).GetVacanciesToScoreAsync(old, Now.AddDays(-7), 10, Ct));

        await SaveFilterAsync(Go);
        await new MatchRepository(_db).SaveAsync(
            old, [new VacancyMatch(vacancy.Id, VacancyScorer.Score(vacancy.Vacancy, old.Filter))], Ct);

        Assert.Equal(new MatchingSummary(Scored: 1, Passed: 0), await RunAsync());
        Assert.Equal(0, Assert.Single(await ReadMatchesAsync()).Score);
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(8, 3)]
    public async Task Vacancies_older_than_the_setting_are_not_scored(int maxAgeDays, int expected)
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(
            TestVacancies.Create("today", Now),
            TestVacancies.Create("a week ago", Now.AddDays(-7)),
            TestVacancies.Create("a little earlier", Now.AddDays(-7).AddSeconds(-1)));

        Assert.Equal(expected, (await RunAsync(maxAgeDays)).Scored);
    }

    [Fact]
    public async Task Vacancies_that_do_not_fit_one_batch_are_all_scored()
    {
        await SaveFilterAsync(DotNet);
        const int count = VacancyMatcher.BatchSize + 1;
        await AddVacanciesAsync(Enumerable.Range(1, count).Select(i => TestVacancies.Create(i.ToString())).ToArray());

        Assert.Equal(new MatchingSummary(count, count), await RunAsync());
    }

    [Fact]
    public async Task Every_user_gets_scores_from_their_own_filter()
    {
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(Go, "other@example.com");
        await AddVacanciesAsync(TestVacancies.Create("1"));

        Assert.Equal(new MatchingSummary(Scored: 2, Passed: 1), await RunAsync());

        Assert.Equal([(1, 10), (2, 0)], (await ReadMatchesAsync()).Select(m => (m.TenantId, m.Score)));
    }

    [Fact]
    public async Task Notifier_is_told_about_suitable_vacancies_of_every_user()
    {
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(Go, "other@example.com");
        await AddVacanciesAsync(
            TestVacancies.Create("1"),
            TestVacancies.Create("2") with { Title = "Go Developer" },
            TestVacancies.Create("3") with { Title = "Go and .NET Developer" });

        await RunAsync();

        Assert.Equal<object>(
            [
                new VacancyMatched(TenantId: 1, VacancyId: 1), new VacancyMatched(1, 3),
                new VacancyMatched(2, 2), new VacancyMatched(2, 3),
            ],
            _publisher.Sent);

        // Nothing new, nothing to tell.
        await RunAsync();
        Assert.Equal(4, _publisher.Sent.Count);
    }

    /// <summary>The notifier also looks into the database, so without RabbitMQ emails come later, but they come.</summary>
    [Fact]
    public async Task Scores_are_saved_even_when_messages_cannot_be_sent()
    {
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(Go, "other@example.com");
        await AddVacanciesAsync(TestVacancies.Create("1"));
        _publisher.IsDown = true;

        await Assert.ThrowsAsync<TimeoutException>(() => RunAsync());

        Assert.Equal(2, (await ReadMatchesAsync()).Count);
    }

    [Fact]
    public async Task Message_scores_only_its_vacancy_for_every_user()
    {
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(Go, "other@example.com");
        await AddVacanciesAsync(TestVacancies.Create("1"), TestVacancies.Create("2"));

        Assert.Equal(new MatchingSummary(Scored: 2, Passed: 1), await ScoreAsync(2));

        Assert.Equal([(1, 10), (2, 0)], (await ReadMatchesAsync()).Select(m => (m.TenantId, m.Score)));
        Assert.Equal<object>([new VacancyMatched(TenantId: 1, VacancyId: 2)], _publisher.Sent);
    }

    /// <summary>The score is saved by the first attempt, so without scoring again the notifier would never be told.</summary>
    [Fact]
    public async Task Message_that_comes_again_after_an_error_tells_the_notifier()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"));
        _publisher.IsDown = true;
        await Assert.ThrowsAsync<TimeoutException>(() => ScoreAsync(1));

        _publisher.IsDown = false;
        await ScoreAsync(1);

        Assert.Equal<object>([new VacancyMatched(1, 1)], _publisher.Sent);
        Assert.Single(await ReadMatchesAsync());
    }

    [Fact]
    public async Task Message_about_a_vacancy_that_was_sent_changes_nothing()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1"));
        await RunAsync();
        await ExecuteAsync("UPDATE matches SET notified_at = now(), telegram_notified_at = now()");
        _publisher.Sent.Clear();
        await SaveFilterAsync(Go);

        Assert.Equal(new MatchingSummary(0, 0), await ScoreAsync(1));

        Assert.Empty(_publisher.Sent);
        Assert.Equal(10, Assert.Single(await ReadMatchesAsync()).Score);
    }

    [Fact]
    public async Task Message_about_an_old_or_unknown_vacancy_is_skipped()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(TestVacancies.Create("1", Now.AddDays(-7).AddSeconds(-1)));

        Assert.Equal(new MatchingSummary(0, 0), await ScoreAsync(1));
        Assert.Equal(new MatchingSummary(0, 0), await ScoreAsync(999));
        Assert.Empty(_publisher.Sent);
    }

    [Fact]
    public async Task Filter_is_read_back_with_all_fields()
    {
        var filter = new VacancyFilter(
            new Dictionary<string, int> { ["C#"] = 10 }, new Dictionary<string, int> { ["PHP"] = 20 },
            5, WorkFormat.Hybrid, "Lviv", EnglishLevel.B2, 3);
        await SaveFilterAsync(filter);

        var stored = (await ReadFilterAsync()).Filter;

        Assert.Equal(filter.Keywords, stored.Keywords);
        Assert.Equal(filter.StopWords, stored.StopWords);
        Assert.Equal(
            filter with { Keywords = stored.Keywords, StopWords = stored.StopWords }, stored);
    }

    private Task<MatchingSummary> RunAsync(int maxAgeDays = 7) => CreateMatcher(maxAgeDays).ScoreOutdatedAsync(Ct);

    /// <summary>What happens when the message about a new vacancy comes.</summary>
    private Task<MatchingSummary> ScoreAsync(long vacancyId) => CreateMatcher().ScoreVacancyAsync(vacancyId, Ct);

    private VacancyMatcher CreateMatcher(int maxAgeDays = 7) =>
        new(
            new FilterRepository(_db), new MatchRepository(_db), _publisher, new FixedMatchingOptions(maxAgeDays),
            new FixedClock(), NullLogger<VacancyMatcher>.Instance);

    private Task AddVacanciesAsync(params Vacancy[] vacancies) => new VacancyRepository(_db).AddNewAsync(vacancies, Ct);

    private async Task SaveFilterAsync(VacancyFilter filter, string email = "user@example.com")
    {
        var tenantId = await new TenantRepository(_db).GetOrAddAsync(email, Ct);
        await new FilterRepository(_db).SaveAsync(tenantId, filter, Ct);
    }

    private async Task<StoredFilter> ReadFilterAsync() => Assert.Single(await new FilterRepository(_db).GetAllAsync(Ct));

    private async Task ExecuteAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<List<MatchRow>> ReadMatchesAsync()
    {
        await using var source = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = source.CreateCommand(
            """
            SELECT tenant_id, score, passed, reasons::text, requirements::text, scored_at
            FROM matches ORDER BY tenant_id, vacancy_id
            """);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var rows = new List<MatchRow>();
        while (await reader.ReadAsync(Ct))
        {
            rows.Add(new MatchRow(
                reader.GetInt64(0), reader.GetInt32(1), reader.GetBoolean(2), reader.GetString(3), reader.GetString(4),
                reader.GetFieldValue<DateTimeOffset>(5)));
        }

        return rows;
    }

    private static void AssertJson(string expected, string actual)
    {
        using var expectedJson = JsonDocument.Parse(expected);
        using var actualJson = JsonDocument.Parse(actual);
        Assert.True(JsonElement.DeepEquals(expectedJson.RootElement, actualJson.RootElement), actual);
    }

    private sealed record MatchRow(
        long TenantId, int Score, bool Passed, string Reasons, string Requirements, DateTimeOffset ScoredAt);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
