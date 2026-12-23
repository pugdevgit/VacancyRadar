using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Email;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Matcher;
using VacancyRadar.Notifier;
using VacancyRadar.Tests.Matcher;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Notifier;

/// <summary>
/// Which vacancies are sent is decided by SQL, so these tests use a real PostgreSQL and the real scoring run.
/// Both channels are fakes here; SMTP and the Bot API are covered by their own tests.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class VacancyNotifierTests(PostgresFixture database) : IAsyncLifetime
{
    private const string User = "user@example.com";
    private const string Other = "other@example.com";

    private static readonly VacancyFilter DotNet = new(
        new Dictionary<string, int> { [".NET"] = 10, ["Redis"] = 5 }, new Dictionary<string, int>(), Threshold: 10,
        EnglishLevel: EnglishLevel.B1);

    private readonly FakeSender _sender = new();

    /// <summary>Off in most tests, as it is by default.</summary>
    private FakeTelegram? _telegram;

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    [Fact]
    public async Task One_email_has_all_suitable_vacancies_the_best_first()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(
            Vacancy("old", "Plain .NET", daysAgo: 2),
            Vacancy("new", "Newer .NET", daysAgo: 1),
            Vacancy("best", ".NET with Redis", daysAgo: 3),
            Vacancy("other", "Java Developer", daysAgo: 1));

        var summary = await ScoreAndNotifyAsync();

        Assert.Equal(new NotificationSummary(Messages: 1, Vacancies: 3, Failed: 0), summary);
        var email = Assert.Single(_sender.Sent);
        Assert.Equal(User, email.To);
        Assert.Equal(
            [".NET with Redis", "Newer .NET", "Plain .NET"],
            email.Text.Split('\n').Where(line => line.Contains(".NET") && !line.Contains("points")));
        // Reasons and flags are read back from the database.
        Assert.Contains("15 points: .NET +10, Redis +5\nNote: asks for English C1\n", email.Text);
    }

    [Fact]
    public async Task Sent_vacancies_are_not_sent_again_and_new_ones_are()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAndNotifyAsync();

        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());

        await AddVacanciesAsync(Vacancy("2", "Second .NET"));
        await ScoreAndNotifyAsync();

        Assert.Equal(2, _sender.Sent.Count);
        Assert.DoesNotContain("First", _sender.Sent[1].Text);
        Assert.Contains("Second", _sender.Sent[1].Text);
    }

    [Fact]
    public async Task Changed_filter_does_not_repeat_sent_vacancies()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAndNotifyAsync();

        await SaveFilterAsync(DotNet with { Threshold = 5 });

        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());
    }

    [Fact]
    public async Task Without_suitable_vacancies_no_email_is_sent()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "Java Developer"));

        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Failed_email_is_sent_with_the_next_run()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        _sender.FailFor = User;

        Assert.Equal(new NotificationSummary(0, 0, Failed: 1), await ScoreAndNotifyAsync());

        _sender.FailFor = null;
        Assert.Equal(new NotificationSummary(1, 1, 0), await ScoreAndNotifyAsync());
    }

    [Fact]
    public async Task Failed_email_of_one_user_does_not_stop_the_others()
    {
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(DotNet, "other@example.com");
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        _sender.FailFor = User;

        Assert.Equal(new NotificationSummary(1, 1, Failed: 1), await ScoreAndNotifyAsync());
        Assert.Equal("other@example.com", Assert.Single(_sender.Sent).To);

        // Only the email that failed is sent again.
        _sender.FailFor = null;
        await ScoreAndNotifyAsync();
        Assert.Equal(["other@example.com", User], _sender.Sent.Select(e => e.To));
    }

    /// <summary>The email is already out, so stopping the program must not leave its vacancies unsent.</summary>
    [Fact]
    public async Task Shutdown_right_after_sending_does_not_repeat_the_email()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAsync();
        using var shutdown = new CancellationTokenSource();
        _sender.AfterSending = shutdown.Cancel;

        await NotifyAsync(shutdown.Token);

        _sender.AfterSending = null;
        // Telegram is turned on with the next start: it must not get what already came by email.
        _telegram = new FakeTelegram();
        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());
        Assert.Single(_sender.Sent);
    }

    [Fact]
    public async Task Score_of_an_older_filter_is_not_sent()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAsync();

        await SaveFilterAsync(DotNet with { Threshold = 15 });

        Assert.Equal(new NotificationSummary(0, 0, 0), await NotifyAsync(Ct));
    }

    /// <summary>The mail server or the notifier may be down for longer than vacancies are considered fresh.</summary>
    [Fact]
    public async Task Vacancy_that_became_old_while_waiting_is_still_sent()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAsync();
        await ExecuteAsync("UPDATE vacancies SET published_at = now() - interval '8 days'");

        Assert.Equal(new NotificationSummary(1, 1, 0), await NotifyAsync(Ct));
    }

    [Fact]
    public async Task Both_channels_get_every_vacancy_once()
    {
        _telegram = new FakeTelegram();
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"), Vacancy("2", "Second .NET"));

        Assert.Equal(new NotificationSummary(Messages: 3, Vacancies: 4, Failed: 0), await ScoreAndNotifyAsync());
        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());

        Assert.Single(_sender.Sent);
        Assert.Equal([1, 2], _telegram.Sent.Order());
    }

    [Theory]
    [InlineData(NotificationChannel.Email)]
    [InlineData(NotificationChannel.Telegram)]
    public async Task Failure_of_one_channel_neither_stops_nor_repeats_the_other(NotificationChannel broken)
    {
        _telegram = new FakeTelegram { FailAfter = broken == NotificationChannel.Telegram ? 0 : null };
        _sender.FailFor = broken == NotificationChannel.Email ? User : null;
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));

        Assert.Equal(new NotificationSummary(1, 1, Failed: 1), await ScoreAndNotifyAsync());

        (_telegram.FailAfter, _sender.FailFor) = (null, null);
        Assert.Equal(new NotificationSummary(1, 1, 0), await ScoreAndNotifyAsync());
        Assert.Single(_sender.Sent);
        Assert.Equal([1], _telegram.Sent);
    }

    /// <summary>A long list goes to Telegram in parts; here every part has one vacancy.</summary>
    [Fact]
    public async Task Parts_that_were_accepted_are_not_repeated()
    {
        _telegram = new FakeTelegram { FailAfter = 2 };
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"), Vacancy("2", "Second .NET"), Vacancy("3", "Third .NET"));

        Assert.Equal(1, (await ScoreAndNotifyAsync()).Failed);
        Assert.Equal(2, _telegram.SentTo.Count);

        _telegram.FailAfter = null;
        Assert.Equal(new NotificationSummary(1, 1, 0), await ScoreAndNotifyAsync());
        Assert.Equal([1, 2, 3], _telegram.Sent.Order());
    }

    [Fact]
    public async Task Turning_telegram_on_sends_only_what_did_not_come_by_email_before()
    {
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAndNotifyAsync();
        _sender.FailFor = User;
        await AddVacanciesAsync(Vacancy("2", "Second .NET"));
        await ScoreAndNotifyAsync();

        _telegram = new FakeTelegram();
        await ScoreAndNotifyAsync();

        Assert.Equal([2], _telegram.Sent);
    }

    [Fact]
    public async Task Telegram_gets_only_the_vacancies_of_its_user()
    {
        _telegram = new FakeTelegram { OnlyFor = User };
        await SaveFilterAsync(DotNet);
        await SaveFilterAsync(DotNet with { Threshold = 15 }, Other);
        await AddVacanciesAsync(Vacancy("1", "Only for the first .NET"), Vacancy("2", "For both .NET Redis"));

        Assert.Equal(new NotificationSummary(Messages: 4, Vacancies: 5, Failed: 0), await ScoreAndNotifyAsync());

        Assert.Equal([User, Other], _sender.Sent.Select(e => e.To));
        Assert.Equal([(1, User), (2, User)], _telegram.SentTo.Order());
        // Nothing waits for a channel that the other user does not have, also after the user gets it.
        _telegram.OnlyFor = null;
        Assert.Equal(new NotificationSummary(0, 0, 0), await ScoreAndNotifyAsync());
    }

    /// <summary>After a sent email nothing is left for Telegram, so only a failed one shows whether the chat is checked.</summary>
    [Fact]
    public async Task Failed_email_of_a_user_without_telegram_does_not_go_to_the_chat_of_another()
    {
        _telegram = new FakeTelegram { OnlyFor = User };
        _sender.FailFor = Other;
        await SaveFilterAsync(DotNet, Other);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));

        Assert.Equal(new NotificationSummary(0, 0, Failed: 1), await ScoreAndNotifyAsync());
        Assert.Empty(_telegram.SentTo);

        _sender.FailFor = null;
        Assert.Equal(new NotificationSummary(1, 1, 0), await ScoreAndNotifyAsync());
        Assert.Empty(_telegram.SentTo);
    }

    [Fact]
    public async Task Email_to_a_user_without_telegram_does_not_cancel_what_waits_for_telegram()
    {
        _telegram = new FakeTelegram { OnlyFor = User, FailAfter = 0 };
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAndNotifyAsync();
        await SaveFilterAsync(DotNet, Other);
        await ScoreAndNotifyAsync();
        Assert.Equal([User, Other], _sender.Sent.Select(e => e.To));

        _telegram.FailAfter = null;
        Assert.Equal(new NotificationSummary(1, 1, 0), await ScoreAndNotifyAsync());
        Assert.Equal([(1, User)], _telegram.SentTo);
    }

    /// <summary>Without a new score such a vacancy would wait for Telegram forever: only up-to-date scores are sent.</summary>
    [Theory]
    [InlineData(5, new long[] { 1 })]
    [InlineData(50, new long[0])]
    public async Task Changed_filter_decides_about_a_channel_that_still_waits(int threshold, long[] expected)
    {
        _telegram = new FakeTelegram { FailAfter = 0 };
        await SaveFilterAsync(DotNet);
        await AddVacanciesAsync(Vacancy("1", "First .NET"));
        await ScoreAndNotifyAsync();

        await SaveFilterAsync(DotNet with { Threshold = threshold });
        _telegram.FailAfter = null;
        await ScoreAndNotifyAsync();

        Assert.Equal(expected, _telegram.Sent);
        Assert.Single(_sender.Sent);
    }

    private async Task<NotificationSummary> ScoreAndNotifyAsync()
    {
        await ScoreAsync();
        return await NotifyAsync(Ct);
    }

    private Task<MatchingSummary> ScoreAsync() =>
        new VacancyMatcher(
            new FilterRepository(_db), new MatchRepository(_db), new RecordingPublisher(), new FixedMatchingOptions(maxAgeDays: 7),
            TimeProvider.System, NullLogger<VacancyMatcher>.Instance).ScoreOutdatedAsync(Ct);

    private Task<NotificationSummary> NotifyAsync(CancellationToken ct) =>
        new VacancyNotifier(
            new NotificationRepository(_db), Senders(), NullLogger<VacancyNotifier>.Instance).RunAsync(ct);

    private IEnumerable<INotificationSender> Senders() =>
        _telegram is null ? [new EmailNotificationSender(_sender)] : [new EmailNotificationSender(_sender), _telegram];

    private static Vacancy Vacancy(string id, string title, int daysAgo = 0) =>
        TestVacancies.Create(id, DateTimeOffset.UtcNow.AddDays(-daysAgo)) with { Title = title, Description = "English: C1." };

    private Task AddVacanciesAsync(params Vacancy[] vacancies) => new VacancyRepository(_db).AddNewAsync(vacancies, Ct);

    private async Task SaveFilterAsync(VacancyFilter filter, string email = User)
    {
        var tenantId = await new TenantRepository(_db).GetOrAddAsync(email, Ct);
        await new FilterRepository(_db).SaveAsync(tenantId, filter, Ct);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Ct);
    }

    /// <summary>Sends every vacancy as a message of its own.</summary>
    private sealed class FakeTelegram : INotificationSender
    {
        public NotificationChannel Channel => NotificationChannel.Telegram;

        public List<(long Id, string Email)> SentTo { get; } = [];

        public IEnumerable<long> Sent => SentTo.Select(s => s.Id);

        /// <summary>Whose chat it is; null means every user has one.</summary>
        public string? OnlyFor { get; set; }

        /// <summary>How many messages are accepted before Telegram goes down; null when it works.</summary>
        public int? FailAfter { get; set; }

        public bool CanReach(string email) => OnlyFor is null || email == OnlyFor;

        public async IAsyncEnumerable<IReadOnlyList<long>> SendAsync(
            UnsentVacancies unsent, [EnumeratorCancellation] CancellationToken ct)
        {
            foreach (var vacancy in unsent.Vacancies)
            {
                if (SentTo.Count >= FailAfter)
                {
                    throw new InvalidOperationException("Telegram is down.");
                }

                await Task.Yield();
                SentTo.Add((vacancy.Id, unsent.Email));
                yield return [vacancy.Id];
            }
        }
    }

    private sealed class FakeSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public string? FailFor { get; set; }

        public Action? AfterSending { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken ct)
        {
            if (message.To == FailFor)
            {
                return Task.FromException(new EmailSendingException("The mail server is down."));
            }

            Sent.Add(message);
            AfterSending?.Invoke();
            return Task.CompletedTask;
        }
    }
}
