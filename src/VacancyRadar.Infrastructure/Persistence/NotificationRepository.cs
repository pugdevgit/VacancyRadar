using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Finds suitable vacancies that were not sent yet and marks them as sent. The marks first lock the rows in the order of
/// their ids, the same in which <see cref="MatchRepository"/> saves scores. Without it the two services could wait for
/// each other forever; PostgreSQL would then cancel one of them, perhaps the mark of an email that is already out.
/// </summary>
public sealed class NotificationRepository(VacancyRadarDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<UnsentVacancies>> GetUnsentAsync(NotificationChannel channel, CancellationToken ct)
    {
        var unsent = channel switch
        {
            NotificationChannel.Email => db.Matches.Where(m => m.NotifiedAt == null),
            NotificationChannel.Telegram => db.Matches.Where(m => m.TelegramNotifiedAt == null),
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, message: null),
        };

        var rows = await (
            from match in unsent
            join filter in db.Filters on match.TenantId equals filter.TenantId
            join tenant in db.Tenants on match.TenantId equals tenant.Id
            join vacancy in db.Vacancies on match.VacancyId equals vacancy.Id
            where match.Passed
                // The filter may have changed after scoring: such a score waits until the next run.
                && match.FilterUpdatedAt == filter.UpdatedAt
            orderby match.TenantId, match.Score descending, vacancy.PublishedAt descending, vacancy.Id descending
            select new
            {
                match.TenantId, tenant.Email, vacancy.Id, vacancy.Title, vacancy.Company, vacancy.Location,
                vacancy.Salary, vacancy.Url, match.Score, match.Reasons, match.Requirements,
            })
            .ToListAsync(ct);

        return rows
            .GroupBy(row => (row.TenantId, row.Email))
            .Select(user => new UnsentVacancies(user.Key.TenantId, user.Key.Email, user
                .Select(row => new SuitableVacancy(
                    row.Id, row.Title, row.Company, row.Location, row.Salary, new Uri(row.Url), row.Score,
                    MatchJson.Read<ScoreReason>(row.Reasons), MatchJson.Read<RequirementCheck>(row.Requirements)))
                .ToArray()))
            .ToArray();
    }

    public async Task MarkAsSentAsync(
        NotificationChannel channel, long tenantId, IReadOnlyList<long> vacancyIds, CancellationToken ct)
    {
        var ids = vacancyIds.ToArray();
        // Two statements, because the name of a column cannot be a parameter.
        await db.Database.ExecuteSqlAsync(
            channel switch
            {
                NotificationChannel.Email =>
                    $"""
                    WITH locked AS (
                        SELECT vacancy_id FROM matches
                        WHERE tenant_id = {tenantId} AND vacancy_id = ANY ({ids})
                        ORDER BY vacancy_id FOR UPDATE)
                    UPDATE matches SET notified_at = now()
                    FROM locked WHERE matches.tenant_id = {tenantId} AND matches.vacancy_id = locked.vacancy_id
                    """,
                NotificationChannel.Telegram =>
                    $"""
                    WITH locked AS (
                        SELECT vacancy_id FROM matches
                        WHERE tenant_id = {tenantId} AND vacancy_id = ANY ({ids})
                        ORDER BY vacancy_id FOR UPDATE)
                    UPDATE matches SET telegram_notified_at = now()
                    FROM locked WHERE matches.tenant_id = {tenantId} AND matches.vacancy_id = locked.vacancy_id
                    """,
                _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, message: null),
            },
            ct);
    }

    public async Task SkipTelegramForSentByEmailAsync(long tenantId, CancellationToken ct) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            WITH locked AS (
                SELECT vacancy_id FROM matches
                WHERE tenant_id = {tenantId} AND notified_at IS NOT NULL AND telegram_notified_at IS NULL
                ORDER BY vacancy_id FOR UPDATE)
            UPDATE matches SET telegram_notified_at = now()
            FROM locked WHERE matches.tenant_id = {tenantId} AND matches.vacancy_id = locked.vacancy_id
            """,
            ct);
}
