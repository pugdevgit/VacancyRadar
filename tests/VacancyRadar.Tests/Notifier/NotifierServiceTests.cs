using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Matcher;
using VacancyRadar.Notifier;
using VacancyRadar.Tests.Email;
using VacancyRadar.Tests.Matcher;
using VacancyRadar.Tests.Messaging;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Notifier;

/// <summary>The whole way from a scored vacancy to an email: the real notifier with PostgreSQL, RabbitMQ and Mailpit.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class NotifierServiceTests(PostgresFixture database, RabbitMqFixture rabbit, MailpitFixture mailpit)
    : IClassFixture<RabbitMqFixture>, IClassFixture<MailpitFixture>, IAsyncLifetime
{
    private static readonly TimeSpan BatchDelay = TimeSpan.FromSeconds(1);

    private readonly HttpClient _mailpitApi = mailpit.CreateApiClient();

    private readonly RabbitMqConnection _connection = new(
        Options.Create(rabbit.Settings), new RabbitMqTopology(RabbitMqTopology.DefaultRetryDelay));

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await _mailpitApi.DeleteAsync("messages", Ct);

        var tenantId = await new TenantRepository(_db).GetOrAddAsync("user@example.com", Ct);
        await new FilterRepository(_db).SaveAsync(
            tenantId,
            new VacancyFilter(new Dictionary<string, int> { [".NET"] = 10 }, new Dictionary<string, int>(), Threshold: 10),
            Ct);
    }

    public async ValueTask DisposeAsync()
    {
        _mailpitApi.Dispose();
        await _connection.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Vacancies_scored_by_the_matcher_come_in_one_email()
    {
        using var notifier = CreateNotifier();
        await notifier.StartAsync(Ct);
        // The run at startup finds nothing, so only the messages can cause the email.
        await Task.Delay(BatchDelay, Ct);

        await CollectAndScoreAsync("1", "2");

        await UntilAsync(async () => await CountEmailsAsync() > 0);
        Assert.Contains("2 new vacancies", await ReadLastSubjectAsync());
        await notifier.StopAsync(Ct);
    }

    [Fact]
    public async Task Vacancies_scored_while_the_notifier_was_off_come_once_after_its_start()
    {
        await CollectAndScoreAsync("1", "2");
        Assert.Equal(2u, await CountMessagesAsync());

        using var notifier = CreateNotifier();
        await notifier.StartAsync(Ct);

        await UntilAsync(async () => await CountEmailsAsync() > 0);
        // The two messages cause one more run, which must find nothing to send.
        await Task.Delay(BatchDelay * 2.5, Ct);
        Assert.Equal(1, await CountEmailsAsync());
        await notifier.StopAsync(Ct);
        Assert.Equal(0u, await CountMessagesAsync());
    }

    /// <summary>The program as in Program.cs, with settings for the test servers.</summary>
    private IHost CreateNotifier()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:VacancyRadar"] = database.ConnectionString,
            ["RabbitMq:Host"] = rabbit.Settings.Host,
            ["RabbitMq:Port"] = rabbit.Settings.Port.ToString(CultureInfo.InvariantCulture),
            ["Smtp:Host"] = mailpit.Settings.Host,
            ["Smtp:Port"] = mailpit.Settings.Port.ToString(CultureInfo.InvariantCulture),
            ["Smtp:Security"] = "None",
            ["Smtp:From"] = mailpit.Settings.From,
            ["Notifier:BatchDelay"] = BatchDelay.ToString(),
        });
        builder.Services.AddNotifier(builder.Configuration);
        return builder.Build();
    }

    private async Task CollectAndScoreAsync(params string[] ids)
    {
        await new VacancyRepository(_db).AddNewAsync(
            ids.Select(id => TestVacancies.Create(id, DateTimeOffset.UtcNow)).ToArray(), Ct);
        await new VacancyMatcher(
            new FilterRepository(_db), new MatchRepository(_db),
            new RabbitMqPublisher(_connection, Options.Create(rabbit.Settings)), new FixedMatchingOptions(maxAgeDays: 7),
            TimeProvider.System, NullLogger<VacancyMatcher>.Instance).ScoreOutdatedAsync(Ct);
    }

    private async Task<uint> CountMessagesAsync()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.MessageCountAsync(RabbitMqTopology.RouteOf<VacancyMatched>().Queue, Ct);
    }

    private async Task<int> CountEmailsAsync() =>
        (await _mailpitApi.GetFromJsonAsync<JsonElement>("messages", Ct)).GetProperty("total").GetInt32();

    private async Task<string?> ReadLastSubjectAsync() =>
        (await _mailpitApi.GetFromJsonAsync<JsonElement>("message/latest", Ct)).GetProperty("Subject").GetString();

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }
}
