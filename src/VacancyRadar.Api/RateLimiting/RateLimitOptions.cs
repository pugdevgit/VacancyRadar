namespace VacancyRadar.Api.RateLimiting;

/// <summary>How many requests one user may send, section <c>RateLimit</c>.</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    /// <summary>How many requests may come at once after a quiet time.</summary>
    public int Burst { get; init; }

    /// <summary>How many requests per second are allowed for a long time.</summary>
    public int PerSecond { get; init; }
}
