using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VacancyRadar.Collector;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Matcher;
using VacancyRadar.Notifier;
using VacancyRadar.Tests.Email;
using VacancyRadar.Tests.Messaging;
using VacancyRadar.Tests.Sources;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Services;

/// <summary>The programs as in their Program.cs, with settings for the test servers.</summary>
internal static partial class TestServices
{
    public static readonly TimeSpan BatchDelay = TimeSpan.FromSeconds(1);

    /// <summary>Reads the fictional feeds instead of the sites.</summary>
    public static IHost CreateCollector(PostgresFixture database, RabbitMqFixture rabbit) => Create(
        database, rabbit,
        (services, configuration) => services.AddCollector(configuration)
            .ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => new FictionalSites())),
        new()
        {
            ["Sources:Djinni:FeedUrl"] = $"https://{VacancySources.Djinni}.test/",
            ["Sources:Dou:FeedUrl"] = $"https://{VacancySources.Dou}.test/",
        });

    public static IHost CreateMatcher(PostgresFixture database, RabbitMqFixture rabbit) => Create(
        database, rabbit, (services, configuration) => services.AddMatcher(configuration), new() { ["RabbitMq:Workers"] = "4" });

    public static IHost CreateNotifier(
        PostgresFixture database, RabbitMqFixture rabbit, MailpitFixture mailpit, FakeTelegramServer? telegram = null)
    {
        var settings = telegram?.Settings ?? [];
        settings["Smtp:Host"] = mailpit.Settings.Host;
        settings["Smtp:Port"] = mailpit.Settings.Port.ToString(CultureInfo.InvariantCulture);
        settings["Smtp:Security"] = "None";
        settings["Smtp:From"] = mailpit.Settings.From;
        settings["Notifier:BatchDelay"] = BatchDelay.ToString();
        return Create(database, rabbit, (services, configuration) => services.AddNotifier(configuration), settings);
    }

    private static IHost Create(
        PostgresFixture database, RabbitMqFixture rabbit, Action<IServiceCollection, IConfiguration> register,
        Dictionary<string, string?> settings)
    {
        settings["ConnectionStrings:VacancyRadar"] = database.ConnectionString;
        settings["RabbitMq:Host"] = rabbit.Settings.Host;
        settings["RabbitMq:Port"] = rabbit.Settings.Port.ToString(CultureInfo.InvariantCulture);

        // An empty builder has no log providers and does not read the settings of this computer.
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        register(builder.Services, builder.Configuration);
        return builder.Build();
    }

    private sealed partial class FictionalSites : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var file = new StreamReader(FictionalFeed.Open(request.RequestUri!.Host.Split('.')[0]));
            // Only fresh vacancies are scored.
            var feed = PublishedAt().Replace(
                await file.ReadToEndAsync(ct), $"<pubDate>{DateTimeOffset.UtcNow.AddHours(-1):R}</pubDate>");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(feed) };
        }

        [GeneratedRegex("<pubDate>.*?</pubDate>")]
        private static partial Regex PublishedAt();
    }
}
