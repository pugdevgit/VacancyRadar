namespace VacancyRadar.Core.Vacancies;

/// <summary>A port that keeps the sites from being read too often. Implementations live in Infrastructure.</summary>
public interface ICollectionLimiter
{
    /// <summary>
    /// Asks to read the sites now. When the previous reading started at least <paramref name="interval"/> ago,
    /// records a new one and returns null; otherwise returns how long to wait and changes nothing.
    /// </summary>
    Task<TimeSpan?> TryStartAsync(TimeSpan interval, CancellationToken ct);
}
