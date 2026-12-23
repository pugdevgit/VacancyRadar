using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>
/// Matcher scores vacancies again after a filter change while Notifier marks them as sent. A deadlock would be costly here:
/// the email is already out, and without the mark it is sent again.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ConcurrentScoresTests(PostgresFixture database) : IAsyncLifetime
{
    private static readonly VacancyFilter Filter = new(
        new Dictionary<string, int> { [".NET"] = 10 }, new Dictionary<string, int>(), Threshold: 10);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(NotificationChannel.Email)]
    [InlineData(NotificationChannel.Telegram)]
    [InlineData(null)] // Telegram is off: Notifier closes its marks for everything that was sent by email
    public async Task Scoring_and_marking_the_same_vacancies_do_not_deadlock(NotificationChannel? channel)
    {
        var emailWasSent = channel is null;
        var vacancies = TestVacancies.Many(1000);
        await using var setup = CreateContext();
        var ids = await new VacancyRepository(setup).AddNewAsync(vacancies, Ct);
        var tenantId = await new TenantRepository(setup).GetOrAddAsync("user@example.com", Ct);
        await new FilterRepository(setup).SaveAsync(tenantId, Filter, Ct);
        var filter = Assert.Single(await new FilterRepository(setup).GetAllAsync(Ct));
        // Matcher reads the vacancies sorted, but saving must not rely on it.
        var scores = ids.OrderDescending().Select(id => new VacancyMatch(id, VacancyScorer.Score(vacancies[0], Filter))).ToArray();
        // The rows also lie in the table from the last to the first.
        await setup.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO matches (tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at, notified_at)
            SELECT {tenantId}, id, 10, true, '[]', '[]', now(), CASE WHEN {emailWasSent} THEN now() END
            FROM vacancies ORDER BY id DESC
            """,
            Ct);
        await using var matcher = CreateContext();
        await using var notifier = CreateContext();

        // A lock on a row in the middle stops both of them halfway. Without a common order each one already holds
        // the rows that the other needs next, so this does not depend on luck.
        await using var blocker = await setup.Database.BeginTransactionAsync(Ct);
        await setup.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM matches WHERE vacancy_id = {ids.Order().ElementAt(ids.Count / 2)} FOR UPDATE", Ct);
        var marking = channel is null
            ? new NotificationRepository(notifier).SkipTelegramForSentByEmailAsync(tenantId, Ct)
            : new NotificationRepository(notifier).MarkAsSentAsync(channel.Value, tenantId, ids, Ct);
        await UntilWaitingAsync(connections: 1);
        var scoring = new MatchRepository(matcher).SaveAsync(filter, scores, Ct);
        await UntilWaitingAsync(connections: 2);
        await blocker.CommitAsync(Ct);

        await Task.WhenAll(marking, scoring);
        Assert.Equal(ids.Count, await setup.Matches.CountAsync(
            m => channel == NotificationChannel.Email ? m.NotifiedAt != null : m.TelegramNotifiedAt != null, Ct));
    }

    /// <summary>Waits until so many connections are stopped by a lock.</summary>
    private async Task UntilWaitingAsync(int connections)
    {
        await using var db = CreateContext();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (await db.Database.SqlQuery<int>(
            $"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity
            WHERE datname = current_database() AND wait_event_type = 'Lock'
            """).SingleAsync(timeout.Token) < connections)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    private VacancyRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);
}
