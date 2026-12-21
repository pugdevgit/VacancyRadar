using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Applications;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Stores applications in PostgreSQL with one statement, so two simultaneous saves cannot fail or mix.</summary>
public sealed class ApplicationRepository(VacancyRadarDbContext db) : IApplicationRepository
{
    public async Task<bool> SaveAsync(long tenantId, long vacancyId, string status, string? note, CancellationToken ct)
    {
        // SELECT instead of VALUES: without the vacancy there is nothing to insert, and no row is counted.
        // The time changes only together with the data, so a repeated request does not move the application
        // to the top of the list. IS DISTINCT FROM, unlike <>, also compares NULL notes.
        var saved = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO applications (tenant_id, vacancy_id, status, note)
            SELECT {tenantId}, v.id, {status}, {note}
            FROM vacancies v
            WHERE v.id = {vacancyId}
            ON CONFLICT (tenant_id, vacancy_id) DO UPDATE SET
                status = excluded.status,
                note = excluded.note,
                updated_at = CASE
                    WHEN (applications.status, applications.note) IS DISTINCT FROM (excluded.status, excluded.note)
                    THEN now()
                    ELSE applications.updated_at
                END
            """,
            ct);

        return saved > 0;
    }
}
