using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Stores scores in PostgreSQL. A score is final when every channel has sent the vacancy (or Telegram is off):
/// until then a changed filter still decides whether the other channel sends it.
/// </summary>
public sealed class MatchRepository(VacancyRadarDbContext db) : IMatchRepository
{
    public async Task<IReadOnlyList<StoredVacancy>> GetVacanciesToScoreAsync(
        StoredFilter filter, DateTimeOffset publishedSince, int limit, CancellationToken ct)
    {
        var vacancies = await db.Vacancies
            .AsNoTracking()
            .Where(v => v.PublishedAt >= publishedSince)
            // The versions are compared for equality, not "older than": a filter saved while scoring
            // is running then always makes the result out of date, whatever the order of the two commits.
            .Where(v => !db.Matches.Any(m =>
                m.TenantId == filter.TenantId
                && m.VacancyId == v.Id
                && ((m.NotifiedAt != null && m.TelegramNotifiedAt != null) || m.FilterUpdatedAt == filter.UpdatedAt)))
            .OrderBy(v => v.Id)
            .Take(limit)
            .ToListAsync(ct);

        return vacancies.Select(ToStored).ToArray();
    }

    public async Task<StoredVacancy?> GetVacancyToScoreAsync(
        StoredFilter filter, long vacancyId, DateTimeOffset publishedSince, CancellationToken ct)
    {
        var vacancy = await db.Vacancies
            .AsNoTracking()
            .Where(v => v.Id == vacancyId && v.PublishedAt >= publishedSince)
            .Where(v => !db.Matches.Any(m =>
                m.TenantId == filter.TenantId && m.VacancyId == v.Id
                && m.NotifiedAt != null && m.TelegramNotifiedAt != null))
            .SingleOrDefaultAsync(ct);

        return vacancy is null ? null : ToStored(vacancy);
    }

    public async Task SaveAsync(StoredFilter filter, IReadOnlyList<VacancyMatch> matches, CancellationToken ct)
    {
        // One statement for the whole batch, like in VacancyRepository.
        var vacancyIds = matches.Select(m => m.VacancyId).ToArray();
        var points = matches.Select(m => m.Score.Points).ToArray();
        var passed = matches.Select(m => m.Score.Passed).ToArray();
        var reasons = matches.Select(m => MatchJson.Write(m.Score.Reasons)).ToArray();
        var requirements = matches.Select(m => MatchJson.Write(m.Score.Requirements)).ToArray();

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO matches (
                tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at)
            SELECT {filter.TenantId}, m.vacancy_id, m.score, m.passed, m.reasons::jsonb, m.requirements::jsonb, {filter.UpdatedAt}
            FROM unnest(
                {vacancyIds}::bigint[], {points}::integer[], {passed}::boolean[], {reasons}::text[], {requirements}::text[])
                AS m (vacancy_id, score, passed, reasons, requirements)
            ORDER BY m.vacancy_id
            ON CONFLICT (tenant_id, vacancy_id) DO UPDATE SET
                score = excluded.score,
                passed = excluded.passed,
                reasons = excluded.reasons,
                requirements = excluded.requirements,
                filter_updated_at = excluded.filter_updated_at,
                scored_at = now()
            WHERE matches.notified_at IS NULL OR matches.telegram_notified_at IS NULL
            """,
            ct);
    }

    private static StoredVacancy ToStored(VacancyEntity v) => new(v.Id, new Vacancy(
        v.Source, v.ExternalId, new Uri(v.Url), v.Title, v.Company, v.Location, v.Salary, v.Description, v.PublishedAt));
}
