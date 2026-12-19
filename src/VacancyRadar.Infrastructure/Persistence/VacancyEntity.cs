namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// A row of the <c>vacancies</c> table as EF Core reads it. Unlike the Core <c>Vacancy</c>, it has the
/// database-assigned <see cref="Id"/> and <see cref="CollectedAt"/>. Used for reading only: vacancies are
/// written by <see cref="VacancyRepository"/> with a single SQL statement.
/// </summary>
public sealed class VacancyEntity
{
    public long Id { get; init; }
    public required string Source { get; init; }
    public required string ExternalId { get; init; }
    public required string Url { get; init; }
    public required string Title { get; init; }
    public string? Company { get; init; }
    public string? Location { get; init; }
    public string? Salary { get; init; }
    public required string Description { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
    public DateTimeOffset CollectedAt { get; init; }
}
