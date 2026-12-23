using System.Diagnostics;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Collector;

/// <summary>The result of one collection run.</summary>
public sealed record CollectionSummary(int Fetched, int Inserted, int FailedSources);

/// <summary>
/// One collection run: reads every source, saves new vacancies and tells the matcher about them.
/// It knows nothing about timers, so it is tested without waiting. A failing source is logged and does not stop the others.
/// </summary>
public sealed class VacancyCollector(
    IEnumerable<IVacancySource> sources,
    IVacancyRepository repository,
    IMessagePublisher publisher,
    ILogger<VacancyCollector> logger)
{
    public async Task<CollectionSummary> RunAsync(CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        int fetched = 0, failed = 0;
        var inserted = new List<VacancyCollected>();

        foreach (var source in sources)
        {
            try
            {
                var vacancies = await source.FetchAsync(ct);
                var added = await repository.AddNewAsync(vacancies, ct);
                fetched += vacancies.Count;
                inserted.AddRange(added.Select(id => new VacancyCollected(id)));

                logger.LogInformation(
                    "Collected {Source}: {Fetched} fetched, {Inserted} new, {Existing} already stored",
                    source.Name, vacancies.Count, added.Count, vacancies.Count - added.Count);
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
            stopwatch.ElapsedMilliseconds, fetched, inserted.Count, failed);

        // After everything is saved: an error here loses only the messages, and the matcher then finds
        // the vacancies with its own check of the database.
        await publisher.PublishAsync(inserted, ct);
        return new CollectionSummary(fetched, inserted.Count, failed);
    }
}
