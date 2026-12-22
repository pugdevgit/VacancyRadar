using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Http;
using VacancyRadar.Infrastructure.Sources;
using VacancyRadar.Infrastructure.Sources.Djinni;
using VacancyRadar.Infrastructure.Sources.Dou;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Sources;

/// <summary>
/// Tests the HTTP side of every source through the real DI registration and the real feed URLs from appsettings.json.
/// The network is replaced by a stub handler, so the tests never call the real sites.
/// </summary>
public class VacancySourcesTests
{
    private static readonly IConfiguration AppSettings = ServiceConfiguration.Load("VacancyRadar.Collector", "Production");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Every_known_source_is_registered_once()
    {
        using var provider = BuildProvider(AppSettings, new StubHandler(HttpStatusCode.OK, []));

        Assert.Equal(
            VacancySources.All.Order(), provider.GetServices<IVacancySource>().Select(s => s.Name).Order());
    }

    [Theory]
    [InlineData(VacancySources.Djinni, "https://djinni.co/jobs/rss/?primary_keyword=.NET")]
    [InlineData(VacancySources.Dou, "https://jobs.dou.ua/vacancies/feeds/?category=.NET")]
    public async Task Source_reads_its_feed_once_with_the_project_user_agent(string name, string feedUrl)
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReadFeed(name));
        using var provider = BuildProvider(AppSettings, handler);

        var vacancies = await GetSource(provider, name).FetchAsync(Ct);

        Assert.Equal(3, vacancies.Count);
        Assert.All(vacancies, v => Assert.Equal(name, v.Source));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri(feedUrl), request.RequestUri);
        Assert.Equal(HttpDefaults.UserAgent, request.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData(VacancySources.Djinni, HttpStatusCode.NotFound)]
    [InlineData(VacancySources.Djinni, HttpStatusCode.TooManyRequests)]
    [InlineData(VacancySources.Djinni, HttpStatusCode.InternalServerError)]
    [InlineData(VacancySources.Dou, HttpStatusCode.TooManyRequests)]
    public async Task Error_status_fails_the_source(string name, HttpStatusCode status)
    {
        using var provider = BuildProvider(AppSettings, new StubHandler(status, []));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => GetSource(provider, name).FetchAsync(Ct));

        Assert.Equal(status, error.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/jobs/rss/")]
    [InlineData("http://example.test/jobs/rss/")]
    public void Feed_url_must_be_an_absolute_https_url(string? feedUrl)
    {
        var settings = new Dictionary<string, string?>();
        if (feedUrl is not null)
        {
            settings["Sources:Djinni:FeedUrl"] = feedUrl;
            settings["Sources:Dou:FeedUrl"] = feedUrl;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var provider = BuildProvider(configuration, new StubHandler(HttpStatusCode.OK, []));

        AssertRejected<DjinniOptions>(provider, "Sources:Djinni:FeedUrl");
        AssertRejected<DouOptions>(provider, "Sources:Dou:FeedUrl");
    }

    private static void AssertRejected<TOptions>(IServiceProvider provider, string setting)
        where TOptions : class
    {
        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<TOptions>>().Value);
        Assert.Contains(setting, error.Message);
    }

    private static IVacancySource GetSource(IServiceProvider provider, string name) =>
        provider.GetServices<IVacancySource>().Single(s => s.Name == name);

    private static byte[] ReadFeed(string name)
    {
        using var content = new MemoryStream();
        using var feed = FictionalFeed.Open(name);
        feed.CopyTo(content);
        return content.ToArray();
    }

    private static ServiceProvider BuildProvider(IConfiguration configuration, StubHandler handler)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddVacancySources(configuration);
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => handler));
        return services.BuildServiceProvider();
    }

    private sealed class StubHandler(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }
}
