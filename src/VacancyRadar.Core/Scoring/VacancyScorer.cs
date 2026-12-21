using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Core.Scoring;

/// <summary>Scores a vacancy against a filter (TZ §7). A pure function: the same input always gives the same score.</summary>
public static class VacancyScorer
{
    public static VacancyScore Score(Vacancy vacancy, VacancyFilter filter)
    {
        var added = filter.Keywords
            .Where(keyword => Mentions(vacancy, keyword.Key))
            .Select(keyword => new ScoreReason(keyword.Key, keyword.Value));
        var subtracted = filter.StopWords
            .Where(stopWord => Mentions(vacancy, stopWord.Key))
            .Select(stopWord => new ScoreReason(stopWord.Key, -stopWord.Value));

        // A fixed order, because the order of dictionary entries is not guaranteed.
        var reasons = added.Concat(subtracted)
            .OrderByDescending(reason => reason.Points)
            .ThenBy(reason => reason.Word, StringComparer.Ordinal)
            .ToArray();

        var points = reasons.Sum(reason => reason.Points);
        var requirements = RequirementChecker.Check(vacancy, filter);
        var passed = points >= filter.Threshold
            && requirements.All(check => check.Result != RequirementResult.Violated);

        return new VacancyScore(points, passed, reasons, requirements);
    }

    private static bool Mentions(Vacancy vacancy, string word) =>
        WordSearch.Contains(vacancy.Title, word) || WordSearch.Contains(vacancy.Description, word);
}
