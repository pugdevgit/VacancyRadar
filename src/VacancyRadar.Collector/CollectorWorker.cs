using Microsoft.Extensions.Options;

namespace VacancyRadar.Collector;

/// <summary>
/// Runs <see cref="VacancyCollector"/>, <see cref="VacancyMatcher"/> and <see cref="VacancyNotifier"/>: right after startup
/// (unless <see cref="CollectorOptions.RunOnStartup"/> is off) and on every tick of a <see cref="PeriodicTimer"/>.
/// The loop awaits each run, so runs never overlap: a tick that comes during a long run is not queued twice.
/// </summary>
public sealed class CollectorWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CollectorOptions> options,
    ILogger<CollectorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var (interval, runOnStartup) = (options.Value.Interval, options.Value.RunOnStartup);
        logger.LogInformation(
            "Collector started, interval {Interval}, first run {FirstRun}",
            interval, runOnStartup ? "now" : $"in {interval}");

        using var timer = new PeriodicTimer(interval);
        try
        {
            if (runOnStartup)
            {
                await RunOnceAsync(stoppingToken);
            }

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }

        logger.LogInformation("Collector stopped");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            // BackgroundService is a singleton, while DbContext is scoped and not thread-safe:
            // each run gets its own scope, so a context never outlives one run.
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<VacancyCollector>().RunAsync(ct);
            // Also when nothing new was collected: the filter may have changed since the last run.
            await scope.ServiceProvider.GetRequiredService<VacancyMatcher>().RunAsync(ct);
            await scope.ServiceProvider.GetRequiredService<VacancyNotifier>().RunAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unhandled exception would stop the whole host (the default since .NET 8);
            // the next tick gets another chance instead.
            logger.LogError(ex, "Run failed; the next run starts on schedule");
        }
    }
}
