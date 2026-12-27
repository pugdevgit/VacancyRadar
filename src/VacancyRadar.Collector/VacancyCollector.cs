using System.Diagnostics;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Collector;

/// <summary>The result of one collection run.</summary>
public sealed record CollectionSummary(int Fetched, int Inserted, int FailedSources);

/// <summary>
/// One collection run: reads every source, saves new vacancies together with the messages for the matcher, and sends the messages.
/// It knows nothing about timers, so it is tested without waiting. A failing source is logged and does not stop the others.
/// </summary>
public sealed class VacancyCollector(
    IEnumerable<IVacancySource> sources,
    IVacancyRepository repository,
    IOutbox outbox,
    IOptions<CollectorOptions> options,
    TimeProvider clock,
    ILogger<VacancyCollector> logger)
{
    public async Task<CollectionSummary> RunAsync(CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        int fetched = 0, inserted = 0, failed = 0;

        // CleanupWorker deletes older ones. If they were saved again, they would come and go every day.
        var oldest = options.Value.OldestToKeep(clock.GetUtcNow());

        foreach (var source in sources)
        {
            try
            {
                var vacancies = await source.FetchAsync(ct);
                var recent = vacancies.Where(v => v.PublishedAt >= oldest).ToArray();
                var added = await repository.AddNewAsync(recent, ct);
                fetched += vacancies.Count;
                inserted += added.Count;

                logger.LogInformation(
                    "Collected {Source}: {Fetched} fetched, {Inserted} new, {Existing} already stored, {Old} too old",
                    source.Name, vacancies.Count, added.Count, recent.Length - added.Count, vacancies.Count - recent.Length);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Cancellation on shutdown is not an error, so it is not caught here and stops the run.
                failed++;
                logger.LogError(ex, "Source {Source} failed; other sources continue", source.Name);
            }
        }

        logger.LogInformation(
            "Collection run finished in {ElapsedMs} ms: {Fetched} fetched, {Inserted} new, {FailedSources} sources failed",
            stopwatch.ElapsedMilliseconds, fetched, inserted, failed);

        await SendMessagesAsync(ct);
        return new CollectionSummary(fetched, inserted, failed);
    }

    private async Task SendMessagesAsync(CancellationToken ct)
    {
        try
        {
            await outbox.SendAsync<VacancyCollected>(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Nothing is lost: the messages were saved with the vacancies, and OutboxWorker sends them later.
            logger.LogWarning(ex, "Messages were not sent; they stay in the outbox");
        }
    }
}
