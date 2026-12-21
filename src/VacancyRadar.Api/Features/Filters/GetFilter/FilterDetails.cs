namespace VacancyRadar.Api.Features.Filters.GetFilter;

/// <summary>What you look for.</summary>
/// <param name="Keywords">Word and the points it adds to the score of a vacancy.</param>
/// <param name="StopWords">Word and the points it subtracts from the score.</param>
/// <param name="Threshold">The lowest score that still passes.</param>
/// <param name="WorkFormat">remote, hybrid or office; null means any.</param>
/// <param name="City">Null means any.</param>
/// <param name="EnglishLevel">Your level, A1 to C2; null means it is not compared.</param>
/// <param name="ExperienceYears">Your experience in full years; null means it is not compared.</param>
/// <param name="UpdatedAt">When the filter was last saved (UTC).</param>
public sealed record FilterDetails(
    IReadOnlyDictionary<string, int> Keywords,
    IReadOnlyDictionary<string, int> StopWords,
    int Threshold,
    string? WorkFormat,
    string? City,
    string? EnglishLevel,
    int? ExperienceYears,
    DateTimeOffset UpdatedAt);
