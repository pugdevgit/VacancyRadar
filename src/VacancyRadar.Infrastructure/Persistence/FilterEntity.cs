namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// A row of the <c>filters</c> table as EF Core reads it. Used for reading only: filters are written by
/// <see cref="FilterRepository"/> with a single SQL statement.
/// </summary>
public sealed class FilterEntity
{
    public long TenantId { get; init; }
    public required IReadOnlyDictionary<string, int> Keywords { get; init; }
    public required IReadOnlyDictionary<string, int> StopWords { get; init; }
    public string? WorkFormat { get; init; }
    public string? City { get; init; }
    public string? EnglishLevel { get; init; }
    public int? ExperienceYears { get; init; }
    public int Threshold { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
