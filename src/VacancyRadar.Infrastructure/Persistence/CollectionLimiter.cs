using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Keeps the time of the last reading in PostgreSQL, so it survives a restart. Only the clock of the database is used,
/// and checking and recording is one statement: of two collectors that ask at the same time, one gets the permission.
/// </summary>
public sealed class CollectionLimiter(VacancyRadarDbContext db) : ICollectionLimiter
{
    public async Task<TimeSpan?> TryStartAsync(TimeSpan interval, CancellationToken ct)
    {
        var recorded = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO last_collection (started_at) VALUES (now())
            ON CONFLICT (id) DO UPDATE SET started_at = now()
            WHERE last_collection.started_at <= now() - {interval}
            """,
            ct);
        if (recorded == 1)
        {
            return null;
        }

        var wait = await db.Database
            .SqlQuery<TimeSpan>($"""SELECT started_at + {interval} - now() AS "Value" FROM last_collection""")
            .ToListAsync(ct);

        // The time may run out between the two statements.
        return wait.Count == 1 && wait[0] > TimeSpan.Zero ? wait[0] : TimeSpan.Zero;
    }
}
