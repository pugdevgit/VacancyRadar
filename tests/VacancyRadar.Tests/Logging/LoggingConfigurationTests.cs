using Microsoft.Extensions.Configuration;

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
    public void Console_formatter_depends_on_environment(string project, string environment, string expectedFormatter)
    {
        var configuration = LoadServiceConfiguration(project, environment);

        Assert.Equal(expectedFormatter, configuration["Logging:Console:FormatterName"]);
    }

    [Theory]
    [InlineData("VacancyRadar.Api")]
    [InlineData("VacancyRadar.Collector")]
    public void Production_json_logs_use_utc_timestamps(string project)
    {
        var configuration = LoadServiceConfiguration(project, "Production");

        Assert.Equal("true", configuration["Logging:Console:FormatterOptions:UseUtcTimestamp"], ignoreCase: true);
        Assert.False(string.IsNullOrEmpty(configuration["Logging:Console:FormatterOptions:TimestampFormat"]));
    }

    /// <summary>
    /// Builds configuration the same way the host does: appsettings.json, then appsettings.{environment}.json on top.
    /// </summary>
    private static IConfiguration LoadServiceConfiguration(string project, string environment)
    {
        var projectDirectory = Path.Combine(FindRepositoryRoot(), "src", project);

        return new ConfigurationBuilder()
            .SetBasePath(projectDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .Build();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "VacancyRadar.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Repository root with VacancyRadar.slnx was not found.");
    }
}
