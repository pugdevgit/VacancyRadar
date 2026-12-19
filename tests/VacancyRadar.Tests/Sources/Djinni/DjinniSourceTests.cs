using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Http;
using VacancyRadar.Infrastructure.Sources;
using VacancyRadar.Infrastructure.Sources.Djinni;

namespace VacancyRadar.Tests.Sources.Djinni;

/// <summary>
/// Tests the HTTP side through the real DI registration. The network is replaced by a stub handler,
/// so the tests never call the real site.
/// </summary>
public class DjinniSourceTests
{
    private const string FeedUrl = "https://djinni.co/jobs/rss/?primary_keyword=.NET";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Source_is_registered_and_reads_the_configured_feed()
    {
        var handler = new StubHandler(HttpStatusCode.OK, File.ReadAllBytes(FictionalFeed.Path));
        using var provider = BuildProvider(FeedUrl, handler);

        var source = Assert.Single(provider.GetServices<IVacancySource>());
        var vacancies = await source.FetchAsync(Ct);

        Assert.Equal(VacancySources.Djinni, source.Name);
        Assert.Equal(3, vacancies.Count);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri(FeedUrl), request.RequestUri);
    }

    [Fact]
    public async Task Requests_carry_the_project_user_agent()
    {
        var handler = new StubHandler(HttpStatusCode.OK, File.ReadAllBytes(FictionalFeed.Path));
        using var provider = BuildProvider(FeedUrl, handler);

        await provider.GetRequiredService<DjinniSource>().FetchAsync(Ct);

        Assert.Equal(HttpDefaults.UserAgent, Assert.Single(handler.Requests).Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Error_status_fails_the_source(HttpStatusCode status)
    {
        using var provider = BuildProvider(FeedUrl, new StubHandler(status, []));

        var error = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetRequiredService<DjinniSource>().FetchAsync(Ct));

        Assert.Equal(status, error.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/jobs/rss/")]
    [InlineData("http://djinni.co/jobs/rss/")]
    public void Feed_url_must_be_an_absolute_https_url(string? feedUrl)
    {
        using var provider = BuildProvider(feedUrl, new StubHandler(HttpStatusCode.OK, []));

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DjinniOptions>>().Value);
    }

    private static ServiceProvider BuildProvider(string? feedUrl, StubHandler handler)
    {
        var settings = new Dictionary<string, string?>();
        if (feedUrl is not null)
        {
            settings["Sources:Djinni:FeedUrl"] = feedUrl;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddVacancySources(configuration);
        services.AddHttpClient<DjinniSource>().ConfigurePrimaryHttpMessageHandler(() => handler);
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
