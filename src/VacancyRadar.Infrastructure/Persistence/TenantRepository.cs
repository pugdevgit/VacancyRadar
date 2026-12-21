using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Tenants;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Stores users in PostgreSQL. The unique index on <c>lower(email)</c> decides which emails are the same.</summary>
public sealed class TenantRepository(VacancyRadarDbContext db) : ITenantRepository
{
    public async Task<long> GetOrAddAsync(string email, CancellationToken ct)
    {
        // Almost always the user exists, so look first: an INSERT would use up an id even when it adds nothing.
        if (await FindAsync(email, ct) is { } existing)
        {
            return existing;
        }

        // Two first requests may come at the same time: the second INSERT adds nothing and finds the same user.
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO tenants (email) VALUES ({email}) ON CONFLICT (lower(email)) DO NOTHING", ct);

        return await FindAsync(email, ct)
            ?? throw new InvalidOperationException("The user was deleted while being added.");
    }

    private async Task<long?> FindAsync(string email, CancellationToken ct)
    {
        // EF Core requires the column of a scalar query to be named "Value".
        var ids = await db.Database
            .SqlQuery<long>($"""SELECT id AS "Value" FROM tenants WHERE lower(email) = lower({email})""")
            .ToListAsync(ct);

        return ids.Count == 0 ? null : ids[0];
    }
}
