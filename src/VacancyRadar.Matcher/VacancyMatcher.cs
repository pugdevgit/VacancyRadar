using System.Diagnostics;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Matcher;

/// <summary>The number of new scores and how many of them passed.</summary>
public sealed record MatchingSummary(int Scored, int Passed);

/// <summary>Scores fresh vacancies for every saved filter and tells the notifier which vacancies suit whom.</summary>
public sealed class VacancyMatcher(
    IFilterRepository filters,
    IMatchRepository matches,
    IMessagePublisher publisher,
    // A snapshot is read again for every scope, that is for every run and every message,
    // so a changed setting needs no restart.
    IOptionsSnapshot<MatchingOptions> options,
    TimeProvider clock,
    ILogger<VacancyMatcher> logger)
{
    /// <summary>Vacancies are read in batches, because their descriptions are long.</summary>
    public const int BatchSize = 200;

    private DateTimeOffset PublishedSince => clock.GetUtcNow().AddDays(-options.Value.MaxVacancyAgeDays);

    /// <summary>
    /// Scores everything that has no up-to-date score: usually nothing, all fresh vacancies after a filter change,
    /// and those whose message was lost.
    /// </summary>
    public async Task<MatchingSummary> ScoreOutdatedAsync(CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var publishedSince = PublishedSince;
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
                    scored += batchCount;
                    suitable.AddRange(await ScoreAsync(filter, vacancies, ct));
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

    /// <summary>
    /// Scores one vacancy, even if it has an up-to-date score: when the message about it comes again, the first
    /// attempt may have stopped after saving the score and before telling the notifier.
    /// </summary>
    public async Task<MatchingSummary> ScoreVacancyAsync(long vacancyId, CancellationToken ct)
    {
        var publishedSince = PublishedSince;
        var scored = 0;
        var suitable = new List<VacancyMatched>();

        foreach (var filter in await filters.GetAllAsync(ct))
        {
            var vacancy = await matches.GetVacancyToScoreAsync(filter, vacancyId, publishedSince, ct);
            if (vacancy is not null)
            {
                scored++;
                suitable.AddRange(await ScoreAsync(filter, [vacancy], ct));
            }
        }

        logger.LogInformation(
            "Vacancy {VacancyId} scored for {Scored} filters, {Passed} passed", vacancyId, scored, suitable.Count);

        await publisher.PublishAsync(suitable, ct);
        return new MatchingSummary(scored, suitable.Count);
    }

    /// <summary>Saves the scores and returns the messages about the vacancies that passed.</summary>
    private async Task<IEnumerable<VacancyMatched>> ScoreAsync(
        StoredFilter filter, IReadOnlyList<StoredVacancy> vacancies, CancellationToken ct)
    {
        var scores = vacancies
            .Select(v => new VacancyMatch(v.Id, VacancyScorer.Score(v.Vacancy, filter.Filter)))
            .ToArray();
        await matches.SaveAsync(filter, scores, ct);
        return scores.Where(m => m.Score.Passed).Select(m => new VacancyMatched(filter.TenantId, m.VacancyId));
    }
}

/// <summary>Scores a new vacancy as soon as the collector has saved it. After an error RabbitMQ sends the message again.</summary>
public sealed class VacancyCollectedHandler(VacancyMatcher matcher) : IMessageHandler<VacancyCollected>
{
    public Task HandleAsync(VacancyCollected message, CancellationToken ct) => matcher.ScoreVacancyAsync(message.VacancyId, ct);
}
