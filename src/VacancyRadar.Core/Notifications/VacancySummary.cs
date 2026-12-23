using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Core.Notifications;

/// <summary>What every channel says about a vacancy, as plain text. An empty line means there is nothing to say.</summary>
internal sealed record VacancySummary(string Facts, string Points, string Note)
{
    public static VacancySummary Of(SuitableVacancy vacancy)
    {
        var facts = new[] { vacancy.Company, vacancy.Location, vacancy.Salary }.Where(fact => !string.IsNullOrWhiteSpace(fact));
        var flags = vacancy.Requirements.Select(Describe).OfType<string>().ToArray();
        return new VacancySummary(
            string.Join(" · ", facts),
            $"{vacancy.Points} points: {string.Join(", ", vacancy.Reasons.Select(Describe))}",
            flags.Length == 0 ? "" : $"Note: {string.Join("; ", flags)}");
    }

    public static string Heading(int count) => count == 1 ? "1 new vacancy" : $"{count} new vacancies";

    private static string Describe(ScoreReason reason) =>
        reason.Points > 0 ? $"{reason.Word} +{reason.Points}" : $"{reason.Word} {reason.Points}";

    /// <summary>Only what the user should check before applying; null when there is nothing to check.</summary>
    private static string? Describe(RequirementCheck check) => (check.Requirement, check.Result) switch
    {
        (Requirement.English, RequirementResult.AsksForMore) => $"asks for English {check.Found}",
        (Requirement.Experience, RequirementResult.AsksForMore) => $"asks for {check.Found}+ years of experience",
        (Requirement.WorkFormat, RequirementResult.Unknown) => "work format is not stated",
        (Requirement.City, RequirementResult.Unknown) => "city is not stated",
        (Requirement.English, RequirementResult.Unknown) => "English level is not stated",
        (Requirement.Experience, RequirementResult.Unknown) => "experience is not stated",
        _ => null,
    };
}
