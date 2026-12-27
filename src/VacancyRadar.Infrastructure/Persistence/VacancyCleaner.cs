using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Deletes old vacancies in small parts: each part is a transaction of its own, so rows are locked only for a short time,
/// and what is already deleted stays deleted if the program stops. The database deletes the scores itself (ON DELETE CASCADE).
/// </summary>
public sealed class VacancyCleaner(VacancyRadarDbContext db) : IVacancyCleaner
{
    public int BatchSize { get; init; } = 1000;

    public async Task<int> DeleteOldAsync(DateTimeOffset publishedBefore, CancellationToken ct)
    {
        // Npgsql writes timestamptz only from UTC values; the instant stays the same.
        var limit = publishedBefore.ToUniversalTime();
        int total = 0, deleted;
        do
        {
            // DELETE has no LIMIT, so the ids are chosen first; ARRAY makes sure that this happens only once.
            // SKIP LOCKED: a vacancy that somebody is using right now, for example to save an application, waits for the next day.
            deleted = await db.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM vacancies
                WHERE id = ANY (ARRAY(
                    SELECT v.id
                    FROM vacancies v
                    WHERE v.published_at < {limit}
                      AND NOT EXISTS (SELECT 1 FROM applications a WHERE a.vacancy_id = v.id)
                    ORDER BY v.published_at, v.id
                    LIMIT {BatchSize}
                    FOR UPDATE OF v SKIP LOCKED))
                """,
                ct);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}
