using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>
/// The only connection of the program: it is opened when it is needed first and again after it was lost.
/// The recovery built into the client is off: it covers neither the first connection nor a closed channel,
/// so callers need their own second attempt anyway, and one mechanism is easier to understand than two.
/// </summary>
public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options, RabbitMqTopology topology) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    /// <summary>Opens a channel for one caller (channels are not thread-safe) and makes sure that the queues exist.</summary>
    public async Task<IChannel> OpenChannelAsync(CreateChannelOptions? channelOptions, CancellationToken ct)
    {
        var connection = await GetConnectionAsync(ct);
        var channel = await connection.CreateChannelAsync(channelOptions, ct);
        try
        {
            await topology.DeclareAsync(channel, ct);
            return channel;
        }
        catch
        {
            await channel.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = options.Value.Host,
                Port = options.Value.Port,
                UserName = options.Value.UserName,
                Password = options.Value.Password,
                AutomaticRecoveryEnabled = false,
                ContinuationTimeout = options.Value.Timeout,
                // Shown in the management panel, so it is clear which service a connection belongs to.
                ClientProvidedName = AppDomain.CurrentDomain.FriendlyName,
            };
            return _connection = await factory.CreateConnectionAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }
}
