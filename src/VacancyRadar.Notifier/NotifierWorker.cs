using Microsoft.Extensions.Options;

namespace VacancyRadar.Notifier;

/// <summary>
/// Runs <see cref="VacancyNotifier"/> right after startup, soon after a message about a suitable vacancy, and
/// from time to time without any message. The loop awaits each run, so two runs never send the same vacancy.
/// </summary>
public sealed class NotifierWorker(
    NotificationSignal signal,
    IServiceScopeFactory scopeFactory,
    IOptions<NotifierOptions> options,
    ILogger<NotifierWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Notifier started");
        try
        {
            while (true)
            {
                // Before reading the database, not after: a message that comes during the run may be about
                // a vacancy that the run has not seen, so it must cause another one.
                signal.Reset();
                await RunOnceAsync(stoppingToken);

                if (await signal.WaitAsync(options.Value.CheckInterval, stoppingToken))
                {
                    await Task.Delay(options.Value.BatchDelay, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown. What was not sent yet is sent by the first run after the next start.
        }

        logger.LogInformation("Notifier stopped");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<VacancyNotifier>().RunAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unhandled exception would stop the whole host.
            logger.LogError(ex, "Run failed; the next one starts with the next message or in {Interval}", options.Value.CheckInterval);
        }
    }
}
