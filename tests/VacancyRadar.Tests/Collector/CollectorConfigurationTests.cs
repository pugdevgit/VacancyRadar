using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Collector;

/// <summary>Checks the collector registration without starting it and without a database.</summary>
public class CollectorConfigurationTests
{
    // Never used to connect: AddDbContext only stores it.
    private const string DummyConnectionString = "Host=localhost;Database=unused";

    [Theory]
    [InlineData(null, 30)] // the default
    [InlineData("00:30:00", 30)]
    [InlineData("01:00:00", 60)]
    public void Interval_of_30_minutes_or_more_is_accepted(string? interval, int expectedMinutes)
    {
        using var provider = Build(interval);

        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), provider.GetRequiredService<IOptions<CollectorOptions>>().Value.Interval);
    }

    [Theory]
    [InlineData("00:29:59")]
    [InlineData("00:01:00")]
    [InlineData("00:00:00")]
    public void Interval_shorter_than_30_minutes_is_rejected(string interval)
    {
        using var provider = Build(interval);

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<CollectorOptions>>().Value);
        Assert.Contains("Collector:Interval", error.Message);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("10")] // 10 days, not 10 seconds
    public void Wrong_outbox_interval_is_rejected(string value)
    {
        using var provider = Build(interval: null, outboxInterval: value);

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<CollectorOptions>>().Value);
        Assert.Contains("Collector:OutboxInterval", error.Message);
    }

    [Theory]
    [InlineData(null, 365)] // the default
    [InlineData("0", 0)] // keeps everything
    [InlineData("30", 30)]
    [InlineData("3650", 3650)]
    public void Allowed_number_of_days_to_keep_vacancies_is_accepted(string? days, int expected)
    {
        using var provider = Build(interval: null, keepDays: days);

        Assert.Equal(expected, provider.GetRequiredService<IOptions<CollectorOptions>>().Value.KeepVacanciesDays);
    }

    /// <summary>What is deleted by mistake cannot be brought back.</summary>
    [Theory]
    [InlineData("-1")]
    [InlineData("1")]
    [InlineData("29")]
    [InlineData("3651")]
    public void Wrong_number_of_days_to_keep_vacancies_is_rejected(string days)
    {
        using var provider = Build(interval: null, keepDays: days);

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<CollectorOptions>>().Value);
        Assert.Contains("Collector:KeepVacanciesDays", error.Message);
    }

    [Fact]
    public async Task Everything_the_worker_needs_is_registered()
    {
        // Disposed asynchronously, because the RabbitMQ connection supports only that.
        await using var provider = Build(interval: null);
        await using var scope = provider.CreateAsyncScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyCollector>());
        Assert.IsType<RabbitMqPublisher>(provider.GetRequiredService<IMessagePublisher>());
        Assert.NotEmpty(scope.ServiceProvider.GetServices<IVacancySource>());
        Assert.IsType<VacancyCleaner>(scope.ServiceProvider.GetRequiredService<IVacancyCleaner>());
        Assert.IsType<Outbox>(scope.ServiceProvider.GetRequiredService<IOutbox>());
        var hosted = provider.GetServices<IHostedService>().ToArray();
        Assert.Contains(hosted, s => s is CollectorWorker);
        Assert.Contains(hosted, s => s is OutboxWorker);
        Assert.Contains(hosted, s => s is CleanupWorker);
    }

    [Fact]
    public void Missing_connection_string_fails_with_a_clear_message()
    {
        var configuration = new ConfigurationBuilder().Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCollector(configuration));
        Assert.Contains("ConnectionStrings:VacancyRadar", error.Message);
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public void Collector_runs_on_startup_except_in_development(string environment, bool expected)
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Collector", environment)
            .GetSection(CollectorOptions.SectionName).Get<CollectorOptions>() ?? new CollectorOptions();

        Assert.Equal(expected, options.RunOnStartup);
        Assert.Equal(365, options.KeepVacanciesDays);
        Assert.True(options.Interval >= CollectorOptions.MinimumInterval);
    }

    private static ServiceProvider Build(string? interval, string outboxInterval = "00:00:10", string? keepDays = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:VacancyRadar"] = DummyConnectionString,
            ["Collector:OutboxInterval"] = outboxInterval,
            ["Sources:Djinni:FeedUrl"] = "https://djinni.co/jobs/rss/?primary_keyword=.NET",
            ["Sources:Dou:FeedUrl"] = "https://jobs.dou.ua/vacancies/feeds/?category=.NET",
        };
        if (interval is not null)
        {
            settings["Collector:Interval"] = interval;
        }

        if (keepDays is not null)
        {
            settings["Collector:KeepVacanciesDays"] = keepDays;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddCollector(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
