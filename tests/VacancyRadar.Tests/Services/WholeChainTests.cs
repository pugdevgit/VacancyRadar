using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Api;
using VacancyRadar.Tests.Email;
using VacancyRadar.Tests.Messaging;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Support.Eventually;

namespace VacancyRadar.Tests.Services;

/// <summary>
/// The goal of the system: every suitable vacancy of the feeds reaches the user exactly once through every channel.
/// The real collector, matcher and notifier with PostgreSQL, RabbitMQ and Mailpit; only the sites and Telegram are made up.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class WholeChainTests(PostgresFixture database, RabbitMqFixture rabbit, MailpitFixture mailpit)
    : IClassFixture<RabbitMqFixture>, IClassFixture<MailpitFixture>, IAsyncLifetime
{
    // The two feeds have seven valid vacancies, one of them for a DevOps engineer.
    private const int Collected = 7;
    private const int Suitable = 6;

    private readonly HttpClient _mailpitApi = mailpit.CreateApiClient();

    private readonly RabbitMqConnection _connection = new(
        Options.Create(rabbit.Settings), new RabbitMqTopology(RabbitMqTopology.DefaultRetryDelay));

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private FakeTelegramServer _telegram = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await RabbitMqFixture.DeleteQueuesAsync(_connection);
        await _mailpitApi.DeleteAsync("messages", Ct);
        _telegram = await FakeTelegramServer.StartAsync();

        var tenantId = await new TenantRepository(_db).GetOrAddAsync("user@example.com", Ct);
        await new FilterRepository(_db).SaveAsync(
            tenantId,
            new VacancyFilter(
                new Dictionary<string, int> { [".NET"] = 10, ["C#"] = 10 }, new Dictionary<string, int>(), Threshold: 10),
            Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _telegram.DisposeAsync();
        _mailpitApi.Dispose();
        await _connection.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Vacancies_of_the_sites_reach_the_user_while_all_services_run()
    {
        using var matcher = TestServices.CreateMatcher(database, rabbit);
        using var notifier = TestServices.CreateNotifier(database, rabbit, mailpit, _telegram);
        await matcher.StartAsync(Ct);
        await notifier.StartAsync(Ct);
        // Their checks at startup find nothing, so from here on only messages connect the services.
        await Task.Delay(TimeSpan.FromSeconds(1), Ct);

        using var collector = TestServices.CreateCollector(database, rabbit);
        await collector.StartAsync(Ct);

        await UntilAsync(async () => await CountUnsentAsync() == 0 && await _db.Matches.CountAsync(Ct) == Collected);
        await Task.WhenAll(collector.StopAsync(Ct), matcher.StopAsync(Ct), notifier.StopAsync(Ct));
        await AssertEverythingCameOnceAsync();
    }

    [Fact]
    public async Task Nothing_is_lost_or_repeated_when_only_one_service_runs_at_a_time()
    {
        await RunAsync(TestServices.CreateCollector(database, rabbit), async () =>
            await CountMessagesAsync<VacancyCollected>() == Collected);
        await RunAsync(TestServices.CreateMatcher(database, rabbit), async () =>
            await _db.Matches.CountAsync(Ct) == Collected && await CountMessagesAsync<VacancyCollected>() == 0);
        await RunAsync(TestServices.CreateNotifier(database, rabbit, mailpit, _telegram), async () =>
            await CountUnsentAsync() == 0);

        // Once more, now with nothing new: whatever a service does at its start must not send a vacancy again.
        await RunAsync(TestServices.CreateCollector(database, rabbit), () => Task.FromResult(true));
        await RunAsync(TestServices.CreateMatcher(database, rabbit), () => Task.FromResult(true));
        await RunAsync(TestServices.CreateNotifier(database, rabbit, mailpit, _telegram), () => Task.FromResult(true));

        await AssertEverythingCameOnceAsync();
    }

    /// <summary>The goal of the login: two users save their filters through the Api, and each gets only what suits them.</summary>
    [Fact]
    public async Task Every_user_gets_only_the_vacancies_of_their_own_filter()
    {
        await using (var login = await FakeLoginServer.StartAsync())
        await using (var api = new ApiFactory(database.ConnectionString) { Login = login.Address })
        {
            foreach (var (email, word) in new[] { ("user@example.com", "Senior"), ("other@example.com", "DevOps") })
            {
                var filter = new { threshold = 10, keywords = new Dictionary<string, int> { [word] = 10 } };
                (await api.CreateClient(login.CreateToken(email)).PutAsJsonAsync("/filters", filter, Ct)).EnsureSuccessStatusCode();
            }
        }

        await RunAsync(TestServices.CreateCollector(database, rabbit), async () =>
            await CountMessagesAsync<VacancyCollected>() == Collected);
        await RunAsync(TestServices.CreateMatcher(database, rabbit), async () =>
            await _db.Matches.CountAsync(Ct) == 2 * Collected && await CountMessagesAsync<VacancyCollected>() == 0);
        await RunAsync(TestServices.CreateNotifier(database, rabbit, mailpit, _telegram), async () =>
            await CountUnsentAsync() == 0);

        var emails = (await ReadEmailsAsync()).OrderBy(email => email.To).ToArray();
        Assert.Equal(["other@example.com", "user@example.com"], emails.Select(email => email.To));
        Assert.Equal(["100007"], VacanciesIn(emails[0].Text));
        Assert.Equal(["100002", "200002"], VacanciesIn(emails[1].Text));
        // The chat belongs to the first user.
        Assert.Equal(["100002", "200002"], VacanciesIn(Assert.Single(_telegram.Messages)));
    }

    /// <summary>Runs one service until the condition is met, and a little longer to see what else it does.</summary>
    private static async Task RunAsync(IHost service, Func<Task<bool>> condition)
    {
        using (service)
        {
            await service.StartAsync(Ct);
            await UntilAsync(condition);
            await Task.Delay(TestServices.BatchDelay * 1.5, Ct);
            await service.StopAsync(Ct);
        }
    }

    private async Task AssertEverythingCameOnceAsync()
    {
        var links = await _db.Matches.Where(m => m.Passed)
            .Join(_db.Vacancies, m => m.VacancyId, v => v.Id, (_, v) => v.Url).ToListAsync(Ct);
        Assert.Equal(Suitable, links.Count);

        var emails = (await ReadEmailsAsync()).Select(email => email.Text).ToArray();
        Assert.All(links, link => Assert.Equal(1, CountOf(link, emails)));
        Assert.All(links, link => Assert.Equal(1, CountOf(link, _telegram.Messages)));

        Assert.Equal(0u, await CountMessagesAsync<VacancyCollected>());
        Assert.Equal(0u, await CountMessagesAsync<VacancyMatched>());
        Assert.Equal(0, await _db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM outbox").SingleAsync(Ct));
    }

    private static int CountOf(string link, IEnumerable<string> texts) => texts.Sum(text => text.Split(link).Length - 1);

    /// <summary>The numbers of the vacancies in the links to the two sites.</summary>
    private static IEnumerable<string> VacanciesIn(string text) =>
        VacancyNumber().Matches(text).Select(match => match.Value).Distinct().Order();

    [GeneratedRegex(@"\b[12]0000[0-9]\b")]
    private static partial Regex VacancyNumber();

    private async Task<(string To, string Text)[]> ReadEmailsAsync()
    {
        var list = await _mailpitApi.GetFromJsonAsync<JsonElement>("messages", Ct);
        var texts = new List<(string, string)>();
        foreach (var email in list.GetProperty("messages").EnumerateArray())
        {
            var full = await _mailpitApi.GetFromJsonAsync<JsonElement>($"message/{email.GetProperty("ID").GetString()}", Ct);
            var to = Assert.Single(full.GetProperty("To").EnumerateArray()).GetProperty("Address").GetString()!;
            texts.Add((to, full.GetProperty("Text").GetString()!));
        }

        return [.. texts];
    }

    private Task<int> CountUnsentAsync() =>
        _db.Matches.CountAsync(m => m.Passed && (m.NotifiedAt == null || m.TelegramNotifiedAt == null), Ct);

    private async Task<uint> CountMessagesAsync<T>()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.MessageCountAsync(RabbitMqTopology.RouteOf<T>().Queue, Ct);
    }
}
