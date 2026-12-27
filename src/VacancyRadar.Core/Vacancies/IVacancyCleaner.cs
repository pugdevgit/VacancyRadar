namespace VacancyRadar.Core.Vacancies;

/// <summary>A port for deleting old vacancies. Implementations live in Infrastructure.</summary>
public interface IVacancyCleaner
{
    /// <summary>
    /// Deletes vacancies published before <paramref name="publishedBefore"/> together with their scores.
    /// A vacancy with an application of any user stays.
    /// </summary>
    /// <returns>How many vacancies were deleted.</returns>
    Task<int> DeleteOldAsync(DateTimeOffset publishedBefore, CancellationToken ct);
}
