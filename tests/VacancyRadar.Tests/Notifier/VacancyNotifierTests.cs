using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Matcher;
using VacancyRadar.Notifier;
using VacancyRadar.Tests.Matcher;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Notifier;

/// <summary>
/// Which vacancies are sent is decided by SQL, so these tests use a real PostgreSQL and the real scoring run.
/// Emails go to a fake sender; SMTP itself is covered by its own tests.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class VacancyNotifierTests(PostgresFixture database) : IAsyncLifetime
{
    private const string User = "user@example.com";

    private static readonly VacancyFilter DotNet = new(
        new Dictionary<string, int> { [".NET"] = 10, ["Redis"] = 5 }, new Dictionary<string, int>(), Threshold: 10,
        EnglishLevel: EnglishLevel.B1);

    private readonly FakeSender _sender = new();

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

        Assert.Equal(new NotificationSummary(Emails: 1, Vacancies: 3, Failed: 0), summary);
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
            new NotificationRepository(_db), _sender, NullLogger<VacancyNotifier>.Instance).RunAsync(ct);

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
