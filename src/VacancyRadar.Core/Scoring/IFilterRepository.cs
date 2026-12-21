namespace VacancyRadar.Core.Scoring;

/// <summary>A port for storing filters. Implementations live in Infrastructure.</summary>
public interface IFilterRepository
{
    /// <summary>Saves the only filter of the user; a filter saved before is replaced as a whole.</summary>
    Task SaveAsync(long tenantId, VacancyFilter filter, CancellationToken ct);
}
