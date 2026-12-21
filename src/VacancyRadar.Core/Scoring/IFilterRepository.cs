namespace VacancyRadar.Core.Scoring;

/// <summary>A port for storing filters. Implementations live in Infrastructure.</summary>
public interface IFilterRepository
{
    /// <summary>Saves the only filter of the user; a filter saved before is replaced as a whole.</summary>
    Task SaveAsync(long tenantId, VacancyFilter filter, CancellationToken ct);

    /// <summary>Returns the filters of all users who have one.</summary>
    Task<IReadOnlyList<StoredFilter>> GetAllAsync(CancellationToken ct);
}

/// <summary>A saved filter with its owner.</summary>
/// <param name="UpdatedAt">When the filter was last saved. It also serves as the version of the filter.</param>
public sealed record StoredFilter(long TenantId, VacancyFilter Filter, DateTimeOffset UpdatedAt);
