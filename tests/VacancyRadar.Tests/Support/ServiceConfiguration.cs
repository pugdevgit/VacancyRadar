using Microsoft.Extensions.Configuration;

namespace VacancyRadar.Tests.Support;

/// <summary>Reads the real appsettings files of a service, so tests catch accidental config changes.</summary>
internal static class ServiceConfiguration
{
    /// <summary>
    /// Builds configuration the same way the host does: appsettings.json, then appsettings.{environment}.json on top.
    /// </summary>
    public static IConfiguration Load(string project, string environment)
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
