using Microsoft.Extensions.Options;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Collector;

/// <summary>
/// Deletes vacancies older than <see cref="CollectorOptions.KeepVacanciesDays"/> at startup and then once a day.
/// When nothing is old, this is one quick query, so the time of the last cleanup is not kept anywhere.
/// </summary>
public sealed class CleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CollectorOptions> options,
    TimeProvider clock,
    ILogger<CleanupWorker> logger) : BackgroundService
{
    public TimeSpan Interval { get; init; } = TimeSpan.FromDays(1);

    /// <summary>The pause after an error, for example while the database is starting.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.KeepVacanciesDays == 0)
        {
            logger.LogInformation("Old vacancies are not deleted");
            return;
        }

        try
        {
            while (true)
            {
                await Task.Delay(await CleanAsync(stoppingToken) ? Interval : RetryDelay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task<bool> CleanAsync(CancellationToken ct)
    {
        try
        {
            var oldest = options.Value.OldestToKeep(clock.GetUtcNow());
            await using var scope = scopeFactory.CreateAsyncScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<IVacancyCleaner>().DeleteOldAsync(oldest, ct);
            logger.LogInformation("Deleted {Count} vacancies published before {Oldest:yyyy-MM-dd}", deleted, oldest);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unhandled exception would stop the whole host, although collecting still works.
            logger.LogError(ex, "Old vacancies were not deleted; next attempt in {Delay}", RetryDelay);
            return false;
        }
    }
}
