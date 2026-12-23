using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Login;

/// <summary>
/// Keycloak from docker-compose.yml with the realm from the repository. It runs in the development mode with a small database
/// of its own: the tests are about the settings of the realm, not about its storage.
/// </summary>
public sealed class KeycloakFixture : IAsyncLifetime
{
    public const string OwnerEmail = "owner@example.com";
    public const string UserPassword = "test-password";

    private const int Port = 8080;
    private const string Realm = "/realms/vacancyradar";

    private readonly IContainer _container = new ContainerBuilder(ComposeImages.Keycloak)
        .WithCommand("start-dev", "--import-realm")
        .WithEnvironment("TENANT_EMAIL", OwnerEmail)
        .WithEnvironment("KEYCLOAK_USER_PASSWORD", UserPassword)
        .WithResourceMapping(
            DirectoryPath.Of(Path.Combine(RepositoryPaths.Root, "keycloak")), DirectoryPath.Of("/opt/keycloak/data/import/"))
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(Port).ForPath(Realm)))
        .Build();

    public Uri RealmUrl => new($"http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}{Realm}");

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

/// <summary>Keycloak starts slowly, so all tests that need it share one.</summary>
[CollectionDefinition(Name)]
public sealed class KeycloakCollection : ICollectionFixture<KeycloakFixture>
{
    public const string Name = "Keycloak";
}
