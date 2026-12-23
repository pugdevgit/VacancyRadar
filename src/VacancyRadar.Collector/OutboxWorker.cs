using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Collector;

/// <summary>
/// Sends messages that <see cref="VacancyCollector"/> could not send: RabbitMQ was down, or the program stopped
/// between saving and sending.
/// </summary>
public sealed class OutboxWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CollectorOptions> options,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    private bool _isFailing;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                await SendAsync(stoppingToken);
                await Task.Delay(options.Value.OutboxInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown. What was not sent yet is sent after the next start.
        }
    }

    private async Task SendAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IOutbox>().SendAsync<VacancyCollected>(ct);
            if (_isFailing)
            {
                logger.LogInformation("The outbox works again");
                _isFailing = false;
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Only the first failure is logged: with an attempt every few seconds the rest would flood the log.
            if (!_isFailing)
            {
                logger.LogWarning(
                    ex, "The outbox cannot be sent; next attempts every {Interval} until it works", options.Value.OutboxInterval);
                _isFailing = true;
            }
        }
    }
}
