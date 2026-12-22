using System.Diagnostics;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Collector;

/// <summary>The result of one scoring run.</summary>
public sealed record MatchingSummary(int Scored, int Passed);

/// <summary>
/// One scoring run: scores fresh vacancies for every saved filter. Scores that are up to date are not touched,
/// so usually only new vacancies are scored, and all fresh ones after a filter change.
/// Then it tells the notifier which vacancies suit whom.
/// It runs inside the collector for now and becomes a service of its own in stage 3.
/// </summary>
public sealed class VacancyMatcher(
    IFilterRepository filters,
    IMatchRepository matches,
    IMessagePublisher publisher,
    // A snapshot is read again for every scope, that is for every run, so a changed setting needs no restart.
    IOptionsSnapshot<MatchingOptions> options,
    TimeProvider clock,
    ILogger<VacancyMatcher> logger)
{
    /// <summary>Vacancies are read in batches, because their descriptions are long.</summary>
    public const int BatchSize = 200;

    public async Task<MatchingSummary> RunAsync(CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var publishedSince = clock.GetUtcNow().AddDays(-options.Value.MaxVacancyAgeDays);
        var scored = 0;
        var suitable = new List<VacancyMatched>();

        var stored = await filters.GetAllAsync(ct);
        foreach (var filter in stored)
        {
            int batchCount;
            do
            {
                // A saved batch is up to date, so the next query returns the vacancies after it.
                var vacancies = await matches.GetVacanciesToScoreAsync(filter, publishedSince, BatchSize, ct);
                batchCount = vacancies.Count;
                if (batchCount > 0)
                {
                    var batch = vacancies
                        .Select(v => new VacancyMatch(v.Id, VacancyScorer.Score(v.Vacancy, filter.Filter)))
                        .ToArray();
                    await matches.SaveAsync(filter, batch, ct);

                    scored += batchCount;
                    suitable.AddRange(batch.Where(m => m.Score.Passed).Select(m => new VacancyMatched(filter.TenantId, m.VacancyId)));
                }
            }
            while (batchCount == BatchSize);
        }

        logger.LogInformation(
            "Scoring run finished in {ElapsedMs} ms: {Filters} filters, {Scored} vacancies scored, {Passed} passed",
            stopwatch.ElapsedMilliseconds, stored.Count, scored, suitable.Count);

        // After all scores are saved: an error here loses only the messages, and the notifier then finds
        // the vacancies with its own check of the database.
        await publisher.PublishAsync(suitable, ct);
        return new MatchingSummary(scored, suitable.Count);
    }
}
