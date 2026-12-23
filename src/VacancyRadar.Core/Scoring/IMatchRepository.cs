using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Core.Scoring;

/// <summary>A port for storing scores. Implementations live in Infrastructure.</summary>
public interface IMatchRepository
{
    /// <summary>
    /// Returns vacancies that have no score for this version of the filter yet.
    /// Those that were already sent to the user are left out: their score no longer matters.
    /// </summary>
    Task<IReadOnlyList<StoredVacancy>> GetVacanciesToScoreAsync(
        StoredFilter filter, DateTimeOffset publishedSince, int limit, CancellationToken ct);

    /// <summary>
    /// Returns one vacancy, also when it already has an up-to-date score, or null when there is nothing to score:
    /// it does not exist, is too old or was already sent to the user.
    /// </summary>
    Task<StoredVacancy?> GetVacancyToScoreAsync(
        StoredFilter filter, long vacancyId, DateTimeOffset publishedSince, CancellationToken ct);

    /// <summary>Saves the scores, replacing older ones, except for vacancies that were already sent to the user.</summary>
    Task SaveAsync(StoredFilter filter, IReadOnlyList<VacancyMatch> matches, CancellationToken ct);
}

/// <summary>A vacancy with the id given to it by the database.</summary>
public sealed record StoredVacancy(long Id, Vacancy Vacancy);

/// <summary>The score of a stored vacancy.</summary>
public sealed record VacancyMatch(long VacancyId, VacancyScore Score);
