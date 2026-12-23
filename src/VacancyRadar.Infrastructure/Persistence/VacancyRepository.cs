using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Messaging;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Stores vacancies in PostgreSQL. Duplicates are dropped by the database itself: the unique key
/// <c>(source, external_id)</c> with <c>ON CONFLICT DO NOTHING</c>. This also holds when two collectors
/// write at the same time, which a "SELECT, then INSERT" check in code would not guarantee.
/// </summary>
public sealed class VacancyRepository(VacancyRadarDbContext db) : IVacancyRepository
{
    public async Task<IReadOnlyList<long>> AddNewAsync(IReadOnlyList<Vacancy> vacancies, CancellationToken ct)
    {
        if (vacancies.Count == 0)
        {
            return [];
        }

        // One statement for the whole batch: the columns are passed as arrays and unnest() turns them back
        // into rows. EF Core has no API for ON CONFLICT, so this is parameterized SQL through EF:
        // every {value} below becomes a parameter, never part of the SQL text.
        var sources = vacancies.Select(v => v.Source).ToArray();
        var externalIds = vacancies.Select(v => v.ExternalId).ToArray();
        var urls = vacancies.Select(v => v.Url.AbsoluteUri).ToArray();
        var titles = vacancies.Select(v => v.Title).ToArray();
        var companies = vacancies.Select(v => v.Company).ToArray();
        var locations = vacancies.Select(v => v.Location).ToArray();
        var salaries = vacancies.Select(v => v.Salary).ToArray();
        var descriptions = vacancies.Select(v => v.Description).ToArray();

        // Npgsql writes timestamptz only from UTC values; the instant stays the same.
        var publishedAt = vacancies.Select(v => v.PublishedAt.ToUniversalTime()).ToArray();

        // The ids of the new vacancies are needed for the messages, so these are two statements in one transaction.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Sorted by the key: collectors that save the same vacancies in a different order would wait for each other forever.
        // RETURNING gives only the inserted rows, not those skipped as duplicates. "Value" is the column name EF expects.
        var added = await db.Database.SqlQuery<long>(
            $"""
            INSERT INTO vacancies (source, external_id, url, title, company, location, salary, description, published_at)
            SELECT * FROM unnest(
                {sources}::text[], {externalIds}::text[], {urls}::text[], {titles}::text[],
                {companies}::text[], {locations}::text[], {salaries}::text[], {descriptions}::text[],
                {publishedAt}::timestamptz[])
            ORDER BY 1, 2
            ON CONFLICT (source, external_id) DO NOTHING
            RETURNING id AS "Value"
            """)
            .ToListAsync(ct);

        await Outbox.AddAsync(db, added.Select(id => new VacancyCollected(id)).ToArray(), ct);
        await transaction.CommitAsync(ct);
        return added;
    }
}
