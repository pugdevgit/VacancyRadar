using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Logging;

/// <summary>
/// The console log format is chosen by configuration, not by code:
/// JSON by default (Production, Docker) and plain text in Development.
/// These tests read the real appsettings files of each service, so an accidental change fails the build.
/// </summary>
public class LoggingConfigurationTests
{
    [Theory]
    [InlineData("VacancyRadar.Api", "Production", "json")]
    [InlineData("VacancyRadar.Api", "Development", "simple")]
    [InlineData("VacancyRadar.Collector", "Production", "json")]
    [InlineData("VacancyRadar.Collector", "Development", "simple")]
    [InlineData("VacancyRadar.Matcher", "Production", "json")]
    [InlineData("VacancyRadar.Matcher", "Development", "simple")]
    [InlineData("VacancyRadar.Notifier", "Production", "json")]
    [InlineData("VacancyRadar.Notifier", "Development", "simple")]
    public void Console_formatter_depends_on_environment(string project, string environment, string expectedFormatter)
    {
        var configuration = ServiceConfiguration.Load(project, environment);

        Assert.Equal(expectedFormatter, configuration["Logging:Console:FormatterName"]);
    }

    [Theory]
    [InlineData("VacancyRadar.Api")]
    [InlineData("VacancyRadar.Collector")]
    [InlineData("VacancyRadar.Matcher")]
    [InlineData("VacancyRadar.Notifier")]
    public void Production_json_logs_use_utc_timestamps(string project)
    {
        var configuration = ServiceConfiguration.Load(project, "Production");

        Assert.Equal("true", configuration["Logging:Console:FormatterOptions:UseUtcTimestamp"], ignoreCase: true);
        Assert.False(string.IsNullOrEmpty(configuration["Logging:Console:FormatterOptions:TimestampFormat"]));
    }
}
