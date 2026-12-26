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
    [InlineData("postgresql", "title", "text")] // case does not matter, both fields are searched
    [InlineData("docker  POSTGRESQL", "text")] // all words, in any order
    [InlineData("досвід", "ukrainian")]
    [InlineData("java", "java")] // not JavaScript
    [InlineData("c#", "sharp", "path")]
    [InlineData("C++", "plus")]
    [InlineData("C SQL", "c")] // not C# or C++
    [InlineData(".net", "path", "asp")] // also in ASP.NET, but not .NETWORK
    [InlineData("kubernetes", "path")] // a slash separates words
    [InlineData("nothing")]
    [InlineData("++")] // there is no word to search for
    [InlineData("java & !docker | '(", "java")] // signs are not commands
    public async Task Search_finds_vacancies_with_all_words(string search, params string[] expected)
    {
        await SeedTextsAsync(
            ("title", "PostgreSQL Developer", "Text"), ("text", "Developer", "We use PostgreSQL and Docker"),
            ("ukrainian", "Розробник", "Досвід від 3 років"), ("other", "Developer", "Docker"),
            ("java", "Java Developer", "Docker"), ("script", "Developer", "JavaScript"), ("sharp", "Developer (C#)", "Text"),
            ("path", "Developer", "C#/.NET8, Docker/Kubernetes"), ("plus", "Developer", "C++"), ("c", "Developer", "C, SQL"),
            ("asp", "Developer", "ASP.NET"), ("network", "Developer", ".NETWORK"));

        Assert.Equal(expected.Order(), (await SearchAsync(search)).Order());
    }

    [Fact]
    public async Task Search_works_together_with_source_order_and_limit()
    {
        await _api.SeedAsync(TestVacancies.Many(4)
            .Append(TestVacancies.Create("9", TestVacancies.BaseTime.AddDays(9)) with { Source = VacancySources.Dou }).ToArray());

        var response = await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>(
            "/vacancies?search=fictional&source=djinni&limit=2", Ct);

        Assert.Equal(["Fictional .NET Developer 4", "Fictional .NET Developer 3"], response!.Items.Select(v => v.Title));
    }

    /// <summary>The newest vacancies are looked through first; the others are found with the index of words.</summary>
    [Fact]
    public async Task Search_finds_vacancies_that_are_not_among_the_newest()
    {
        await _api.SeedAsync(TestVacancies.Many(ListVacanciesEndpoint.NewestToTry + 3)
            .Select((v, i) => i is 0 or 1 or 9 or 2001 ? v with { Description = "Prolog", Source = i == 1 ? VacancySources.Dou : v.Source } : v)
            .ToArray());

        var pages = await ReadPagesAsync("search=prolog&source=djinni&limit=2");

        Assert.Equal(["2002", "10", "1"], pages.SelectMany(p => p).Select(v => v.Title.Split(' ')[^1]));
    }

    /// <summary>Equal dates are the hard case: only the id tells the vacancies apart.</summary>
    [Theory]
    [InlineData(5, 2, 3)]
    [InlineData(4, 2, 2)] // the last page is full
    [InlineData(2, 2, 1)]
    public async Task Pages_show_every_vacancy_once(int vacancies, int limit, int expectedPages)
    {
        await _api.SeedAsync(Enumerable.Range(1, vacancies).Select(i => TestVacancies.Create($"{i}")).ToArray());

        var pages = await ReadPagesAsync($"limit={limit}");

        Assert.Equal(expectedPages, pages.Count);
        Assert.Equal(Enumerable.Range(1, vacancies).Reverse().Select(i => (long)i), pages.SelectMany(p => p).Select(v => v.Id));
    }

    /// <summary>The order is by date, not by id: a vacancy may be collected later than a newer one.</summary>
    [Fact]
    public async Task Pages_follow_the_dates()
    {
        int[] hours = [3, 6, 1, 5, 2, 4];
        await _api.SeedAsync(hours.Select((h, i) => TestVacancies.Create($"{i + 1}", TestVacancies.BaseTime.AddHours(h))).ToArray());

        var pages = await ReadPagesAsync("limit=2");

        Assert.Equal([2, 4, 6, 1, 5, 3], pages.SelectMany(p => p).Select(v => v.Id));
    }

    [Fact]
    public async Task New_vacancy_does_not_move_the_next_page()
    {
        await _api.SeedAsync(TestVacancies.Many(4));
        var first = await GetAsync("limit=2");
        await _api.SeedAsync(TestVacancies.Create("new", TestVacancies.BaseTime.AddDays(9)));

        var second = await GetAsync($"limit=2&after={first.Next}");

        Assert.Equal(["Fictional .NET Developer 2", "Fictional .NET Developer 1"], second.Items.Select(v => v.Title));
    }

    [Fact]
    public async Task Pages_keep_the_source_and_the_search()
    {
        await _api.SeedAsync(
            TestVacancies.Create("1") with { Title = "Wanted 1" },
            TestVacancies.Create("2") with { Title = "Wanted 2", Source = VacancySources.Dou },
            TestVacancies.Create("3"),
            TestVacancies.Create("4") with { Title = "Wanted 4" });

        var pages = await ReadPagesAsync("limit=1&source=djinni&search=wanted");

        Assert.Equal(["Wanted 4", "Wanted 1"], pages.Select(p => Assert.Single(p).Title));
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("limit=abc")]
    [InlineData("source=unknown")]
    [InlineData("search=")]
    [InlineData("search=%20C%20")]
    [InlineData("after=1")] // there is no such vacancy
    [InlineData("after=abc")]
    public async Task Invalid_parameters_return_400_problem_details(string query)
    {
        var response = await _api.CreateClient().GetAsync($"/vacancies?{query}", Ct);

        AssertProblem(response, HttpStatusCode.BadRequest);
    }

    private async Task<ListVacanciesResponse> GetAsync(string query) =>
        (await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>($"/vacancies?{query}", Ct))!;

    private async Task<List<IReadOnlyList<VacancySummary>>> ReadPagesAsync(string query)
    {
        var pages = new List<IReadOnlyList<VacancySummary>>();
        for (var page = await GetAsync(query); ; page = await GetAsync($"{query}&after={page.Next}"))
        {
            pages.Add(page.Items);
            Assert.True(pages.Count < 10, "The pages do not end.");
            if (page.Next is null)
            {
                return pages;
            }
        }
    }

    /// <summary>The company carries the name of the vacancy, because it is not searched.</summary>
    private Task SeedTextsAsync(params (string Name, string Title, string Text)[] vacancies) =>
        _api.SeedAsync(vacancies.Select(v =>
            TestVacancies.Create(v.Name) with { Company = v.Name, Title = v.Title, Description = v.Text }).ToArray());

    private async Task<IEnumerable<string?>> SearchAsync(string search) =>
        (await _api.CreateClient().GetFromJsonAsync<ListVacanciesResponse>(
            $"/vacancies?search={Uri.EscapeDataString(search)}", Ct))!.Items.Select(v => v.Company);
}
