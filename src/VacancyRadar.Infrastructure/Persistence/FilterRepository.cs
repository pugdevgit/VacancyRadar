using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Stores filters in PostgreSQL. A filter is saved with one statement, so two simultaneous saves cannot fail or mix.</summary>
public sealed class FilterRepository(VacancyRadarDbContext db) : IFilterRepository
{
    public async Task SaveAsync(long tenantId, VacancyFilter filter, CancellationToken ct)
    {
        var keywords = JsonSerializer.Serialize(filter.Keywords);
        var stopWords = JsonSerializer.Serialize(filter.StopWords);

        // The spelling that the CHECK constraints of the table expect: "remote", "B2".
        var workFormat = filter.WorkFormat?.ToString().ToLowerInvariant();
        var englishLevel = filter.EnglishLevel?.ToString();

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO filters (
                tenant_id, keywords, stop_words, work_format, city, english_level, experience_years, threshold)
            VALUES (
                {tenantId}, {keywords}::jsonb, {stopWords}::jsonb, {workFormat}, {filter.City},
                {englishLevel}, {filter.ExperienceYears}, {filter.Threshold})
            ON CONFLICT (tenant_id) DO UPDATE SET
                keywords = excluded.keywords,
                stop_words = excluded.stop_words,
                work_format = excluded.work_format,
                city = excluded.city,
                english_level = excluded.english_level,
                experience_years = excluded.experience_years,
                threshold = excluded.threshold,
                updated_at = now()
            """,
            ct);
    }

    public async Task<IReadOnlyList<StoredFilter>> GetAllAsync(CancellationToken ct)
    {
        var filters = await db.Filters.AsNoTracking().OrderBy(f => f.TenantId).ToListAsync(ct);

        return filters
            .Select(f => new StoredFilter(
                f.TenantId,
                new VacancyFilter(
                    f.Keywords,
                    f.StopWords,
                    f.Threshold,
                    f.WorkFormat is null ? null : Enum.Parse<WorkFormat>(f.WorkFormat, ignoreCase: true),
                    f.City,
                    f.EnglishLevel is null ? null : Enum.Parse<EnglishLevel>(f.EnglishLevel),
                    f.ExperienceYears),
                f.UpdatedAt))
            .ToArray();
    }
}
