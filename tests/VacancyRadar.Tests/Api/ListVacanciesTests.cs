using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VacancyRadar.Api.Features.Vacancies.ListVacancies;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class ListVacanciesTests(PostgresFixture database) : IAsyncLifetime
{
    private readonly ApiFactory _api = new(database.ConnectionString);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Empty_database_returns_an_empty_list()
    {
        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>("/vacancies", Ct);

        Assert.Empty(response!.Items);
    }

    [Fact]
    public async Task Newest_vacancies_come_first()
    {
        await _api.SeedAsync(
            TestVacancies.Create("old", TestVacancies.BaseTime),
            TestVacancies.Create("newest", TestVacancies.BaseTime.AddDays(2)),
            TestVacancies.Create("middle", TestVacancies.BaseTime.AddDays(1)));

        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>("/vacancies", Ct);

        Assert.Equal(
            ["Fictional .NET Developer newest", "Fictional .NET Developer middle", "Fictional .NET Developer old"],
            response!.Items.Select(v => v.Title));
    }

    [Fact]
    public async Task List_items_carry_the_stored_fields_but_not_the_description()
    {
        var vacancy = TestVacancies.Create("42");
        await _api.SeedAsync(vacancy);

        using var json = JsonDocument.Parse(await _api.CreateClient().GetStringAsync("/vacancies", Ct));
        var item = json.RootElement.GetProperty("items").EnumerateArray().Single();

        Assert.Equal(1, item.GetProperty("id").GetInt64());
        Assert.Equal("djinni", item.GetProperty("source").GetString());
        Assert.Equal(vacancy.Title, item.GetProperty("title").GetString());
        Assert.Equal(vacancy.Company, item.GetProperty("company").GetString());
        Assert.Equal(vacancy.Location, item.GetProperty("location").GetString());
        Assert.Equal(vacancy.Salary, item.GetProperty("salary").GetString());
        Assert.Equal(vacancy.Url.AbsoluteUri, item.GetProperty("url").GetString());
        Assert.Equal(vacancy.PublishedAt, item.GetProperty("publishedAt").GetDateTimeOffset());
        Assert.False(item.TryGetProperty("description", out _));
    }

    [Fact]
    public async Task Without_a_limit_the_default_number_of_vacancies_is_returned()
    {
        await _api.SeedAsync(TestVacancies.Many(ListVacanciesRequest.DefaultLimit + 5));

        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>("/vacancies", Ct);

        Assert.Equal(ListVacanciesRequest.DefaultLimit, response!.Items.Count);
    }

    [Fact]
    public async Task Limit_returns_that_many_newest_vacancies()
    {
        await _api.SeedAsync(TestVacancies.Many(5));

        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>("/vacancies?limit=2", Ct);

        Assert.Equal(["Fictional .NET Developer 5", "Fictional .NET Developer 4"], response!.Items.Select(v => v.Title));
    }

    /// <summary>The same number on two sites means two different vacancies.</summary>
    [Theory]
    [InlineData(VacancySources.Djinni)]
    [InlineData(VacancySources.Dou)]
    public async Task Source_filter_returns_vacancies_of_that_source_only(string source)
    {
        await _api.SeedAsync(VacancySources.All.Select(s => TestVacancies.Create("1") with { Source = s }).ToArray());

        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>($"/vacancies?source={source}", Ct);

        Assert.Equal(source, Assert.Single(response!.Items).Source);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("limit=abc")]
    [InlineData("source=unknown")]
    public async Task Invalid_parameters_return_400_problem_details(string query)
    {
        var response = await _api.CreateClient().GetAsync($"/vacancies?{query}", Ct);

        AssertProblem(response, HttpStatusCode.BadRequest);
    }
}
