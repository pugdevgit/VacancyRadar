using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>Deleting old vacancies in a real PostgreSQL (TZ §6): scores go with them, applications keep them.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class VacancyCleanerTests(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Limit = TestVacancies.BaseTime;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Only_vacancies_published_before_the_limit_are_deleted()
    {
        await SaveAsync(
            TestVacancies.Create("old", Limit.AddSeconds(-1)),
            TestVacancies.Create("exact", Limit),
            TestVacancies.Create("new", Limit.AddDays(1)));

        // The same instant with another offset: the time zone of the caller does not matter.
        var deleted = await DeleteAsync(Limit.ToOffset(TimeSpan.FromHours(2)));

        Assert.Equal(1, deleted);
        Assert.Equal(["exact", "new"], await ReadExternalIdsAsync());
    }

    [Fact]
    public async Task Scores_are_deleted_with_their_vacancy()
    {
        await SaveAsync(TestVacancies.Create("old", Limit.AddDays(-1)), TestVacancies.Create("new", Limit));
        await ExecuteAsync(
            """
            INSERT INTO tenants (email) VALUES ('user@example.test');
            INSERT INTO matches (tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at)
            SELECT 1, id, 10, true, '[]', '[]', now() FROM vacancies;
            """);

        await DeleteAsync(Limit);

        await using var db = CreateContext();
        Assert.Equal((await db.Vacancies.SingleAsync(Ct)).Id, (await db.Matches.SingleAsync(Ct)).VacancyId);
    }

    /// <summary>Both users have a score for each vacancy, but only the second one has applied.</summary>
    [Fact]
    public async Task Vacancy_with_an_application_of_any_user_stays_with_its_scores()
    {
        await SaveAsync(TestVacancies.Create("applied", Limit.AddDays(-2)), TestVacancies.Create("old", Limit.AddDays(-1)));
        await ExecuteAsync(
            """
            INSERT INTO tenants (email) VALUES ('first@example.test'), ('second@example.test');
            INSERT INTO matches (tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at)
            SELECT t.id, v.id, 10, true, '[]', '[]', now() FROM vacancies v, tenants t;
            INSERT INTO applications (tenant_id, vacancy_id, status) SELECT 2, id, 'rejected' FROM vacancies WHERE external_id = 'applied';
            """);

        var deleted = await DeleteAsync(Limit);

        Assert.Equal(1, deleted);
        Assert.Equal(["applied"], await ReadExternalIdsAsync());
        await using var db = CreateContext();
        Assert.Equal(2, await db.Matches.CountAsync(Ct));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)] // the last part is full, so one more look finds nothing
    [InlineData(5)]
    public async Task All_parts_are_deleted(int count)
    {
        // One hour apart, all before the limit.
        await SaveAsync(Enumerable.Range(1, count).Select(i => TestVacancies.Create($"{i}", Limit.AddHours(-i))).ToArray());

        var deleted = await DeleteAsync(Limit, batchSize: 2);

        Assert.Equal(count, deleted);
        Assert.Empty(await ReadExternalIdsAsync());
    }

    /// <summary>Without SKIP LOCKED the cleanup would wait for the other transaction, and then fail because of its application.</summary>
    [Fact]
    public async Task Vacancy_that_gets_an_application_right_now_is_left_out()
    {
        await SaveAsync(TestVacancies.Create("busy", Limit.AddDays(-2)), TestVacancies.Create("old", Limit.AddDays(-1)));
        await using var other = CreateContext();
        await using var transaction = await other.Database.BeginTransactionAsync(Ct);
        await other.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO tenants (email) VALUES ('user@example.test');
            INSERT INTO applications (tenant_id, vacancy_id, status) SELECT 1, id, 'saved' FROM vacancies WHERE external_id = 'busy';
            """,
            Ct);

        var deleted = await DeleteAsync(Limit).WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await transaction.CommitAsync(Ct);

        Assert.Equal(1, deleted);
        Assert.Equal(["busy"], await ReadExternalIdsAsync());
    }

    private async Task<int> DeleteAsync(DateTimeOffset publishedBefore, int batchSize = 1000)
    {
        await using var db = CreateContext();
        return await new VacancyCleaner(db) { BatchSize = batchSize }.DeleteOldAsync(publishedBefore, Ct);
    }

    private async Task SaveAsync(params Vacancy[] vacancies)
    {
        await using var db = CreateContext();
        await new VacancyRepository(db).AddNewAsync(vacancies, Ct);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var db = CreateContext();
        await db.Database.ExecuteSqlRawAsync(sql, Ct);
    }

    private async Task<List<string>> ReadExternalIdsAsync()
    {
        await using var db = CreateContext();
        return await db.Vacancies.Select(v => v.ExternalId).Order().ToListAsync(Ct);
    }

    private VacancyRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);
}
