using System.Net;
using System.Net.Http.Json;
using VacancyRadar.Api.Features.Vacancies.GetVacancy;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class GetVacancyTests(PostgresFixture database) : IAsyncLifetime
{
    private readonly ApiFactory _api = new(database.ConnectionString);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Existing_vacancy_is_returned_with_its_description()
    {
        var vacancy = TestVacancies.Create("42");
        await _api.SeedAsync(vacancy);

        var details = await _api.CreateClient().GetFromJsonAsync<VacancyDetails>("/vacancies/1", Ct);

        Assert.NotNull(details);
        Assert.Equal(1, details.Id);
        Assert.Equal(vacancy.Source, details.Source);
        Assert.Equal(vacancy.Title, details.Title);
        Assert.Equal(vacancy.Company, details.Company);
        Assert.Equal(vacancy.Location, details.Location);
        Assert.Equal(vacancy.Salary, details.Salary);
        Assert.Equal(vacancy.Url.AbsoluteUri, details.Url);
        Assert.Equal(vacancy.Description, details.Description);
        Assert.Equal(vacancy.PublishedAt, details.PublishedAt);
        Assert.InRange(details.CollectedAt, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(5));
    }

    [Fact]
    public async Task Unknown_id_returns_404_problem_details()
    {
        await _api.SeedAsync(TestVacancies.Create("42"));

        var response = await _api.CreateClient().GetAsync("/vacancies/999", Ct);

        AssertProblem(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Non_numeric_id_returns_400_problem_details()
    {
        var response = await _api.CreateClient().GetAsync("/vacancies/abc", Ct);

        AssertProblem(response, HttpStatusCode.BadRequest);
    }
}
