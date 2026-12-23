using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Matcher;
using VacancyRadar.Tests.Messaging;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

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
        await StopWhenIdleAsync(matcher);
        Assert.Equal(0u, await CountMessagesAsync<VacancyCollected>());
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
        await StopWhenIdleAsync(matcher);
        // Messages that were taken but not confirmed would be back in the queue now.
        Assert.Equal(0u, await CountMessagesAsync<VacancyCollected>());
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

    /// <summary>The count of messages leaves out those that are being handled, so the last one gets time to finish.</summary>
    private static async Task StopWhenIdleAsync(IHost matcher)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
        await matcher.StopAsync(Ct);
    }

    /// <summary>The program as in Program.cs, with settings for the test servers.</summary>
    private IHost CreateMatcher()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:VacancyRadar"] = database.ConnectionString,
            ["RabbitMq:Host"] = rabbit.Settings.Host,
            ["RabbitMq:Workers"] = "4",
            ["RabbitMq:Port"] = rabbit.Settings.Port.ToString(CultureInfo.InvariantCulture),
        });
        builder.Services.AddMatcher(builder.Configuration);
        return builder.Build();
    }

    private Task CollectAsync(params Vacancy[] vacancies) =>
        new VacancyCollector(
            [new FixedSource(vacancies)], new VacancyRepository(_db),
            new Outbox(_db, new RabbitMqPublisher(_connection, Options.Create(rabbit.Settings)), NullLogger<Outbox>.Instance),
            NullLogger<VacancyCollector>.Instance).RunAsync(Ct);

    private static Vacancy TestVacancy(string id) => TestVacancies.Create(id, DateTimeOffset.UtcNow);

    private async Task<uint> CountMessagesAsync<T>()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.MessageCountAsync(RabbitMqTopology.RouteOf<T>().Queue, Ct);
    }

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    private sealed class FixedSource(IReadOnlyList<Vacancy> vacancies) : IVacancySource
    {
        public string Name => "fixed";

        public Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct) => Task.FromResult(vacancies);
    }
}
