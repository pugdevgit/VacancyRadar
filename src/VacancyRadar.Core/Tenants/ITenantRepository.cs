namespace VacancyRadar.Core.Tenants;

/// <summary>A port for storing users. Implementations live in Infrastructure.</summary>
public interface ITenantRepository
{
    /// <summary>Returns the id of the user with this email, regardless of case, and adds the user if there is none.</summary>
    Task<long> GetOrAddAsync(string email, CancellationToken ct);
}
