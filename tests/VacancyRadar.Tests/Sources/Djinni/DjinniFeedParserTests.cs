using System.Xml;
using Microsoft.Extensions.Logging.Abstractions;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Sources.Djinni;

namespace VacancyRadar.Tests.Sources.Djinni;

public class DjinniFeedParserTests
{
    private readonly DjinniFeedParser _parser = new(NullLogger<DjinniFeedParser>.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fictional_feed_keeps_valid_items_and_skips_broken_ones()
    {
        await using var feed = FictionalFeed.Open(VacancySources.Djinni);

        var vacancies = await _parser.ParseAsync(feed, Ct);

        Assert.Equal(new[] { "100001", "100002", "100003" }, vacancies.Select(v => v.ExternalId));
    }

    [Fact]
    public async Task Item_fields_are_mapped_to_the_common_model()
    {
        await using var feed = FictionalFeed.Open(VacancySources.Djinni);

        var vacancy = (await _parser.ParseAsync(feed, Ct))[0];

        var expected = new Vacancy(
            Source: VacancySources.Djinni,
            ExternalId: "100001",
            Url: new Uri("https://djinni.co/jobs/100001-middle-net-developer/"),
            Title: "Middle .NET Developer at Contoso",
            Company: null,
            Location: null,
            Salary: null,
            Description: "Contoso builds logistics software.\nWe use C# and PostgreSQL.",
            PublishedAt: new DateTimeOffset(2026, 12, 18, 16, 10, 26, TimeSpan.FromHours(2)));
        Assert.Equal(expected, vacancy);
    }

    [Fact]
    public async Task Html_description_becomes_plain_text_without_scripts()
    {
        await using var feed = FictionalFeed.Open(VacancySources.Djinni);

        var vacancy = (await _parser.ParseAsync(feed, Ct))[1];

        Assert.Equal("Requirements\n- C# & .NET 10\n- SQL\nRemote <3 days a week\nKyiv office", vacancy.Description);
    }

    [Fact]
    public async Task Gmt_date_and_link_without_slug_are_accepted()
    {
        await using var feed = FictionalFeed.Open(VacancySources.Djinni);

        var vacancy = (await _parser.ParseAsync(feed, Ct))[2];

        Assert.Equal("100003", vacancy.ExternalId);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.Zero), vacancy.PublishedAt);
    }

    [Theory]
    [InlineData("https://djinni.co/jobs/123456-senior-net-engineer/", "123456")]
    [InlineData("https://djinni.co/jobs/123456/", "123456")]
    [InlineData("https://djinni.co/jobs/123456", "123456")]
    [InlineData("https://djinni.co/jobs/123456-net-developer/?utm_source=rss", "123456")]
    [InlineData("http://djinni.co/jobs/7-short/", "7")]
    public async Task External_id_is_the_number_from_the_link(string link, string expectedId)
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(link: link)), Ct);

        Assert.Equal(expectedId, Assert.Single(vacancies).ExternalId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://djinni.co/jobs/abc-net-developer/")]
    [InlineData("https://djinni.co/jobs/123456abc/")]
    [InlineData("https://djinni.co/company/123456/")]
    [InlineData("/jobs/123456-relative/")]
    [InlineData("ftp://djinni.co/jobs/123456-net/")]
    public async Task Item_without_a_valid_link_is_skipped(string? link)
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(link: link)), Ct);

        Assert.Empty(vacancies);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Item_without_a_title_is_skipped(string? title)
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(title: title)), Ct);

        Assert.Empty(vacancies);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yesterday")]
    [InlineData("2026-12-18T16:10:26Z")]
    public async Task Item_without_a_valid_date_is_skipped(string? pubDate)
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(pubDate: pubDate)), Ct);

        Assert.Empty(vacancies);
    }

    [Fact]
    public async Task Missing_description_becomes_empty_text()
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(FictionalFeed.Item(description: null)), Ct);

        Assert.Equal(string.Empty, Assert.Single(vacancies).Description);
    }

    [Fact]
    public async Task Feed_without_items_gives_an_empty_list()
    {
        var vacancies = await _parser.ParseAsync(FictionalFeed.With(), Ct);

        Assert.Empty(vacancies);
    }

    [Theory]
    [InlineData("<html><body><p>Not a feed</p></body></html>")]
    [InlineData("<rss version=\"2.0\"></rss>")]
    public async Task Document_that_is_not_an_rss_feed_fails_as_a_whole(string xml)
    {
        await Assert.ThrowsAsync<FormatException>(() => _parser.ParseAsync(FictionalFeed.FromText(xml), Ct));
    }

    [Theory]
    // XXE: an external entity that would read a local file.
    [InlineData("""<?xml version="1.0"?><!DOCTYPE rss [<!ENTITY x SYSTEM "file:///etc/passwd">]><rss version="2.0"><channel><item><title>&x;</title></item></channel></rss>""")]
    // Entity expansion: an internal entity (the "billion laughs" attack is built from these).
    [InlineData("""<?xml version="1.0"?><!DOCTYPE rss [<!ENTITY x "boom">]><rss version="2.0"><channel><item><title>&x;</title><link>https://djinni.co/jobs/1-x/</link><pubDate>Fri, 18 Dec 2026 16:10:26 +0200</pubDate></item></channel></rss>""")]
    public async Task Feed_with_a_dtd_is_rejected(string xml)
    {
        var error = await Assert.ThrowsAsync<XmlException>(() => _parser.ParseAsync(FictionalFeed.FromText(xml), Ct));

        Assert.Contains("DTD", error.Message);
    }
}
