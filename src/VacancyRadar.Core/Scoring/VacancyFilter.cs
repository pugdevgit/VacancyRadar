namespace VacancyRadar.Core.Scoring;

/// <summary>What a user looks for (TZ §7).</summary>
/// <param name="Keywords">Word → points added to the score.</param>
/// <param name="StopWords">Word → points subtracted from the score, given as positive numbers.</param>
/// <param name="Threshold">The lowest score that still passes.</param>
public sealed record VacancyFilter(
    IReadOnlyDictionary<string, int> Keywords,
    IReadOnlyDictionary<string, int> StopWords,
    int Threshold);
