using Microsoft.Extensions.Options;

namespace VacancyRadar.Matcher;

/// <summary>
/// Looks for vacancies without an up-to-date score right after startup and then from time to time.
/// New vacancies do not wait for it: <see cref="VacancyCollectedHandler"/> scores them at once. The two may run
/// at the same time, because saving the same score twice changes nothing.
/// </summary>
public sealed class MatcherWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MatchingOptions> options,
    ILogger<MatcherWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.CheckInterval;
        logger.LogInformation("Matcher started, checks the database every {Interval}", interval);

        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }

        logger.LogInformation("Matcher stopped");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<VacancyMatcher>().ScoreOutdatedAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unhandled exception would stop the whole host.
            logger.LogError(ex, "Run failed; the next one starts on schedule");
        }
    }
}
