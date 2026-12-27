using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Messaging;
using VacancyRadar.Tests.Services;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Support.Eventually;

namespace VacancyRadar.Tests.Matcher;

/// <summary>
/// The way from a collected vacancy to the message for the notifier: the real collector run with a made-up source
/// and the real matcher, with PostgreSQL and RabbitMQ.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class MatcherServiceTests(PostgresFixture database, RabbitMqFixture rabbit)
    : IClassFixture<RabbitMqFixture>, IAsyncLifetime
{
    private readonly RabbitMqConnection _connection = new(
        Options.Create(rabbit.Settings), new RabbitMqTopology(RabbitMqTopology.DefaultRetryDelay));

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await RabbitMqFixture.DeleteQueuesAsync(_connection);

        var tenantId = await new TenantRepository(_db).GetOrAddAsync("user@example.com", Ct);
        await new FilterRepository(_db).SaveAsync(
            tenantId,
            new VacancyFilter(new Dictionary<string, int> { [".NET"] = 10 }, new Dictionary<string, int>(), Threshold: 10),
            Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task New_vacancies_are_scored_as_soon_as_they_are_collected()
    {
        using var matcher = CreateMatcher();
        await matcher.StartAsync(Ct);
        // The run at startup finds nothing, and the next one is far away, so only the messages can cause the scores.
        await Task.Delay(TimeSpan.FromSeconds(1), Ct);

        await CollectAsync(TestVacancy("1"), TestVacancy("2"), TestVacancy("3") with { Title = "Go Developer" });

        await UntilAsync(async () => await _db.Matches.CountAsync(Ct) == 3);
        await UntilAsync(async () => await CountMessagesAsync<VacancyMatched>() == 2);
        await StopWhenAllAreConfirmedAsync(matcher);
    }

    [Fact]
    public async Task Vacancies_collected_while_the_matcher_was_off_are_scored_after_its_start()
    {
        await CollectAsync(TestVacancy("1"), TestVacancy("2"));
        Assert.Equal(2u, await CountMessagesAsync<VacancyCollected>());

        using var matcher = CreateMatcher();
        await matcher.StartAsync(Ct);

        await UntilAsync(async () => await _db.Matches.CountAsync(Ct) == 2);
        // Both the run at startup and the messages may tell the notifier about a vacancy; that does no harm.
        await UntilAsync(async () => await CountMessagesAsync<VacancyMatched>() >= 2);
        await UntilAsync(async () => await CountMessagesAsync<VacancyCollected>() == 0);
        await StopWhenAllAreConfirmedAsync(matcher);
    }

    /// <summary>For example during an update: the containers are replaced whatever they are doing.</summary>
    [Fact]
    public async Task Matcher_stopped_in_the_middle_of_the_work_goes_on_after_its_start()
    {
        const int count = 400;
        using (var matcher = CreateMatcher())
        {
            await matcher.StartAsync(Ct);
            await Task.Delay(TimeSpan.FromSeconds(1), Ct);
            var collecting = CollectAsync(Enumerable.Range(1, count).Select(i => TestVacancy($"{i}")).ToArray());
            await UntilAsync(async () => await CountScoresAsync() >= 20, pauseMs: 10);
            await matcher.StopAsync(Ct);
            await collecting;
        }

        // The check at the next start would hide a lost message, so the messages are counted before it.
        var scored = await CountScoresAsync();
        await UntilAsync(async () => scored + await CountMessagesAsync<VacancyCollected>() >= count);
        Assert.InRange(scored, 20, count - 1);

        using var restarted = CreateMatcher();
        await restarted.StartAsync(Ct);
        await UntilAsync(async () => await CountScoresAsync() == count && await CountMessagesAsync<VacancyCollected>() == 0);
        await StopWhenAllAreConfirmedAsync(restarted);
        Assert.Equal(count, await CountAnnouncedVacanciesAsync());
    }

    [Fact]
    public async Task Vacancy_whose_message_was_lost_is_scored_by_the_check_of_the_database()
    {
        await new VacancyRepository(_db).AddNewAsync([TestVacancy("1")], Ct);

        using var matcher = CreateMatcher();
        await matcher.StartAsync(Ct);

        await UntilAsync(async () => await CountMessagesAsync<VacancyMatched>() == 1);
        await matcher.StopAsync(Ct);
    }

    /// <summary>
    /// The count of messages leaves out those that are being handled. On a slow computer some are not finished after the pause;
    /// they return to the queue, and the next matcher goes on with them. If messages were never confirmed, this would not end.
    /// </summary>
    private async Task StopWhenAllAreConfirmedAsync(IHost matcher)
    {
        await PauseAndStopAsync(matcher);
        await UntilAsync(async () =>
        {
            if (await CountMessagesAsync<VacancyCollected>() == 0)
            {
                return true;
            }

            using var next = CreateMatcher();
            await next.StartAsync(Ct);
            await PauseAndStopAsync(next);
            return false;
        });
    }

    private static async Task PauseAndStopAsync(IHost matcher)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
        await matcher.StopAsync(Ct);
    }

    private IHost CreateMatcher() => TestServices.CreateMatcher(database, rabbit);

    private Task CollectAsync(params Vacancy[] vacancies) =>
        new VacancyCollector(
            [new FixedSource(vacancies)], new VacancyRepository(_db),
            new Outbox(_db, new RabbitMqPublisher(_connection, Options.Create(rabbit.Settings)), NullLogger<Outbox>.Instance),
            Options.Create(new CollectorOptions()), TimeProvider.System, NullLogger<VacancyCollector>.Instance).RunAsync(Ct);

    /// <summary>With a connection of its own, because the collector is using the other one.</summary>
    private async Task<int> CountScoresAsync()
    {
        await using var db = new VacancyRadarDbContext(
            new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);
        return await db.Matches.CountAsync(Ct);
    }

    /// <summary>Takes the messages for the notifier from the queue; some vacancies may have several.</summary>
    private async Task<int> CountAnnouncedVacanciesAsync()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        var ids = new HashSet<long>();
        while (await channel.BasicGetAsync(RabbitMqTopology.RouteOf<VacancyMatched>().Queue, autoAck: true, Ct) is { } message)
        {
            ids.Add(JsonSerializer.Deserialize<VacancyMatched>(message.Body.Span, JsonSerializerOptions.Web)!.VacancyId);
        }

        return ids.Count;
    }

    private static Vacancy TestVacancy(string id) => TestVacancies.Create(id, DateTimeOffset.UtcNow);

    private async Task<uint> CountMessagesAsync<T>()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.MessageCountAsync(RabbitMqTopology.RouteOf<T>().Queue, Ct);
    }

    private sealed class FixedSource(IReadOnlyList<Vacancy> vacancies) : IVacancySource
    {
        public string Name => "fixed";

        public Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct) => Task.FromResult(vacancies);
    }
}
