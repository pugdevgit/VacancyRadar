using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Messaging;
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
    [InlineData("0")]
    [InlineData("-7")]
    [InlineData("366")]
    public void Vacancy_age_out_of_range_is_rejected(string days)
    {
        using var provider = Build(interval: null, maxVacancyAgeDays: days);

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<MatchingOptions>>().Value);
        Assert.Contains("Matching:MaxVacancyAgeDays", error.Message);
    }

    [Fact]
    public void Changed_vacancy_age_applies_to_the_next_run_without_a_restart()
    {
        using var provider = Build(interval: null);
        Assert.Equal(7, ReadVacancyAge(provider));

        var configuration = (IConfigurationRoot)provider.GetRequiredService<IConfiguration>();
        configuration["Matching:MaxVacancyAgeDays"] = "14";
        configuration.Reload();

        Assert.Equal(14, ReadVacancyAge(provider));
    }

    [Fact]
    public void Vacancy_age_in_the_settings_file_is_7_days()
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Collector", "Production")
            .GetSection(MatchingOptions.SectionName).Get<MatchingOptions>();

        Assert.Equal(7, options!.MaxVacancyAgeDays);
    }

    [Fact]
    public async Task Everything_the_worker_needs_is_registered()
    {
        // Disposed asynchronously, because the RabbitMQ connection supports only that.
        await using var provider = Build(interval: null);
        await using var scope = provider.CreateAsyncScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyCollector>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyMatcher>());
        Assert.IsType<RabbitMqPublisher>(provider.GetRequiredService<IMessagePublisher>());
        Assert.NotEmpty(scope.ServiceProvider.GetServices<IVacancySource>());
        Assert.Contains(provider.GetServices<IHostedService>(), s => s is CollectorWorker);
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
        Assert.True(options.Interval >= CollectorOptions.MinimumInterval);
    }

    /// <summary>Every run gets its own scope, like in the worker.</summary>
    private static int ReadVacancyAge(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<MatchingOptions>>().Value.MaxVacancyAgeDays;
    }

    private static ServiceProvider Build(string? interval, string? maxVacancyAgeDays = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:VacancyRadar"] = DummyConnectionString,
            ["Sources:Djinni:FeedUrl"] = "https://djinni.co/jobs/rss/?primary_keyword=.NET",
            ["Sources:Dou:FeedUrl"] = "https://jobs.dou.ua/vacancies/feeds/?category=.NET",
        };
        if (interval is not null)
        {
            settings["Collector:Interval"] = interval;
        }

        if (maxVacancyAgeDays is not null)
        {
            settings["Matching:MaxVacancyAgeDays"] = maxVacancyAgeDays;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddCollector(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
