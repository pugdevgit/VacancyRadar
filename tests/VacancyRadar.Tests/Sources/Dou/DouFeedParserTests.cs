using Microsoft.Extensions.Logging.Abstractions;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Sources.Dou;

namespace VacancyRadar.Tests.Sources.Dou;

/// <summary>Only what is special for DOU: broken items, dates and XML are covered by the Djinni tests of the shared code.</summary>
public class DouFeedParserTests
{
    private readonly DouFeedParser _parser = new(NullLogger<DouFeedParser>.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Item_fields_are_mapped_to_the_common_model()
    {
        await using var feed = FictionalFeed.Open(VacancySources.Dou);

        var vacancy = (await _parser.ParseAsync(feed, Ct))[0];

        var expected = new Vacancy(
            Source: VacancySources.Dou,
            ExternalId: "200001",
            Url: new Uri("https://jobs.dou.ua/companies/contoso/vacancies/200001/"),
            Title: "Middle .NET Developer (C#, SQL)",
            Company: "Contoso",
            Location: "Київ, Львів, віддалено",
            Salary: "від $2000",
            Description: "Contoso builds logistics software.\n- C#",
            PublishedAt: new DateTimeOffset(2026, 12, 18, 15, 48, 51, TimeSpan.FromHours(2)));
        Assert.Equal(expected, vacancy);
    }

    [Theory]
    [InlineData("Dev в Contoso", "Dev", "Contoso", null, null)]
    [InlineData("Dev в Contoso, Київ", "Dev", "Contoso", "Київ", null)]
    [InlineData("Dev в Contoso, $3000–5000", "Dev", "Contoso", null, "$3000–5000")]
    [InlineData("Dev в Contoso, до&nbsp;$1600, за кордоном", "Dev", "Contoso", "за кордоном", "до $1600")]
    [InlineData("Dev (.Net,React) (#6092) в Contoso, Одеса", "Dev (.Net,React) (#6092)", "Contoso", "Одеса", null)]
    [InlineData("Dev в ТОВ \"КБ  \"Контосо\", Київ", "Dev", "ТОВ \"КБ \"Контосо\"", "Київ", null)]
    [InlineData("Розробник в команду в Contoso, Київ", "Розробник в команду", "Contoso", "Київ", null)]
    [InlineData("Dev, Contoso", "Dev, Contoso", null, null, null)]
    [InlineData("Dev &lt;T&gt; Q&amp;A в Contoso", "Dev <T> Q&A", "Contoso", null, null)]
    // Known limitation: the rest of a company name after a comma looks like a city.
    [InlineData("Dev в Contoso, Inc., Київ", "Dev", "Contoso", "Inc., Київ", null)]
    public async Task Title_is_split_into_fields(
        string title, string position, string? company, string? location, string? salary)
    {
        var vacancy = await ParseOneAsync(title: title);

        Assert.Equal(
            (position, company, location, salary),
            (vacancy.Title, vacancy.Company, vacancy.Location, vacancy.Salary));
    }

    [Theory]
    [InlineData("https://jobs.dou.ua/companies/contoso/vacancies/123456/?utm_source=jobsrss", "123456")]
    [InlineData("https://jobs.dou.ua/companies/42-contoso/vacancies/7", "7")]
    public async Task External_id_is_the_vacancy_number_from_the_link(string link, string expectedId)
    {
        Assert.Equal(expectedId, (await ParseOneAsync(link: link)).ExternalId);
    }

    [Theory]
    [InlineData("https://jobs.dou.ua/companies/123456/")]
    [InlineData("https://jobs.dou.ua/companies/contoso/vacancies/")]
    [InlineData("https://jobs.dou.ua/companies/contoso/vacancies/12abc/")]
    [InlineData("https://jobs.dou.ua/vacancies/123456/")]
    public async Task Link_to_another_page_is_skipped(string link)
    {
        Assert.Empty(await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(link: link)), Ct));
    }

    /// <summary>On DOU the format and the city are only in the title, and the scoring rules must still see them.</summary>
    [Fact]
    public async Task Format_and_city_from_the_title_reach_the_scoring_rules()
    {
        var vacancy = await ParseOneAsync(title: "Dev в Contoso, Львів, віддалено");

        Assert.Equal([WorkFormat.Remote], WorkFormatDetector.Detect(vacancy.Location!));
        Assert.Equal(["Lviv"], CityDetector.Detect(vacancy.Location!));
    }

    private async Task<Vacancy> ParseOneAsync(
        string link = "https://jobs.dou.ua/companies/contoso/vacancies/123456/", string title = "Dev в Contoso")
    {
        return Assert.Single(await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(link, title)), Ct));
    }
}
