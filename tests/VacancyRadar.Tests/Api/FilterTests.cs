using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using VacancyRadar.Api.Features.Filters.GetFilter;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class FilterTests(PostgresFixture database) : IAsyncLifetime
{
    private const string FullFilter =
        """
        {
          "threshold": 15,
          "keywords": { "C#": 10, ".NET": 5 },
          "stopWords": { "PHP": 20 },
          "workFormat": "remote",
          "city": "Київ",
          "englishLevel": "B2",
          "experienceYears": 3
        }
        """;

    private readonly ApiFactory _api = new(database.ConnectionString);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Without_a_saved_filter_404_is_returned()
    {
        var response = await _api.CreateClient().GetAsync("/filters", Ct);

        AssertProblem(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Saved_filter_is_returned_with_all_fields()
    {
        var response = await PutAsync(FullFilter);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var filter = await GetFilterAsync();
        Assert.Equal(new Dictionary<string, int> { ["C#"] = 10, [".NET"] = 5 }, filter.Keywords);
        Assert.Equal(new Dictionary<string, int> { ["PHP"] = 20 }, filter.StopWords);
        Assert.Equal(15, filter.Threshold);
        Assert.Equal("remote", filter.WorkFormat);
        Assert.Equal("Київ", filter.City);
        Assert.Equal("B2", filter.EnglishLevel);
        Assert.Equal(3, filter.ExperienceYears);
    }

    [Fact]
    public async Task Second_save_replaces_the_whole_filter()
    {
        await PutAsync(FullFilter);
        var first = await GetFilterAsync();

        await PutAsync("""{ "threshold": 5, "keywords": { "Go": 5 } }""");

        var second = await GetFilterAsync();
        Assert.Equal(new Dictionary<string, int> { ["Go"] = 5 }, second.Keywords);
        Assert.Empty(second.StopWords);
        Assert.Equal(5, second.Threshold);
        Assert.Null(second.WorkFormat);
        Assert.Null(second.City);
        Assert.Null(second.EnglishLevel);
        Assert.Null(second.ExperienceYears);
        Assert.True(second.UpdatedAt > first.UpdatedAt);
    }

    [Fact]
    public async Task Spaces_around_words_and_city_are_removed()
    {
        await PutAsync("""{ "threshold": 0, "keywords": { " C# ": 10 }, "city": " Lviv " }""");

        var filter = await GetFilterAsync();
        Assert.Equal(["C#"], filter.Keywords.Keys);
        Assert.Equal("Lviv", filter.City);
    }

    [Theory]
    [InlineData("""{ "keywords": { "C#": 10 } }""", "threshold")]
    [InlineData("""{ "threshold": 1, "keywords": { "C#": 0 } }""", "keywords")]
    [InlineData("""{ "threshold": 0, "stopWords": { "PHP": -5 } }""", "stopWords")]
    [InlineData("""{ "threshold": 1, "keywords": { "C#": 1001 } }""", "keywords")]
    [InlineData("""{ "threshold": 1, "keywords": { " ": 5 } }""", "keywords")]
    [InlineData("""{ "threshold": 1, "keywords": { "C\u0000": 5 } }""", "keywords")]
    [InlineData("""{ "threshold": 1, "keywords": { "C#": 5, "c# ": 5 } }""", "keywords")]
    [InlineData("""{ "threshold": 0, "workFormat": "moon" }""", "workFormat")]
    [InlineData("""{ "threshold": 0, "workFormat": "0" }""", "workFormat")]
    [InlineData("""{ "threshold": 0, "englishLevel": "B3" }""", "englishLevel")]
    [InlineData("""{ "threshold": 0, "city": " " }""", "city")]
    [InlineData("""{ "threshold": 0, "experienceYears": -1 }""", "experienceYears")]
    public async Task Invalid_filter_returns_400_that_names_the_field(string json, string field)
    {
        var response = await PutAsync(json);

        AssertProblem(response, HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("name").GetString());
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData("""{ "threshold": 7, "keywords": { "C#": 2, ".NET": 2, "PostgreSQL": 2 } }""", 6)]
    [InlineData("""{ "threshold": 1 }""", 0)]
    public async Task Threshold_that_no_vacancy_can_reach_returns_400(string json, int maxScore)
    {
        var response = await PutAsync(json);

        AssertProblem(response, HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal("threshold", error.GetProperty("name").GetString());
        Assert.Contains($"only {maxScore} points", error.GetProperty("reason").GetString());
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData("""{ "threshold": 1, "keywords": { "C#": 10.5 } }""")]
    [InlineData("""{ "threshold": 1, "keywords": { "C#": "ten" } }""")]
    [InlineData("""{ "threshold": 1,""")]
    [InlineData("")]
    public async Task Unreadable_body_returns_400(string json)
    {
        var response = await PutAsync(json);

        AssertProblem(response, HttpStatusCode.BadRequest);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Too_many_words_return_400()
    {
        var words = Enumerable.Range(1, 101).ToDictionary(i => $"word{i}", _ => 1);

        var response = await PutAsync(JsonSerializer.Serialize(new { threshold = 1, keywords = words }));

        AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Another_user_does_not_see_the_filter()
    {
        await PutAsync(FullFilter);
        await using var other = new ApiFactory(database.ConnectionString) { TenantEmail = "other@example.com" };

        var response = await other.CreateClient().GetAsync("/filters", Ct);

        AssertProblem(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an email")]
    [InlineData("User <user@example.com>")]
    public async Task Api_does_not_start_without_a_valid_email(string email)
    {
        await using var api = new ApiFactory(database.ConnectionString) { TenantEmail = email };

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("Tenant:Email", error.ToString());
    }

    private async Task<HttpResponseMessage> PutAsync(string json) =>
        await _api.CreateClient().PutAsync(
            "/filters", new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private async Task<FilterDetails> GetFilterAsync() =>
        (await _api.CreateClient().GetFromJsonAsync<FilterDetails>("/filters", Ct))!;

    private async Task AssertNothingSavedAsync()
    {
        var response = await _api.CreateClient().GetAsync("/filters", Ct);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
