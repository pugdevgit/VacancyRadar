namespace VacancyRadar.Collector;

/// <summary>Collector settings, section <c>Collector</c>.</summary>
public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    /// <summary>
    /// Sites are read no more than once every 30 minutes (TZ §5), so a shorter interval is rejected at startup.
    /// </summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(30);

    /// <summary>Time between collection runs.</summary>
    public TimeSpan Interval { get; set; } = MinimumInterval;

    /// <summary>
    /// Whether the first run starts right after startup. Off in Development, so restarting the app while
    /// debugging does not read the site each time; the first run then waits one interval.
    /// </summary>
    public bool RunOnStartup { get; set; } = true;
}
