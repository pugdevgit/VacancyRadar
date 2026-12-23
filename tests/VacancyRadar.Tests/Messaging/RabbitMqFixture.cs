using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Messaging;

/// <summary>The RabbitMQ image from docker-compose.yml. Started once for all tests of the <see cref="RabbitMqCollection"/>.</summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    private const int AmqpPort = 5672;

    private readonly IContainer _container = new ContainerBuilder(ComposeImages.RabbitMq)
        .WithPortBinding(AmqpPort, assignRandomHostPort: true)
        // Not rabbitmq-diagnostics: running it before the server creates a file that the server then cannot read.
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
        .Build();

    public RabbitMqOptions Settings => new()
    {
        Host = _container.Hostname,
        Port = _container.GetMappedPublicPort(AmqpPort),
    };

    /// <summary>Retries come quickly, so tests do not wait for half a minute.</summary>
    public static RabbitMqTopology Topology { get; } = new(TimeSpan.FromMilliseconds(50));

    public RabbitMqConnection CreateConnection(RabbitMqOptions? settings = null) =>
        new(Options.Create(settings ?? Settings), Topology);

    /// <summary>Deletes the queues, so every test starts without messages. The next user creates them again.</summary>
    public async Task ResetAsync()
    {
        await using var connection = CreateConnection();
        await DeleteQueuesAsync(connection);
    }

    /// <summary>For tests with other retry settings: the settings of the connection must match those of the queues.</summary>
    public static async Task DeleteQueuesAsync(RabbitMqConnection connection)
    {
        await using var channel = await connection.OpenChannelAsync(null, CancellationToken.None);
        foreach (var queue in Queues)
        {
            await channel.QueueDeleteAsync(queue);
        }
    }

    public async Task ControlAsync(params string[] arguments)
    {
        var result = await _container.ExecAsync(["rabbitmqctl", "-q", .. arguments]);
        Assert.True(result.ExitCode == 0, result.Stderr);
    }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private static IEnumerable<string> Queues =>
        new[] { RabbitMqTopology.RouteOf<Core.Messaging.VacancyCollected>(), RabbitMqTopology.RouteOf<Core.Messaging.VacancyMatched>() }
            .SelectMany(route => new[] { route.Queue, route.DeadLetterQueue });
}

/// <summary>Tests that share the server run one after another, so <see cref="RabbitMqFixture.ResetAsync"/> is safe.</summary>
[CollectionDefinition(Name)]
public sealed class RabbitMqCollection : ICollectionFixture<RabbitMqFixture>
{
    public const string Name = "RabbitMQ";
}
