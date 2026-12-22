using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Collector;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Email;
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

    [Theory]
    [InlineData("Smtp:Host", "")]
    [InlineData("Smtp:Port", "0")]
    [InlineData("Smtp:From", "")]
    [InlineData("Smtp:From", "VacancyRadar <a@example.com>")]
    [InlineData("Smtp:UserName", "user")]
    [InlineData("Smtp:Password", "secret")]
    public void Wrong_mail_setting_is_rejected(string key, string value)
    {
        using var provider = Build(interval: null, extra: new() { [key] = value });

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);
        Assert.Contains(key, error.Message);
        Assert.DoesNotContain("secret", error.Message);
    }

    [Theory]
    [InlineData("None", false)]
    [InlineData("StartTls", true)]
    [InlineData("Tls", true)]
    [InlineData(null, true)] // not set: encrypted by default
    public void Password_is_allowed_only_with_encryption(string? security, bool allowed)
    {
        var extra = new Dictionary<string, string?> { ["Smtp:UserName"] = "user", ["Smtp:Password"] = "secret" };
        if (security is not null)
        {
            extra["Smtp:Security"] = security;
        }

        using var provider = Build(interval: null, extra: extra);

        var error = Record.Exception(() => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);

        Assert.Equal(allowed, error is null);
    }

    [Fact]
    public void Development_sends_emails_to_mailpit_on_this_computer()
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Collector", "Development")
            .GetSection(SmtpOptions.SectionName).Get<SmtpOptions>();

        Assert.Equal(("localhost", 1025), (options!.Host, options.Port));
    }

    [Fact]
    public void Everything_the_worker_needs_is_registered()
    {
        using var provider = Build(interval: null);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyCollector>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyMatcher>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyNotifier>());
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

    private static ServiceProvider Build(string? interval, string? maxVacancyAgeDays = null, Dictionary<string, string?>? extra = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:VacancyRadar"] = DummyConnectionString,
            ["Sources:Djinni:FeedUrl"] = "https://djinni.co/jobs/rss/?primary_keyword=.NET",
            ["Sources:Dou:FeedUrl"] = "https://jobs.dou.ua/vacancies/feeds/?category=.NET",
            ["Smtp:Host"] = "localhost",
            ["Smtp:From"] = "vacancyradar@example.com",
        };
        if (interval is not null)
        {
            settings["Collector:Interval"] = interval;
        }

        if (maxVacancyAgeDays is not null)
        {
            settings["Matching:MaxVacancyAgeDays"] = maxVacancyAgeDays;
        }

        foreach (var (key, value) in extra ?? [])
        {
            settings[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddCollector(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
