namespace VacancyRadar.Notifier;

/// <summary>Notifier settings, section <c>Notifier</c>.</summary>
public sealed class NotifierOptions
{
    public const string SectionName = "Notifier";

    // "30" in the settings means 30 days, so without limits such a mistake would silently stop the emails.
    public static readonly TimeSpan LongestBatchDelay = TimeSpan.FromHours(1);
    public static readonly TimeSpan LongestCheckInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// How long to wait after the first message. Messages come one per vacancy, so without the wait
    /// the first vacancy of a run would get an email of its own.
    /// </summary>
    public TimeSpan BatchDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How often the database is checked without any message. This sends what a failed attempt has left
    /// and vacancies whose message was lost.
    /// </summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(30);
}
