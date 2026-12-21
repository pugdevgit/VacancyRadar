using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Api.Features.Filters.PutFilter;

/// <summary>The whole filter: fields that are left out are reset, not kept.</summary>
/// <param name="Threshold">The lowest score that still passes, at most the sum of the keyword points. Required.</param>
/// <param name="Keywords">Word and the points it adds to the score of a vacancy, for example "C#": 10.</param>
/// <param name="StopWords">Word and the points it subtracts from the score, given as positive numbers.</param>
/// <param name="WorkFormat">remote, hybrid or office; any format when not set.</param>
/// <param name="City">In English, Ukrainian or Russian; any city when not set.</param>
/// <param name="EnglishLevel">Your level, A1 to C2; not compared when not set.</param>
/// <param name="ExperienceYears">Your experience in full years; not compared when not set.</param>
public sealed record PutFilterRequest(
    // Nullable, so that a missing threshold is an error and not a silent 0.
    int? Threshold = null,
    IReadOnlyDictionary<string, int>? Keywords = null,
    IReadOnlyDictionary<string, int>? StopWords = null,
    string? WorkFormat = null,
    string? City = null,
    string? EnglishLevel = null,
    int? ExperienceYears = null)
{
    public static readonly IReadOnlyList<string> WorkFormats =
        Enum.GetNames<WorkFormat>().Select(name => name.ToLowerInvariant()).ToArray();

    public static readonly IReadOnlyList<string> EnglishLevels = Enum.GetNames<EnglishLevel>();

    /// <summary>Call only for a valid request.</summary>
    internal VacancyFilter ToFilter() => new(
        TrimWords(Keywords),
        TrimWords(StopWords),
        Threshold!.Value,
        WorkFormat is null ? null : Enum.Parse<WorkFormat>(WorkFormat, ignoreCase: true),
        City?.Trim(),
        EnglishLevel is null ? null : Enum.Parse<EnglishLevel>(EnglishLevel),
        ExperienceYears);

    private static Dictionary<string, int> TrimWords(IReadOnlyDictionary<string, int>? words) =>
        (words ?? new Dictionary<string, int>()).ToDictionary(word => word.Key.Trim(), word => word.Value);
}
