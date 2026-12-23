namespace VacancyRadar.Api.Tenants;

/// <summary>
/// The user a request belongs to. Endpoints know nothing else about users, so they are the same
/// with a login and without it.
/// </summary>
public interface ICurrentTenant
{
    Task<long> GetIdAsync(CancellationToken ct);
}
