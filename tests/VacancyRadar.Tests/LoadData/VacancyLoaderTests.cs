using Microsoft.EntityFrameworkCore;
using Npgsql;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.LoadData;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.LoadData;

[Collection(DatabaseCollection.Name)]
public sealed class VacancyLoaderTests(PostgresFixture database) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _source = NpgsqlDataSource.Create(database.ConnectionString);

    private readonly VacancyRadarDbContext _db = new(
        new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
        await _source.DisposeAsync();
    }

    /// <summary>Both ways must give the same rows, otherwise their speed cannot be compared.</summary>
    [Theory]
    [InlineData("copy")]
    [InlineData("insert")]
    public async Task Vacancies_are_stored_as_they_were_made(string method)
    {
        var loader = new VacancyLoader(_source);
        var vacancies = VacancyGenerator.Create(300).ToArray();

        await loader.ThrowIfNotEmptyAsync(Ct);
        await (method == "copy" ? loader.CopyAsync(vacancies, Ct) : loader.InsertAsync(vacancies, Ct));
        await loader.AnalyzeAsync(Ct);

        var stored = await _db.Vacancies.AsNoTracking().OrderBy(v => v.Id).ToListAsync(Ct);
        Assert.Equal(vacancies, stored.Select(v => new Vacancy(
            v.Source, v.ExternalId, new Uri(v.Url), v.Title, v.Company, v.Location, v.Salary, v.Description, v.PublishedAt)));
        Assert.All(stored, v => Assert.Equal(v.PublishedAt.AddMinutes(15), v.CollectedAt));
    }

    [Fact]
    public async Task Stopped_load_leaves_nothing_behind()
    {
        using var stop = new CancellationTokenSource();
        var vacancies = VacancyGenerator.Create(300).Select((vacancy, i) =>
        {
            if (i == 200)
            {
                stop.Cancel();
            }

            return vacancy;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new VacancyLoader(_source).CopyAsync(vacancies, stop.Token));

        Assert.Equal(0, await _db.Vacancies.CountAsync(Ct));
    }

    /// <summary>A user is enough: such a database is not made for load tests.</summary>
    [Theory]
    [InlineData("vacancy")]
    [InlineData("user")]
    public async Task Database_with_data_is_refused(string data)
    {
        if (data == "user")
        {
            await new TenantRepository(_db).GetOrAddAsync("user@example.com", Ct);
        }
        else
        {
            await new VacancyRepository(_db).AddNewAsync(VacancyGenerator.Create(1).ToArray(), Ct);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => new VacancyLoader(_source).ThrowIfNotEmptyAsync(Ct));
    }
}
