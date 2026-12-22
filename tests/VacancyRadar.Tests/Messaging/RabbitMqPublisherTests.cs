using System.Text;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;

namespace VacancyRadar.Tests.Messaging;

[Collection(RabbitMqCollection.Name)]
public sealed class RabbitMqPublisherTests(RabbitMqFixture rabbit) : IAsyncLifetime
{
    private readonly RabbitMqConnection _connection = rabbit.CreateConnection();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await rabbit.ResetAsync();

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    [Fact]
    public async Task Message_waits_in_the_queue_of_its_receiver_that_has_never_run()
    {
        await PublishAsync(new VacancyMatched(TenantId: 1, VacancyId: 42));

        var stored = await TakeAsync<VacancyMatched>();
        Assert.Equal("""{"tenantId":1,"vacancyId":42}""", Encoding.UTF8.GetString(stored!.Body.Span));
        Assert.True(stored.BasicProperties.Persistent);
        Assert.Null(await TakeAsync<VacancyMatched>());
        Assert.Null(await TakeAsync<VacancyCollected>());
    }

    [Fact]
    public async Task Messages_survive_a_restart_of_the_server()
    {
        await PublishAsync(new VacancyCollected(1), new VacancyCollected(2));

        await rabbit.ControlAsync("stop_app");
        await rabbit.ControlAsync("start_app");

        // The same connection object: it notices that the old connection is gone.
        Assert.NotNull(await TakeAsync<VacancyCollected>());
        Assert.NotNull(await TakeAsync<VacancyCollected>());
    }

    [Fact]
    public async Task Publishing_fails_when_the_server_is_not_there()
    {
        var options = Options.Create(new RabbitMqOptions { Host = rabbit.Settings.Host, Port = 1 });
        await using var connection = new RabbitMqConnection(options, new RabbitMqTopology(TimeSpan.FromSeconds(1)));

        await Assert.ThrowsAsync<BrokerUnreachableException>(
            () => new RabbitMqPublisher(connection, options).PublishAsync([new VacancyCollected(1)], Ct));
    }

    [Fact]
    public async Task Publishing_does_not_wait_forever_for_a_server_that_accepts_nothing()
    {
        // The state of a server that is short of memory.
        await rabbit.ControlAsync("set_vm_memory_high_watermark", "0");
        try
        {
            var settings = rabbit.Settings;
            settings.Timeout = TimeSpan.FromSeconds(1);
            await using var connection = rabbit.CreateConnection(settings);

            var error = await Assert.ThrowsAsync<TimeoutException>(() =>
                new RabbitMqPublisher(connection, Options.Create(settings)).PublishAsync([new VacancyCollected(1)], Ct)
                    .WaitAsync(TimeSpan.FromSeconds(10), Ct));

            // WaitAsync throws the same type of exception.
            Assert.StartsWith("RabbitMQ did not confirm", error.Message);
        }
        finally
        {
            await rabbit.ControlAsync("set_vm_memory_high_watermark", "0.6");
        }
    }

    private Task PublishAsync<T>(params T[] messages) where T : notnull =>
        new RabbitMqPublisher(_connection, Options.Create(rabbit.Settings)).PublishAsync(messages, Ct);

    private async Task<BasicGetResult?> TakeAsync<T>()
    {
        await using var channel = await _connection.OpenChannelAsync(null, Ct);
        return await channel.BasicGetAsync(RabbitMqTopology.RouteOf<T>().Queue, autoAck: true, Ct);
    }
}
