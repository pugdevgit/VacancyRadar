using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Collector;

/// <summary>
/// Runs <see cref="VacancyCollector"/> as often as <see cref="ICollectionLimiter"/> allows. The time of the last run is
/// kept in the database and not in a timer, so a restart does not read the sites again too early.
/// The loop awaits each run, so runs never overlap.
/// </summary>
public sealed class CollectorWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CollectorOptions> options,
    ILogger<CollectorWorker> logger) : BackgroundService
{
    /// <summary>The pause after an error, for example while the database is starting.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var (interval, runOnStartup) = (options.Value.Interval, options.Value.RunOnStartup);
        logger.LogInformation("Collector started, interval {Interval}", interval);

        var wait = runOnStartup ? TimeSpan.Zero : interval;
        try
        {
            while (true)
            {
                if (wait > TimeSpan.Zero)
                {
                    logger.LogInformation("Next attempt in {Wait}", wait);
                    await Task.Delay(wait, stoppingToken);
                }

                wait = await RunIfAllowedAsync(interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }

        logger.LogInformation("Collector stopped");
    }

    /// <summary>Returns how long to wait before asking again; after a run this is zero, so the next answer gives the exact time.</summary>
    private async Task<TimeSpan> RunIfAllowedAsync(TimeSpan interval, CancellationToken ct)
    {
        try
        {
            // BackgroundService is a singleton, while DbContext is scoped and not thread-safe:
            // each run gets its own scope, so a context never outlives one run.
            await using var scope = scopeFactory.CreateAsyncScope();
            var wait = await scope.ServiceProvider.GetRequiredService<ICollectionLimiter>().TryStartAsync(interval, ct);
            if (wait is not null)
            {
                // Rounded up, so a timer that fires a little early does not ask in vain.
                return TimeSpan.FromSeconds(Math.Ceiling(wait.Value.TotalSeconds));
            }

            await scope.ServiceProvider.GetRequiredService<VacancyCollector>().RunAsync(ct);
            return TimeSpan.Zero;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unhandled exception would stop the whole host (the default since .NET 8).
            logger.LogError(ex, "Run failed");
            return RetryDelay;
        }
    }
}
