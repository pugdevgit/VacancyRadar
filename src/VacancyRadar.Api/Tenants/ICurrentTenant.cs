namespace VacancyRadar.Api.Tenants;

/// <summary>
/// The user a request belongs to. Endpoints know nothing else about users, so the login of stage 4
/// replaces only the implementation.
/// </summary>
public interface ICurrentTenant
{
    Task<long> GetIdAsync(CancellationToken ct);
}
