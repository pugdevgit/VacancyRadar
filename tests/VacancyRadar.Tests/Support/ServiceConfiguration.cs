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
        var projectDirectory = Path.Combine(RepositoryPaths.Root, "src", project);

        return new ConfigurationBuilder()
            .SetBasePath(projectDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .Build();
    }
}
