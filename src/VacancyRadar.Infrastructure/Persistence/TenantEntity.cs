namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// A row of the <c>tenants</c> table as EF Core reads it, only with the columns that queries need.
/// Users are added by <see cref="TenantRepository"/>.
/// </summary>
public sealed class TenantEntity
{
    public long Id { get; init; }
    public required string Email { get; init; }
}
