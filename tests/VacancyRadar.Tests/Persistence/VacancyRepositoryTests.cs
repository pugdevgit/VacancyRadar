using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>
/// Saving vacancies in a real PostgreSQL (TZ §10): duplicates are dropped by the unique key of the table,
/// so a fake or in-memory database would prove nothing here.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class VacancyRepositoryTests(PostgresFixture database) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task New_vacancy_is_stored_with_all_fields()
    {
        // Quotes in the text: values are parameters, never part of the SQL.
        var vacancy = TestVacancies.Create("1") with { Title = "O'Example \"C#\" Developer'); --" };

        var inserted = await SaveAsync(vacancy);

        var stored = Assert.Single(await ReadAllAsync());
        Assert.Equal([stored.Id], inserted);
        Assert.Equal(vacancy, ToVacancy(stored));
        Assert.NotEqual(default, stored.CollectedAt);
    }

    [Fact]
    public async Task Missing_company_location_and_salary_are_stored_as_null()
    {
        await SaveAsync(TestVacancies.Create("1") with { Company = null, Location = null, Salary = null });

        var stored = Assert.Single(await ReadAllAsync());
        Assert.Null(stored.Company);
        Assert.Null(stored.Location);
        Assert.Null(stored.Salary);
    }

    [Fact]
    public async Task Saving_the_same_vacancies_again_inserts_nothing()
    {
        var feed = TestVacancies.Many(3);
        await SaveAsync(feed);

        var insertedAgain = await SaveAsync(feed);

        Assert.Empty(insertedAgain);
        Assert.Equal(["1", "2", "3"], await ReadExternalIdsAsync());
    }

    [Fact]
    public async Task Only_new_vacancies_of_a_mixed_batch_are_inserted()
    {
        await SaveAsync(TestVacancies.Many(2));

        var inserted = await SaveAsync(TestVacancies.Many(5));

        // The ids of the new rows only: the matcher is told about these.
        Assert.Equal((await ReadAllAsync()).Where(v => v.ExternalId is "3" or "4" or "5").Select(v => v.Id), inserted.Order());
        Assert.Equal(["1", "2", "3", "4", "5"], await ReadExternalIdsAsync());
    }

    [Fact]
    public async Task Duplicate_inside_one_batch_is_inserted_once()
    {
        var inserted = await SaveAsync(
            TestVacancies.Create("1"), TestVacancies.Create("2"), TestVacancies.Create("1"));

        Assert.Equal(2, inserted.Count);
        Assert.Equal(["1", "2"], await ReadExternalIdsAsync());
    }

    /// <summary>The current rule is DO NOTHING: later edits on the site are not picked up.</summary>
    [Fact]
    public async Task Changed_vacancy_keeps_its_first_version()
    {
        var first = TestVacancies.Create("1");
        await SaveAsync(first);

        var inserted = await SaveAsync(first with { Title = "Changed title", Description = "Changed description." });

        Assert.Empty(inserted);
        Assert.Equal(first, ToVacancy(Assert.Single(await ReadAllAsync())));
    }

    [Fact]
    public async Task Published_date_with_an_offset_is_stored_as_the_same_instant()
    {
        var kyivTime = new DateTimeOffset(2026, 12, 18, 14, 30, 0, TimeSpan.FromHours(2));

        await SaveAsync(TestVacancies.Create("1", kyivTime));

        var stored = Assert.Single(await ReadAllAsync());
        Assert.Equal(new DateTime(2026, 12, 18, 12, 30, 0, DateTimeKind.Utc), stored.PublishedAt.UtcDateTime);
    }

    /// <summary>A check in the code, "is it stored already?", would let several of them through.</summary>
    [Fact]
    public async Task Vacancy_saved_by_many_threads_at_once_is_stored_once()
    {
        var results = await SaveAtOnceAsync(Enumerable.Repeat(new[] { TestVacancies.Create("1") }, 20));

        var stored = Assert.Single(await ReadAllAsync());
        // Only one of them is told that the vacancy is new, so there is one message for the matcher.
        Assert.Equal([stored.Id], results.SelectMany(ids => ids));
        Assert.Equal(1, await CountMessagesAsync());
    }

    /// <summary>
    /// Each one waits for a vacancy that the other has just inserted. PostgreSQL ends such a deadlock with an error
    /// for one of them.
    /// </summary>
    [Fact]
    public async Task Same_vacancies_in_opposite_order_are_saved_without_a_deadlock()
    {
        var vacancies = TestVacancies.Many(1000);

        var results = await SaveAtOnceAsync([vacancies, vacancies.Reverse().ToArray(), vacancies, vacancies.Reverse().ToArray()]);

        Assert.Equal((await ReadAllAsync()).Select(v => v.Id), results.SelectMany(ids => ids).Order());
        Assert.Equal(vacancies.Length, await CountMessagesAsync());
    }

    /// <summary>Every batch has its own connection, which is opened before, so that all of them really start together.</summary>
    private async Task<IReadOnlyList<long>[]> SaveAtOnceAsync(IEnumerable<Vacancy[]> batches)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new List<Task>();
        var saving = batches.Select(batch =>
        {
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ready.Add(opened.Task);
            return Task.Run(
                async () =>
                {
                    await using var db = CreateContext();
                    await db.Database.OpenConnectionAsync(Ct);
                    opened.SetResult();
                    await start.Task;
                    return await new VacancyRepository(db).AddNewAsync(batch, Ct);
                },
                Ct);
        }).ToArray();

        await Task.WhenAll(ready).WaitAsync(TimeSpan.FromSeconds(20), Ct);
        start.SetResult();
        return await Task.WhenAll(saving);
    }

    private async Task<int> CountMessagesAsync()
    {
        await using var db = CreateContext();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM outbox").SingleAsync(Ct);
    }

    private async Task<IReadOnlyList<long>> SaveAsync(params Vacancy[] vacancies)
    {
        await using var db = CreateContext();
        return await new VacancyRepository(db).AddNewAsync(vacancies, Ct);
    }

    private async Task<List<VacancyEntity>> ReadAllAsync()
    {
        await using var db = CreateContext();
        return await db.Vacancies.AsNoTracking().OrderBy(v => v.Id).ToListAsync(Ct);
    }

    private async Task<IEnumerable<string>> ReadExternalIdsAsync() =>
        (await ReadAllAsync()).Select(v => v.ExternalId).Order();

    private VacancyRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static Vacancy ToVacancy(VacancyEntity row) => new(
        row.Source, row.ExternalId, new Uri(row.Url), row.Title, row.Company, row.Location, row.Salary,
        row.Description, row.PublishedAt);
}
