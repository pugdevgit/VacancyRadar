using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Npgsql;
using Testcontainers.PostgreSql;

namespace VacancyRadar.Tests.Support.Database;

/// <summary>
/// A real PostgreSQL in a container, with the schema created by the same Flyway image and the same
/// migrations as in Docker Compose (TZ §10). Started once for all tests of the <see cref="DatabaseCollection"/>.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string NetworkAlias = "postgres";
    private const string DatabaseName = "vacancyradar";

    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _postgres;

    public PostgresFixture()
    {
        _postgres = new PostgreSqlBuilder(ComposeImages.Postgres)
            .WithNetwork(_network)
            .WithNetworkAliases(NetworkAlias)
            .WithDatabase(DatabaseName)
            .Build();
    }

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _network.CreateAsync();
        await _postgres.StartAsync();
        await MigrateAsync();
    }

    /// <summary>Empties all tables, so every test starts without data and with fixed ids.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        // CASCADE also empties filters, matches and applications, which reference these tables.
        await using var command = new NpgsqlCommand("TRUNCATE vacancies, tenants, last_collection, outbox RESTART IDENTITY CASCADE", connection);
        await command.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _network.DisposeAsync();
    }

    private async Task MigrateAsync()
    {
        // Flyway reaches PostgreSQL inside the container network, like in docker-compose.yml.
        await using var flyway = new ContainerBuilder(ComposeImages.Flyway)
            .WithNetwork(_network)
            .WithResourceMapping(
                DirectoryPath.Of(Path.Combine(RepositoryPaths.Root, "db", "migrations")),
                DirectoryPath.Of("/flyway/migrations/"))
            .WithEnvironment("FLYWAY_URL", $"jdbc:postgresql://{NetworkAlias}:5432/{DatabaseName}")
            .WithEnvironment("FLYWAY_USER", PostgreSqlBuilder.DefaultUsername)
            .WithEnvironment("FLYWAY_PASSWORD", PostgreSqlBuilder.DefaultPassword)
            .WithEnvironment("FLYWAY_LOCATIONS", "filesystem:/flyway/migrations")
            .WithEnvironment("FLYWAY_VALIDATE_MIGRATION_NAMING", "true")
            .WithEnvironment("REDGATE_DISABLE_TELEMETRY", "true")
            .WithCommand("migrate")
            .Build();

        await flyway.StartAsync();
        var exitCode = await flyway.GetExitCodeAsync();
        if (exitCode != 0)
        {
            var (stdout, stderr) = await flyway.GetLogsAsync();
            throw new InvalidOperationException($"Flyway migrate failed with exit code {exitCode}.\n{stdout}\n{stderr}");
        }
    }
}

/// <summary>Tests that share the database run one after another, so <see cref="PostgresFixture.ResetAsync"/> is safe.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Database";
}
