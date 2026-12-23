namespace VacancyRadar.Collector;

/// <summary>Collector settings, section <c>Collector</c>.</summary>
public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    /// <summary>
    /// Sites are read no more than once every 30 minutes (TZ §5), so a shorter interval is rejected at startup.
    /// </summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(30);

    /// <summary>The shortest time between two collection runs, also when the program was restarted in between.</summary>
    public TimeSpan Interval { get; set; } = MinimumInterval;

    /// <summary>
    /// Whether the first run starts right after startup, if the interval since the last one is over.
    /// Off in Development, so debugging does not read the sites by accident; the first run then waits one interval.
    /// </summary>
    public bool RunOnStartup { get; set; } = true;
}
