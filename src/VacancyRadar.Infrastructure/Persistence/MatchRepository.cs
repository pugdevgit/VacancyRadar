using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Stores scores in PostgreSQL.</summary>
public sealed class MatchRepository(VacancyRadarDbContext db) : IMatchRepository
{
    // Names instead of numbers for enums, so the stored JSON is readable and survives reordering.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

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
                && (m.NotifiedAt != null || m.FilterUpdatedAt == filter.UpdatedAt)))
            .OrderBy(v => v.Id)
            .Take(limit)
            .ToListAsync(ct);

        return vacancies
            .Select(v => new StoredVacancy(v.Id, new Vacancy(
                v.Source, v.ExternalId, new Uri(v.Url), v.Title, v.Company, v.Location, v.Salary,
                v.Description, v.PublishedAt)))
            .ToArray();
    }

    public async Task SaveAsync(StoredFilter filter, IReadOnlyList<VacancyMatch> matches, CancellationToken ct)
    {
        // One statement for the whole batch, like in VacancyRepository.
        var vacancyIds = matches.Select(m => m.VacancyId).ToArray();
        var points = matches.Select(m => m.Score.Points).ToArray();
        var passed = matches.Select(m => m.Score.Passed).ToArray();
        var reasons = matches.Select(m => JsonSerializer.Serialize(m.Score.Reasons, Json)).ToArray();
        var requirements = matches.Select(m => JsonSerializer.Serialize(m.Score.Requirements, Json)).ToArray();

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO matches (
                tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at)
            SELECT {filter.TenantId}, m.vacancy_id, m.score, m.passed, m.reasons::jsonb, m.requirements::jsonb, {filter.UpdatedAt}
            FROM unnest(
                {vacancyIds}::bigint[], {points}::integer[], {passed}::boolean[], {reasons}::text[], {requirements}::text[])
                AS m (vacancy_id, score, passed, reasons, requirements)
            ON CONFLICT (tenant_id, vacancy_id) DO UPDATE SET
                score = excluded.score,
                passed = excluded.passed,
                reasons = excluded.reasons,
                requirements = excluded.requirements,
                filter_updated_at = excluded.filter_updated_at,
                scored_at = now()
            WHERE matches.notified_at IS NULL
            """,
            ct);
    }
}
