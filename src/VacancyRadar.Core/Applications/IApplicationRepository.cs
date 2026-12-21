namespace VacancyRadar.Core.Applications;

/// <summary>A port for storing applications. Implementations live in Infrastructure.</summary>
public interface IApplicationRepository
{
    /// <summary>
    /// Saves the only application of the user for this vacancy; the status and the note saved before are replaced.
    /// </summary>
    /// <returns>False if there is no such vacancy; nothing is saved then.</returns>
    Task<bool> SaveAsync(long tenantId, long vacancyId, string status, string? note, CancellationToken ct);
}
