namespace VacancyRadar.Core.Scoring;

/// <summary>What a user looks for (TZ §7).</summary>
/// <param name="Keywords">Word → points added to the score.</param>
/// <param name="StopWords">Word → points subtracted from the score, given as positive numbers.</param>
/// <param name="Threshold">The lowest score that still passes.</param>
/// <param name="WorkFormat">The only suitable work format; null means any.</param>
/// <param name="City">The only suitable city, in any supported language; null means any.</param>
/// <param name="EnglishLevel">The level of the user; null means it is not compared.</param>
/// <param name="ExperienceYears">The experience of the user in full years; null means it is not compared.</param>
public sealed record VacancyFilter(
    IReadOnlyDictionary<string, int> Keywords,
    IReadOnlyDictionary<string, int> StopWords,
    int Threshold,
    WorkFormat? WorkFormat = null,
    string? City = null,
    EnglishLevel? EnglishLevel = null,
    int? ExperienceYears = null);
