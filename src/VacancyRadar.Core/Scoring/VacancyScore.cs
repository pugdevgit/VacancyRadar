namespace VacancyRadar.Core.Scoring;

/// <summary>The result of scoring one vacancy for one user.</summary>
/// <param name="Points">The sum of the points of all reasons.</param>
/// <param name="Passed">Whether the score reached the threshold and no requirement is violated.</param>
/// <param name="Reasons">Every word that was found, highest points first: why the vacancy passed or failed.</param>
/// <param name="Requirements">The checked requirements of the filter; those the user did not set are absent.</param>
public sealed record VacancyScore(
    int Points,
    bool Passed,
    IReadOnlyList<ScoreReason> Reasons,
    IReadOnlyList<RequirementCheck> Requirements);

/// <summary>A word found in the vacancy and its points: positive for a keyword, negative for a stop word.</summary>
public sealed record ScoreReason(string Word, int Points);

/// <summary>How a vacancy fits one requirement of the filter.</summary>
/// <param name="Found">What the vacancy says, for example "Hybrid, Office", "B2" or "5" years; null if it says nothing.</param>
public sealed record RequirementCheck(Requirement Requirement, RequirementResult Result, string? Found);

public enum Requirement
{
    WorkFormat,
    City,
    English,
    Experience,
}

public enum RequirementResult
{
    Met,

    /// <summary>The vacancy names something else, so it is rejected.</summary>
    Violated,

    /// <summary>The vacancy asks for more than the user has; it is kept and flagged.</summary>
    AsksForMore,

    /// <summary>The vacancy does not say, so it is kept and flagged.</summary>
    Unknown,
}
