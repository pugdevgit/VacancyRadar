using System.Text.RegularExpressions;

namespace VacancyRadar.Tests.Support.Database;

/// <summary>
/// Image tags for integration tests are read from docker-compose.yml, so the tests always run the same
/// PostgreSQL, Flyway, Mailpit, RabbitMQ and Keycloak versions as the local environment, also after Dependabot updates them.
/// </summary>
internal static partial class ComposeImages
{
    private static readonly Lazy<IReadOnlyList<string>> Images = new(ReadImages);

    public static IReadOnlyList<string> All => Images.Value;

    public static string Postgres => Find("postgres:");

    public static string Flyway => Find("flyway/flyway:");

    public static string Mailpit => Find("axllent/mailpit:");

    public static string RabbitMq => Find("rabbitmq:");

    public static string Keycloak => Find("quay.io/keycloak/keycloak:");

    private static string Find(string prefix) =>
        Images.Value.SingleOrDefault(image => image.StartsWith(prefix, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"No image starting with '{prefix}' in docker-compose.yml.");

    private static IReadOnlyList<string> ReadImages()
    {
        var composeFile = Path.Combine(RepositoryPaths.Root, "docker-compose.yml");
        return ImageLine().Matches(File.ReadAllText(composeFile)).Select(m => m.Groups["image"].Value).ToList();
    }

    [GeneratedRegex(@"^\s*image:\s*(?<image>\S+)", RegexOptions.Multiline)]
    private static partial Regex ImageLine();
}
