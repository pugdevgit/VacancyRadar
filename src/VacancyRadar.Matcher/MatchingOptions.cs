namespace VacancyRadar.Matcher;

/// <summary>Matcher settings, section <c>Matching</c>.</summary>
public sealed class MatchingOptions
{
    public const string SectionName = "Matching";
    public const int LongestVacancyAgeDays = 365;

    // "30" in the settings means 30 days, so without a limit such a mistake would silently stop the check.
    public static readonly TimeSpan LongestCheckInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// How often the database is checked without any message. This scores vacancies again after a filter change
    /// and finds those whose message was lost.
    /// </summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Vacancies published earlier are not scored, so they never get into an email. It must cover the time
    /// the program may be switched off: vacancies that become older meanwhile are missed.
    /// A change applies without a restart.
    /// </summary>
    public int MaxVacancyAgeDays { get; set; } = 7;
}
