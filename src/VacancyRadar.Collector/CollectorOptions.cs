namespace VacancyRadar.Collector;

/// <summary>Collector settings, section <c>Collector</c>.</summary>
public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    /// <summary>
    /// Sites are read no more than once every 30 minutes (TZ §5), so a shorter interval is rejected at startup.
    /// </summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(30);

    // "10" in the settings means 10 days, so without a limit such a mistake would go unnoticed.
    public static readonly TimeSpan LongestOutboxInterval = TimeSpan.FromHours(1);

    /// <summary>Deleted vacancies cannot be brought back, so a value like 3, probably a mistake, is rejected at startup.</summary>
    public const int ShortestKeepDays = 30;

    public const int LongestKeepDays = 3650;

    /// <summary>The shortest time between two collection runs, also when the program was restarted in between.</summary>
    public TimeSpan Interval { get; set; } = MinimumInterval;

    /// <summary>
    /// Whether the first run starts right after startup, if the interval since the last one is over.
    /// Off in Development, so debugging does not read the sites by accident; the first run then waits one interval.
    /// </summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>
    /// How often messages that are still in the outbox are sent. Usually there are none: they are sent right after a run.
    /// </summary>
    public TimeSpan OutboxInterval { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Vacancies published earlier are deleted and not saved again (TZ §6); 0 keeps everything.</summary>
    public int KeepVacanciesDays { get; set; } = 365;

    /// <summary>The earliest time of publishing that is still kept.</summary>
    public DateTimeOffset OldestToKeep(DateTimeOffset now) =>
        KeepVacanciesDays == 0 ? DateTimeOffset.MinValue : now.AddDays(-KeepVacanciesDays);
}
