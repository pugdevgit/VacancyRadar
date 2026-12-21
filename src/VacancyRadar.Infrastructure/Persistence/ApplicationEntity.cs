namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// A row of the <c>applications</c> table as EF Core reads it. Used for reading only: applications are written by
/// <see cref="ApplicationRepository"/> with a single SQL statement.
/// </summary>
public sealed class ApplicationEntity
{
    public long TenantId { get; init; }
    public long VacancyId { get; init; }
    public required string Status { get; init; }
    public string? Note { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public required VacancyEntity Vacancy { get; init; }
}
