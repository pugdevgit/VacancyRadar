using System.Text.RegularExpressions;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Kubernetes;

/// <summary>What Kubernetes itself cannot notice: the manifests repeat things that are also written somewhere else.</summary>
public sealed partial class ManifestTests
{
    [Fact]
    public void Every_migration_is_in_the_list()
    {
        var files = Directory.GetFiles(Path.Combine(RepositoryPaths.Root, "db", "migrations")).Select(Path.GetFileName);
        var listed = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "db", "kustomization.yaml"));

        Assert.Equal(files.Order(), MigrationLine().Matches(listed).Select(m => m.Groups["file"].Value).Order());
    }

    /// <summary>Dependabot updates only docker-compose.yml.</summary>
    [Fact]
    public void Images_have_the_same_versions_as_in_docker_compose()
    {
        var manifests = Directory.GetFiles(Path.Combine(RepositoryPaths.Root, "deploy", "k8s", "base"), "*.yaml");
        var images = manifests
            .SelectMany(file => ImageLine().Matches(File.ReadAllText(file)))
            .Select(m => m.Groups["image"].Value)
            // Images of this project have no version here.
            .Where(image => !image.StartsWith("vacancyradar-", StringComparison.Ordinal))
            .Distinct()
            .ToList();

        Assert.Contains(ComposeImages.Postgres, images);
        Assert.Contains(ComposeImages.Flyway, images);
        Assert.Empty(images.Except(ComposeImages.All));
    }

    [GeneratedRegex(@"^\s*- migrations/(?<file>\S+)", RegexOptions.Multiline)]
    private static partial Regex MigrationLine();

    [GeneratedRegex(@"^\s*(- )?image:\s*(?<image>\S+)", RegexOptions.Multiline)]
    private static partial Regex ImageLine();
}
