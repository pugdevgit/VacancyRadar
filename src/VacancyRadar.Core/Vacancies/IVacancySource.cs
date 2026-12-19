namespace VacancyRadar.Core.Vacancies;

/// <summary>
/// A port for one vacancy source (TZ §5). Implementations live in Infrastructure;
/// the collector runs all registered sources and does not know their details.
/// </summary>
public interface IVacancySource
{
    /// <summary>Source name, one of <see cref="VacancySources"/>.</summary>
    string Name { get; }

    /// <summary>Reads the source and returns the vacancies it currently lists.</summary>
    Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct);
}
