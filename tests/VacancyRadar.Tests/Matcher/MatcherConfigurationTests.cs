using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Matcher;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Matcher;

/// <summary>Checks the matcher registration without starting it and without any server.</summary>
public class MatcherConfigurationTests
{
    [Fact]
    public void Settings_file_checks_every_30_minutes_and_takes_vacancies_of_7_days()
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Matcher", "Production")
            .GetSection(MatchingOptions.SectionName).Get<MatchingOptions>();

        Assert.Equal(TimeSpan.FromMinutes(30), options!.CheckInterval);
        Assert.Equal(7, options.MaxVacancyAgeDays);
    }

    [Theory]
    [InlineData("MaxVacancyAgeDays", "0")]
    [InlineData("MaxVacancyAgeDays", "-7")]
    [InlineData("MaxVacancyAgeDays", "366")]
    [InlineData("CheckInterval", "00:00:00")]
    [InlineData("CheckInterval", "30")] // 30 days, not 30 minutes
    public async Task Wrong_setting_is_rejected(string name, string value)
    {
        await using var provider = Build(new() { [$"Matching:{name}"] = value });

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<MatchingOptions>>().Value);
        Assert.Contains($"Matching:{name}", error.Message);
    }

    [Fact]
    public async Task Changed_vacancy_age_applies_to_the_next_run_without_a_restart()
    {
        await using var provider = Build([]);
        Assert.Equal(7, ReadVacancyAge(provider));

        var configuration = (IConfigurationRoot)provider.GetRequiredService<IConfiguration>();
        configuration["Matching:MaxVacancyAgeDays"] = "14";
        configuration.Reload();

        Assert.Equal(14, ReadVacancyAge(provider));
    }

    [Fact]
    public async Task Worker_and_reader_of_messages_are_registered()
    {
        // Disposed asynchronously, because the RabbitMQ connection supports only that.
        await using var provider = Build([]);
        await using var scope = provider.CreateAsyncScope();

        Assert.IsType<VacancyCollectedHandler>(scope.ServiceProvider.GetRequiredService<IMessageHandler<VacancyCollected>>());
        var hosted = provider.GetServices<IHostedService>().ToArray();
        Assert.Contains(hosted, s => s is MatcherWorker);
        Assert.Contains(hosted, s => s is RabbitMqConsumer<VacancyCollected>);
    }

    /// <summary>Every run gets its own scope, like in the worker.</summary>
    private static int ReadVacancyAge(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<MatchingOptions>>().Value.MaxVacancyAgeDays;
    }

    private static ServiceProvider Build(Dictionary<string, string?> changes)
    {
        // Never used to connect: AddDbContext only stores it.
        changes["ConnectionStrings:VacancyRadar"] = "Host=localhost;Database=unused";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(changes).Build();
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddMatcher(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
