namespace VacancyRadar.Core.Vacancies;

/// <summary>
/// A port for storing vacancies. Implementations live in Infrastructure.
/// </summary>
public interface IVacancyRepository
{
    /// <summary>
    /// Saves the vacancies that are not stored yet and skips the rest.
    /// A vacancy is identified by its source and external id, so saving the same feed twice changes nothing.
    /// </summary>
    /// <returns>The ids of the vacancies that were actually inserted.</returns>
    Task<IReadOnlyList<long>> AddNewAsync(IReadOnlyList<Vacancy> vacancies, CancellationToken ct);
}
