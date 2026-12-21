namespace VacancyRadar.Collector;

/// <summary>Settings of <see cref="VacancyMatcher"/> and <see cref="VacancyNotifier"/>, section <c>Matching</c>. Changes apply from the next run.</summary>
public sealed class MatchingOptions
{
    public const string SectionName = "Matching";
    public const int LongestVacancyAgeDays = 365;

    /// <summary>
    /// Vacancies published earlier are not scored, so they never get into an email. It must cover the time
    /// the program may be switched off: vacancies that become older meanwhile are missed.
    /// </summary>
    public int MaxVacancyAgeDays { get; set; } = 7;
}
