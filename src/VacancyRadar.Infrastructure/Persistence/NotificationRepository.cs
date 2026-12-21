using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Finds suitable vacancies that were not sent yet and marks them as sent.</summary>
public sealed class NotificationRepository(VacancyRadarDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<UnsentVacancies>> GetUnsentAsync(DateTimeOffset publishedSince, CancellationToken ct)
    {
        var rows = await (
            from match in db.Matches
            join filter in db.Filters on match.TenantId equals filter.TenantId
            join tenant in db.Tenants on match.TenantId equals tenant.Id
            join vacancy in db.Vacancies on match.VacancyId equals vacancy.Id
            where match.Passed
                && match.NotifiedAt == null
                // The filter may have changed after scoring: such a score waits until the next run.
                && match.FilterUpdatedAt == filter.UpdatedAt
                && vacancy.PublishedAt >= publishedSince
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

    public async Task MarkAsSentAsync(long tenantId, IReadOnlyList<long> vacancyIds, CancellationToken ct)
    {
        var ids = vacancyIds.ToArray();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE matches SET notified_at = now() WHERE tenant_id = {tenantId} AND vacancy_id = ANY ({ids})", ct);
    }
}
