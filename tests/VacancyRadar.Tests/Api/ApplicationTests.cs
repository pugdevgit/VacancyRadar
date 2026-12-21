using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using VacancyRadar.Api.Features.Applications.ListApplications;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class ApplicationTests(PostgresFixture database) : IAsyncLifetime
{
    private readonly ApiFactory _api = new(database.ConnectionString);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Every test starts with three vacancies, their ids are 1, 2 and 3.</summary>
    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await _api.SeedAsync(TestVacancies.Many(3));
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Without_applications_the_list_is_empty()
    {
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task Saved_application_is_listed_with_its_vacancy()
    {
        var response = await PutAsync(2, """{ "status": "applied", "note": "Wrote to Anna.\nWaiting." }""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var item = Assert.Single(await ListAsync());
        var vacancy = TestVacancies.Many(3)[1];
        Assert.Equal(2, item.VacancyId);
        Assert.Equal(vacancy.Title, item.Title);
        Assert.Equal(vacancy.Company, item.Company);
        Assert.Equal(vacancy.Url.AbsoluteUri, item.Url);
        Assert.Equal("applied", item.Status);
        Assert.Equal("Wrote to Anna.\nWaiting.", item.Note);
        Assert.Equal(item.CreatedAt, item.UpdatedAt);
    }

    [Fact]
    public async Task Second_save_replaces_the_status_and_the_note()
    {
        await PutAsync(1, """{ "status": "applied", "note": "Wrote to Anna." }""");
        var first = Assert.Single(await ListAsync());

        await PutAsync(1, """{ "status": "interview" }""");

        var second = Assert.Single(await ListAsync());
        Assert.Equal("interview", second.Status);
        Assert.Null(second.Note);
        Assert.Equal(first.CreatedAt, second.CreatedAt);
        Assert.True(second.UpdatedAt > first.UpdatedAt);
    }

    [Theory]
    [InlineData("""{ "status": "applied", "note": "Wrote to Anna." }""")]
    [InlineData("""{ "status": "applied" }""")]
    public async Task Repeated_request_changes_nothing(string json)
    {
        await PutAsync(1, json);
        var first = Assert.Single(await ListAsync());

        await PutAsync(1, json);

        Assert.Equal(first, Assert.Single(await ListAsync()));
    }

    [Fact]
    public async Task Changing_only_the_note_updates_the_time()
    {
        await PutAsync(1, """{ "status": "applied" }""");
        var first = Assert.Single(await ListAsync());

        await PutAsync(1, """{ "status": "applied", "note": "Wrote to Anna." }""");

        Assert.True(Assert.Single(await ListAsync()).UpdatedAt > first.UpdatedAt);
    }

    [Theory]
    [InlineData("saved")]
    [InlineData("applied")]
    [InlineData("interview")]
    [InlineData("offer")]
    [InlineData("rejected")]
    public async Task Every_status_can_follow_a_rejection(string status)
    {
        await PutAsync(1, """{ "status": "rejected" }""");

        var response = await PutAsync(1, $$"""{ "status": "{{status}}" }""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(status, Assert.Single(await ListAsync()).Status);
    }

    [Theory]
    [InlineData(" Wrote to Anna. ", "Wrote to Anna.")]
    [InlineData("  ", null)]
    public async Task Spaces_around_the_note_are_removed(string note, string? expected)
    {
        await PutAsync(1, JsonSerializer.Serialize(new { status = "applied", note }));

        Assert.Equal(expected, Assert.Single(await ListAsync()).Note);
    }

    [Fact]
    public async Task Last_changed_applications_come_first()
    {
        await PutAsync(1, """{ "status": "saved" }""");
        await PutAsync(2, """{ "status": "saved" }""");
        await PutAsync(3, """{ "status": "saved" }""");

        await PutAsync(2, """{ "status": "applied" }""");

        Assert.Equal([2, 3, 1], (await ListAsync()).Select(a => a.VacancyId));
    }

    [Fact]
    public async Task Status_filter_returns_applications_with_that_status()
    {
        await PutAsync(1, """{ "status": "saved" }""");
        await PutAsync(2, """{ "status": "applied" }""");

        Assert.Equal([2], (await ListAsync("?status=applied")).Select(a => a.VacancyId));
        Assert.Empty(await ListAsync("?status=offer"));
    }

    [Fact]
    public async Task Unknown_status_in_the_filter_returns_400()
    {
        var response = await _api.CreateClient().GetAsync("/applications?status=unknown", Ct);

        AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_vacancy_returns_404()
    {
        var response = await PutAsync(999, """{ "status": "saved" }""");

        AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Empty(await ListAsync());
    }

    [Theory]
    [InlineData("""{ "note": "No status." }""", "status")]
    [InlineData("""{ "status": "ghosted" }""", "status")]
    [InlineData("""{ "status": "Applied" }""", "status")]
    [InlineData("""{ "status": "applied", "note": "a\u0000b" }""", "note")]
    public async Task Invalid_application_returns_400_that_names_the_field(string json, string field)
    {
        var response = await PutAsync(1, json);

        await AssertInvalidAsync(response, field);
    }

    [Fact]
    public async Task Note_can_have_2000_characters_but_not_more()
    {
        var longest = await PutAsync(1, JsonSerializer.Serialize(new { status = "saved", note = new string('a', 2000) }));
        Assert.Equal(HttpStatusCode.NoContent, longest.StatusCode);
        await database.ResetAsync();

        var tooLong = await PutAsync(1, JsonSerializer.Serialize(new { status = "saved", note = new string('a', 2001) }));

        await AssertInvalidAsync(tooLong, "note");
    }

    [Theory]
    [InlineData("1", """{ "status": """)]
    [InlineData("1", "")]
    [InlineData("abc", """{ "status": "saved" }""")]
    public async Task Unreadable_request_returns_400(string vacancyId, string json)
    {
        var response = await PutAsync(vacancyId, json);

        AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task Vacancy_is_taken_from_the_address_not_from_the_body()
    {
        await PutAsync(1, """{ "vacancyId": 2, "status": "saved" }""");

        Assert.Equal([1], (await ListAsync()).Select(a => a.VacancyId));
    }

    [Fact]
    public async Task Users_track_the_same_vacancy_separately()
    {
        await using var other = new ApiFactory(database.ConnectionString) { TenantEmail = "other@example.com" };
        await PutAsync(1, """{ "status": "applied", "note": "Mine." }""");
        Assert.Empty(await ListAsync(api: other));

        await PutAsync("1", """{ "status": "saved" }""", other);

        Assert.Equal("Mine.", Assert.Single(await ListAsync()).Note);
        Assert.Equal("saved", Assert.Single(await ListAsync(api: other)).Status);
    }

    private Task<HttpResponseMessage> PutAsync(long vacancyId, string json) => PutAsync(vacancyId.ToString(), json);

    private Task<HttpResponseMessage> PutAsync(string vacancyId, string json, ApiFactory? api = null) =>
        (api ?? _api).CreateClient().PutAsync(
            $"/applications/{vacancyId}", new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private async Task<IReadOnlyList<ApplicationSummary>> ListAsync(string query = "", ApiFactory? api = null) =>
        (await (api ?? _api).CreateClient().GetFromJsonAsync<ListApplicationsResponse>($"/applications{query}", Ct))!.Items;

    private async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        AssertProblem(response, HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("name").GetString());
        Assert.Empty(await ListAsync());
    }
}
