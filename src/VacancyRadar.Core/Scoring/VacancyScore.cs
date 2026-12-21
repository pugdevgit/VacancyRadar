namespace VacancyRadar.Core.Scoring;

/// <summary>The result of scoring one vacancy for one user.</summary>
/// <param name="Points">The sum of the points of all reasons.</param>
/// <param name="Passed">Whether the score reached the threshold of the filter.</param>
/// <param name="Reasons">Every word that was found, highest points first: why the vacancy passed or failed.</param>
public sealed record VacancyScore(int Points, bool Passed, IReadOnlyList<ScoreReason> Reasons);

/// <summary>A word found in the vacancy and its points: positive for a keyword, negative for a stop word.</summary>
public sealed record ScoreReason(string Word, int Points);
